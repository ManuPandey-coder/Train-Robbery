using UnityEngine;

[DefaultExecutionOrder(75)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController))]
public sealed class ClimbController : MonoBehaviour
{
    [Header("Automatic moving-surface climb")]
    [SerializeField, Range(0.1f, 0.4f)] private float grabRadius = 0.2f;
    [SerializeField, Range(0.45f, 1.5f)] private float grabReach = 0.95f;
    [SerializeField, Range(1.5f, 7f)] private float maximumTopSearchHeight = 5.5f;
    [SerializeField, Range(0.25f, 1f)] private float minimumClimbRise = 0.45f;
    [SerializeField, Range(0.7f, 2.5f)] private float baseClimbDuration = 1.05f;
    [SerializeField, Range(0.2f, 0.9f)] private float standInset = 0.55f;
    [Header("Climb-Up Edge Matching")]
    [Tooltip("Play the authored Climb Up animation only after the pelvis reaches the edge of a detected flat top surface.")]
    [SerializeField] private bool playClimbUpAnimationAtEdge = true;
    [Tooltip("Minimum upward-facing normal required for a ledge top to count as flat. One requires a perfectly horizontal top.")]
    [SerializeField, Range(0.5f, 1f)] private float flatSurfaceThreshold = 0.68f;
    [Tooltip("The climb-up clip starts when the pelvis reaches the ledge at this fraction of standing height above the flat surface.")]
    [SerializeField, Range(0f, 0.3f)] private float edgeHeightFraction = 0.1f;
    [Tooltip("How far outside the wall the pelvis remains when the Climb Up animation begins.")]
    [SerializeField, Range(0.1f, 0.65f)] private float edgePoseOutset = 0.3f;
    [Tooltip("Full duration of the authored climb-up animation. The player reaches the standing point over exactly this time.")]
    [SerializeField, Range(0.3f, 2f)] private float climbUpDuration = 0.75f;
    [Tooltip("Time after pressing Jump during which a moving surface can be grabbed.")]
    [SerializeField, Range(0.4f, 2f)] private float jumpGrabWindow = 1.15f;

    private PlayerController player;
    private Transform surface;
    private Rigidbody surfaceBody;
    private Vector3 startPelvisLocal;
    private Vector3 edgePelvisLocal;
    private Vector3 standPelvisLocal;
    private Vector3 facingLocal;
    private float climbProgress;
    private float climbDuration;
    private float climbUpElapsed;
    private float nextGrabTime;
    private float jumpArmedUntil;
    private bool climbing;
    private bool climbUpStarted;
    private bool finishRequested;

    public bool IsClimbing => climbing;
    private float virtualClimbInput;
    private bool virtualJumpHeld;

    public void SetTouchClimbInput(float vertical, bool jumpHeld)
    {
        virtualClimbInput = Mathf.Clamp(vertical, -1f, 1f);
        if (jumpHeld && !virtualJumpHeld && !climbing)
            jumpArmedUntil = Time.time + jumpGrabWindow;
        virtualJumpHeld = jumpHeld;
    }

    public void ReleaseFromHud()
    {
        if (MenuManager.BlocksGameplay) return;
        if (climbing) EndClimb(false);
        jumpArmedUntil = 0f;
    }

    private void Awake()
    {
        player = GetComponent<PlayerController>();
    }

    private void Update()
    {
        if (MenuManager.BlocksGameplay) return;
        if (Input.GetButtonDown("Jump") && !climbing)
            jumpArmedUntil = Time.time + jumpGrabWindow;

        if (climbing)
        {
            if (surface == null || player == null || player.PhysicsBody == null) { EndClimb(false); return; }
            if (Input.GetAxisRaw("Vertical") + virtualClimbInput < -0.35f) { EndClimb(false); return; }
            AdvanceClimb();
            return;
        }

        if (player == null || player.PhysicsBody == null || player.IsVehicleSeated ||
            player.IsExternallyControlled || player.IsGrounded || Time.time < nextGrabTime ||
            Time.time > jumpArmedUntil)
            return;

        TryBeginClimb();
    }

    // Only two stages: move to the edge while input is held, then finish the
    // climb-up clip. Progress advances every rendered frame instead of in jumps.
    private void AdvanceClimb()
    {
        if (!climbUpStarted)
        {
            float climbInput = Mathf.Clamp01(Input.GetAxisRaw("Vertical") + virtualClimbInput);
            if (Input.GetButton("Jump") || virtualJumpHeld) climbInput = 1f;
            climbProgress = Mathf.Clamp01(climbProgress +
                                          Time.deltaTime * climbInput / Mathf.Max(0.1f, climbDuration));
            if (climbProgress >= 1f)
            {
                climbProgress = 1f;
                climbUpStarted = true;
                climbUpElapsed = 0f;
                player.SetExternalClimbAnimation(false, playClimbUpAnimationAtEdge);
            }
            else player.SetExternalClimbAnimation(climbInput > .05f, false);
        }
        else
        {
            climbUpElapsed = Mathf.Min(climbUpDuration, climbUpElapsed + Time.deltaTime);
            player.SetExternalClimbAnimation(false, playClimbUpAnimationAtEdge);
            finishRequested = climbUpElapsed >= climbUpDuration;
        }
    }

    private Vector3 CurrentLocalPosition => !climbUpStarted
        ? Vector3.Lerp(startPelvisLocal, edgePelvisLocal, Smooth01(climbProgress))
        : Vector3.Lerp(edgePelvisLocal, standPelvisLocal, Smooth01(climbUpElapsed / Mathf.Max(.01f, climbUpDuration)));

    private Matrix4x4 PhysicsSurfaceMatrix => Matrix4x4.TRS(surfaceBody.position, surfaceBody.rotation, surface.lossyScale);

    private void FixedUpdate()
    {
        if (!climbing || MenuManager.BlocksGameplay) return;
        if (surface == null || surfaceBody == null || player == null || player.PhysicsBody == null)
        { EndClimb(false); return; }
        // Physics follows the current rigidbody pose, including while hanging idle.
        player.SetExternalClimbPose(PhysicsSurfaceMatrix.MultiplyPoint3x4(CurrentLocalPosition), surfaceBody.rotation * facingLocal);
        if (finishRequested) EndClimb(true);
    }

    private void LateUpdate()
    {
        if (!climbing || surface == null || player == null) return;
        // Render from the same interpolated surface as the visible truck/train.
        player.SetExternalClimbRenderPose(surface.TransformPoint(CurrentLocalPosition), surface.TransformDirection(facingLocal));
    }

    private void TryBeginClimb()
    {
        Vector3 origin = player.PhysicsBody.position + Vector3.up * 0.35f;
        Vector3 velocityDirection = Vector3.ProjectOnPlane(player.PhysicsBody.linearVelocity, Vector3.up);
        Vector3 facing = Vector3.ProjectOnPlane(player.FacingDirection, Vector3.up);
        Camera camera = Camera.main;
        Vector3 cameraDirection = camera != null
            ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up) : facing;

        Vector3[] directions =
        {
            facing.sqrMagnitude > 0.001f ? facing.normalized : transform.forward,
            velocityDirection.sqrMagnitude > 0.04f ? velocityDirection.normalized : facing.normalized,
            cameraDirection.sqrMagnitude > 0.001f ? cameraDirection.normalized : facing.normalized
        };

        RaycastHit bestWall = default;
        RaycastHit bestTop = default;
        Rigidbody bestBody = null;
        float bestDistance = float.PositiveInfinity;
        for (int directionIndex = 0; directionIndex < directions.Length; directionIndex++)
        {
            Vector3 direction = directions[directionIndex];
            if (direction.sqrMagnitude < 0.001f) continue;
            RaycastHit[] walls = Physics.SphereCastAll(origin, grabRadius, direction, grabReach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < walls.Length; i++)
            {
                RaycastHit wall = walls[i];
                Rigidbody targetBody = wall.rigidbody;
                if (!IsAllowedSurface(targetBody, wall.collider) || Mathf.Abs(wall.normal.y) > 0.58f)
                    continue;
                if (!TryFindFlatTop(wall, targetBody, out RaycastHit top)) continue;
                float rise = top.point.y - player.PhysicsBody.position.y;
                if (rise < minimumClimbRise || rise > maximumTopSearchHeight) continue;
                if (wall.distance >= bestDistance) continue;
                bestDistance = wall.distance;
                bestWall = wall;
                bestTop = top;
                bestBody = targetBody;
            }
        }

        if (bestBody == null) return;
        BeginClimb(bestWall, bestTop, bestBody);
    }

    private bool TryFindFlatTop(RaycastHit wall, Rigidbody targetBody, out RaycastHit bestTop)
    {
        bestTop = default;
        Vector3 horizontalNormal = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
        Vector3 origin = wall.point - horizontalNormal * 0.38f +
                         Vector3.up * maximumTopSearchHeight;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down,
            maximumTopSearchHeight + 1.5f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        float highest = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.rigidbody != targetBody || hit.normal.y < flatSurfaceThreshold || hit.point.y <= highest) continue;
            highest = hit.point.y;
            bestTop = hit;
        }
        return !float.IsNegativeInfinity(highest);
    }

    private bool IsAllowedSurface(Rigidbody targetBody, Collider candidate)
    {
        if (targetBody == null || candidate == null || targetBody == player.PhysicsBody) return false;
        ImpactRelay relay = candidate.GetComponentInParent<ImpactRelay>();
        if (relay != null && relay.owner == player) return false;
        return targetBody.GetComponent<ClimbableSurface>() != null ||
               targetBody.GetComponent<VehicleController>() != null;
    }

    private void BeginClimb(RaycastHit wall, RaycastHit top, Rigidbody targetBody)
    {
        if (!player.BeginExternalClimbControl()) return;
        surfaceBody = targetBody;
        surface = targetBody.transform;
        Vector3 wallNormal = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;

        Matrix4x4 inverse = PhysicsSurfaceMatrix.inverse;
        startPelvisLocal = inverse.MultiplyPoint3x4(player.PhysicsBody.position);
        edgePelvisLocal = inverse.MultiplyPoint3x4(top.point + wallNormal * edgePoseOutset +
            Vector3.up * (player.StandingPelvisHeight * edgeHeightFraction));
        standPelvisLocal = inverse.MultiplyPoint3x4(top.point - wallNormal * standInset +
            Vector3.up * (player.StandingPelvisHeight + .035f));
        facingLocal = Quaternion.Inverse(surfaceBody.rotation) * -wallNormal;
        float rise = Mathf.Max(0f, top.point.y - player.PhysicsBody.position.y);
        // This duration covers only reaching the edge. The full climb-up clip
        // has its own exact timer and drives the final movement onto the top.
        climbDuration = Mathf.Clamp(baseClimbDuration + rise * 0.12f, 0.7f, 2.5f);
        climbProgress = 0f;
        climbUpElapsed = 0f;
        climbUpStarted = false;
        finishRequested = false;
        jumpArmedUntil = 0f;
        climbing = true;
        player.SetExternalClimbAnimation(false, false);
    }

    private void EndClimb(bool reachedTop)
    {
        if (!climbing) return;
        climbing = false;
        if (player == null || player.PhysicsBody == null) { surface=null;surfaceBody=null;return; }
        ClimbableSurface movingSurface = surfaceBody != null
            ? surfaceBody.GetComponent<ClimbableSurface>() : null;
        Vector3 inheritedVelocity = movingSurface != null
            ? movingSurface.GetVelocityAtPoint(player.PhysicsBody.position)
            : surfaceBody != null ? surfaceBody.GetPointVelocity(player.PhysicsBody.position) : Vector3.zero;
        Vector3 inward = surfaceBody != null ? surfaceBody.rotation * facingLocal : player.FacingDirection;
        Vector3 finishPosition = surfaceBody != null && surface != null
            ? PhysicsSurfaceMatrix.MultiplyPoint3x4(reachedTop ? standPelvisLocal : CurrentLocalPosition)
            : player.PhysicsBody.position;
        player.FinishExternalClimbControl(finishPosition, inward, inheritedVelocity);
        surface = null;
        surfaceBody = null;
        nextGrabTime = Time.time + 0.45f;
    }

    public void KnockOffByTrainWheel(Vector3 outwardVelocity, Vector3 trainVelocity, float duration)
    {
        if (climbing) EndClimb(false);
        if (player != null)
            player.ApplyTrainWheelKnockdown(outwardVelocity, trainVelocity, duration);
    }

    private void OnDisable()
    {
        virtualClimbInput = 0f;
        virtualJumpHeld = false;
        if (climbing) EndClimb(false);
    }

    private static float Smooth01(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }
}


[DisallowMultipleComponent]
public sealed class ClimbableSurface : MonoBehaviour
{
    private Rigidbody surfaceBody;
    private bool hasScriptedVelocity;
    private Vector3 scriptedVelocity;

    public void SetScriptedVelocity(Vector3 velocity)
    {
        hasScriptedVelocity = true;
        scriptedVelocity = velocity;
    }

    public Vector3 GetVelocityAtPoint(Vector3 worldPoint)
    {
        if (hasScriptedVelocity) return scriptedVelocity;
        if (surfaceBody == null) surfaceBody = GetComponent<Rigidbody>();
        return surfaceBody != null ? surfaceBody.GetPointVelocity(worldPoint) : Vector3.zero;
    }
}
