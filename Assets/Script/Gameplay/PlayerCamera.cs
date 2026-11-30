using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class PlayerCamera : MonoBehaviour
{
    [SerializeField] private PlayerController target;
    [SerializeField] private float mouseSensitivity = 2.2f;
    [SerializeField, Tooltip("Keep the desktop cursor visible for testing touch buttons. Hold right mouse to look, or use Tab to lock/unlock the cursor.")]
    private bool freeDesktopCursor = true;
    [SerializeField] private float thirdPersonDistance = 5.2f;
    [SerializeField] private float thirdPersonHeight = 1.15f;
    [SerializeField] private float followSharpness = 14f;
    [SerializeField] private float collisionRadius = 0.2f;
    [SerializeField, Range(0f, 0.12f)] private float firstPersonForwardOffset = 0.08f;
    [SerializeField, Range(0f,.25f), Tooltip("Eye level above the head bone. Measured from the neutral standing pose to keep climbs and jumps stable.")]
    private float firstPersonEyeLift = .12f;
    [SerializeField, Range(0.02f, 0.12f)] private float firstPersonNearClip = 0.05f;
    [Header("First-person look limits")]
    [SerializeField, Range(20f, 80f)] private float firstPersonLookUp = 65f;
    [SerializeField, Range(20f, 75f)] private float firstPersonLookDown = 55f;
    [SerializeField, Range(30f, 100f)] private float seatedLookAngle = 80f;
    [SerializeField, Range(30f, 90f)] private float climbingLookAngle = 65f;
    [SerializeField] private bool startInThirdPerson = true;
    [SerializeField] private bool alwaysFirstPerson = true;
    [SerializeField, Range(2f, 30f)] private float recoilRecoverySharpness = 11f;

    private Camera viewCamera;
    private bool thirdPerson;
    private float yaw;
    private float pitch = 12f;
    private float firstPersonEyeHeight = -1f;
    private Vector3 smoothedFirstPersonAnchor;
    private Vector3 smoothedFollowAnchor;
    private bool followAnchorReady;
    private readonly List<RendererState> characterRenderers = new List<RendererState>();
    private SkinnedMeshRenderer firstPersonHands;
    private Mesh firstPersonHandsMesh;
    private SkinnedMeshRenderer handSourceRenderer;
    private MaterialPropertyBlock handProperties;
    private float recoilPitchOffset;
    private float recoilYawOffset;
    private VehicleInteraction vehicleInteractor;

    public bool IsFirstPerson => alwaysFirstPerson || !thirdPerson;
    public bool CanSwitchView => !alwaysFirstPerson;
    public void ApplyGameplayCursor()
    {
        bool free=Application.isMobilePlatform || freeDesktopCursor || MenuManager.BlocksGameplay;
        Cursor.lockState=free?CursorLockMode.None:CursorLockMode.Locked;
        Cursor.visible=!Application.isMobilePlatform && free;
    }

    [SerializeField, Range(.02f, .5f)] private float touchLookSensitivity = .12f;

    public void ToggleViewFromHud()
    {
        if (MenuManager.BlocksGameplay || alwaysFirstPerson) return;
        thirdPerson = !thirdPerson;
        ClampLook();
        followAnchorReady = false;
        ApplyViewVisibility();
    }

    public void AddTouchLook(Vector2 delta)
    {
        if (MenuManager.BlocksGameplay || !isActiveAndEnabled) return;
        float scale = 1080f / Mathf.Max(1, Screen.height);
        yaw += delta.x * touchLookSensitivity * scale;
        pitch -= delta.y * touchLookSensitivity * scale;
        ClampLook();
    }

    public void ForceThirdPerson()
    {
        if (thirdPerson || alwaysFirstPerson) return;
        thirdPerson = true;
        followAnchorReady = false;
        ApplyViewVisibility();
    }

    public void AddRecoil(float pitchKick, float yawKick)
    {
        recoilPitchOffset = Mathf.Clamp(recoilPitchOffset - Mathf.Max(0f, pitchKick), -22f, 5f);
        recoilYawOffset = Mathf.Clamp(recoilYawOffset + yawKick, -10f, 10f);
    }

    private sealed class RendererState
    {
        public Renderer renderer;
        public bool forceRenderingOff;
    }

    public PlayerController Target
    {
        get => target;
        set
        {
            target = value;
            vehicleInteractor = target != null ? target.GetComponent<VehicleInteraction>() : null;
            followAnchorReady = false;
        }
    }

    private void Awake()
    {
        viewCamera = GetComponent<Camera>();
        firstPersonNearClip = Mathf.Clamp(firstPersonNearClip, .02f, .12f);
        firstPersonForwardOffset = Mathf.Clamp(firstPersonForwardOffset, 0f, .12f);
        thirdPerson = !alwaysFirstPerson && startInThirdPerson;
        yaw = transform.eulerAngles.y;
        if (!MenuManager.BlocksGameplay)
        {
            ApplyGameplayCursor();
        }
        if (target == null) target = FindFirstObjectByType<PlayerController>();
        vehicleInteractor = target != null ? target.GetComponent<VehicleInteraction>() : null;
        BuildFirstPersonHands();
        ApplyViewVisibility();
    }

    private void OnEnable()
    {
        followAnchorReady = false;
        ApplyViewVisibility();
    }

    private void ClampLook()
    {
        pitch = Mathf.Clamp(pitch, thirdPerson ? -70f : -firstPersonLookUp,
            thirdPerson ? 78f : firstPersonLookDown);
        if (thirdPerson || target == null || (!target.IsVehicleSeated && !target.IsExternallyControlled)) return;
        Vector3 facing = target.FacingDirection;
        if (target.IsVehicleSeated && vehicleInteractor != null && vehicleInteractor.CurrentVehicle != null)
            facing = vehicleInteractor.CurrentVehicle.transform.forward;
        float bodyYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
        float limit = target.IsVehicleSeated ? seatedLookAngle : climbingLookAngle;
        yaw = bodyYaw + Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, yaw), -limit, limit);
    }

    private void Update()
    {
        if (MenuManager.BlocksGameplay)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }
        if (vehicleInteractor == null && target != null)
            vehicleInteractor = target.GetComponent<VehicleInteraction>();
        bool vehicleMenuOpen = vehicleInteractor != null && vehicleInteractor.WantsCursor;
        if(!Application.isMobilePlatform && Input.GetKeyDown(KeyCode.Tab))
        {freeDesktopCursor=!freeDesktopCursor;ApplyGameplayCursor();}
        if (Input.GetKeyDown(KeyCode.C))
        {
            ToggleViewFromHud();
        }
        if (vehicleMenuOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (!Application.isMobilePlatform && !vehicleMenuOpen && freeDesktopCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        bool pointerOnUi=false;
        var events=UnityEngine.EventSystems.EventSystem.current;
        if(freeDesktopCursor && Input.GetMouseButton(1) && events!=null)
        {
            var pointer=new UnityEngine.EventSystems.PointerEventData(events){position=Input.mousePosition};
            var hits=new List<UnityEngine.EventSystems.RaycastResult>();events.RaycastAll(pointer,hits);
            foreach(var hit in hits)
                if(hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>()!=null ||
                    hit.gameObject.GetComponentInParent<MobileJoystick>()!=null){pointerOnUi=true;break;}
        }
        if (!Application.isMobilePlatform && !vehicleMenuOpen &&
            (Cursor.lockState == CursorLockMode.Locked || (freeDesktopCursor && Input.GetMouseButton(1) && !pointerOnUi)))
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
        }
        ClampLook();
        float recoilBlend = 1f - Mathf.Exp(-recoilRecoverySharpness * Time.deltaTime);
        recoilPitchOffset = Mathf.Lerp(recoilPitchOffset, 0f, recoilBlend);
        recoilYawOffset = Mathf.Lerp(recoilYawOffset, 0f, recoilBlend);
    }

    private void LateUpdate()
    {
        if (target == null || target.Pelvis == null) return;
        if(alwaysFirstPerson && thirdPerson){thirdPerson=false;ApplyViewVisibility();}
        ClampLook();
        Vector3 rawAnchor = target.CameraAnchorPosition;
        if (!followAnchorReady)
        {
            smoothedFollowAnchor = rawAnchor;
            followAnchorReady = true;
        }
        else
        {
            // Horizontal travel comes from the interpolated physics core and is
            // already stable. Smooth vertical motion more strongly in the air so
            // jump rolls, landing impulses, and animated bones cannot shake the view.
            smoothedFollowAnchor.x = rawAnchor.x;
            smoothedFollowAnchor.z = rawAnchor.z;
            float verticalSharpness = target.IsGrounded ? followSharpness : followSharpness * 0.45f;
            float verticalBlend = 1f - Mathf.Exp(-Mathf.Max(2f, verticalSharpness) * Time.deltaTime);
            smoothedFollowAnchor.y = Mathf.Lerp(smoothedFollowAnchor.y, rawAnchor.y, verticalBlend);
        }

        Vector3 targetPosition = smoothedFollowAnchor;
        Quaternion lookRotation = Quaternion.Euler(
            Mathf.Clamp(pitch + recoilPitchOffset, thirdPerson ? -75f : -firstPersonLookUp,
                thirdPerson ? 82f : firstPersonLookDown), yaw + recoilYawOffset, 0f);
        Vector3 focus = targetPosition + Vector3.up * thirdPersonHeight;
        Vector3 desired;

        if (thirdPerson)
        {
            Vector3 direction = -(lookRotation * Vector3.forward);
            float distance = thirdPersonDistance;
            RaycastHit[] hits = Physics.SphereCastAll(focus, collisionRadius, direction, thirdPersonDistance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (BelongsToTarget(hits[i].collider)) continue;
                distance = Mathf.Min(distance, Mathf.Max(0.3f, hits[i].distance - collisionRadius));
            }
            desired = focus + direction * distance;
            viewCamera.nearClipPlane = 0.08f;
        }
        else
        {
            firstPersonEyeHeight = target.StandingHeadHeight + firstPersonEyeLift;

            // First person must stay locked to the latest interpolated physics
            // pose. Additional anchor/camera smoothing creates visible trailing
            // whenever the player accelerates or changes look direction.
            Vector3 rawFirstPersonAnchor = rawAnchor + Vector3.up * firstPersonEyeHeight;
            smoothedFirstPersonAnchor = rawFirstPersonAnchor;
            // Equipping a gun must not move the camera or change its clipping plane.
            desired = rawFirstPersonAnchor + lookRotation * Vector3.forward * firstPersonForwardOffset;
            viewCamera.nearClipPlane = firstPersonNearClip;
        }

        if (thirdPerson)
        {
            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, blend);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, blend);
        }
        else
        {
            transform.SetPositionAndRotation(desired, lookRotation);
        }
    }

    private void BuildFirstPersonHands()
    {
        if (target == null) return;

        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        SkinnedMeshRenderer bodyRenderer = null;
        int largestVertexCount = -1;
        bool namedBodyFound = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer.GetComponentInParent<GunDefinition>() != null) continue;
            characterRenderers.Add(new RendererState
            {
                renderer = renderer,
                forceRenderingOff = renderer.forceRenderingOff
            });

            SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
            if (skinned == null || skinned.sharedMesh == null) continue;
            int vertexCount = skinned.sharedMesh.vertexCount;
            bool isNamedBody = skinned.name.Equals("BODY", System.StringComparison.OrdinalIgnoreCase);
            if (isNamedBody || (!namedBodyFound && vertexCount > largestVertexCount))
            {
                bodyRenderer = skinned;
                largestVertexCount = vertexCount;
                namedBodyFound |= isNamedBody;
            }
        }

        if (bodyRenderer == null || bodyRenderer.sharedMesh == null) return;
        Mesh sourceMesh = bodyRenderer.sharedMesh;
        if (!sourceMesh.isReadable)
        {
            Debug.LogWarning("First-person hands need Read/Write enabled on the character mesh.", bodyRenderer);
            return;
        }

        HashSet<int> armBoneIndices = new HashSet<int>();
        Transform[] bones = bodyRenderer.bones;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            string boneName = bones[i].name.ToLowerInvariant();
            if (boneName.StartsWith("forearm.") || boneName.StartsWith("hand.") ||
                (target.LeftHand != null && bones[i].IsChildOf(target.LeftHand)) ||
                (target.RightHand != null && bones[i].IsChildOf(target.RightHand)))
                armBoneIndices.Add(i);
        }
        if (armBoneIndices.Count == 0) return;

        BoneWeight[] weights = sourceMesh.boneWeights;
        firstPersonHandsMesh = Instantiate(sourceMesh);
        firstPersonHandsMesh.name = sourceMesh.name + "_FirstPersonHands";
        int keptTriangleCount = 0;
        for (int subMesh = 0; subMesh < sourceMesh.subMeshCount; subMesh++)
        {
            int[] sourceTriangles = sourceMesh.GetTriangles(subMesh);
            List<int> handTriangles = new List<int>(sourceTriangles.Length / 4);
            for (int t = 0; t + 2 < sourceTriangles.Length; t += 3)
            {
                int a = sourceTriangles[t];
                int b = sourceTriangles[t + 1];
                int c = sourceTriangles[t + 2];
                if (ArmWeight(weights[a], armBoneIndices) < 0.65f ||
                    ArmWeight(weights[b], armBoneIndices) < 0.65f ||
                    ArmWeight(weights[c], armBoneIndices) < 0.65f)
                    continue;
                handTriangles.Add(a);
                handTriangles.Add(b);
                handTriangles.Add(c);
            }
            keptTriangleCount += handTriangles.Count / 3;
            firstPersonHandsMesh.SetTriangles(handTriangles, subMesh, false);
        }

        if (keptTriangleCount == 0)
        {
            Destroy(firstPersonHandsMesh);
            firstPersonHandsMesh = null;
            Debug.LogWarning("No arm-weighted triangles were found for the first-person hands.", bodyRenderer);
            return;
        }

        GameObject handsObject = new GameObject("FirstPersonHandsOnly");
        handsObject.layer = bodyRenderer.gameObject.layer;
        handsObject.transform.SetParent(bodyRenderer.transform, false);
        firstPersonHands = handsObject.AddComponent<SkinnedMeshRenderer>();
        firstPersonHands.sharedMesh = firstPersonHandsMesh;
        firstPersonHands.sharedMaterials = bodyRenderer.sharedMaterials;
        firstPersonHands.bones = bones;
        firstPersonHands.rootBone = bodyRenderer.rootBone;
        firstPersonHands.localBounds = bodyRenderer.localBounds;
        firstPersonHands.quality = bodyRenderer.quality;
        firstPersonHands.updateWhenOffscreen = true;
        firstPersonHands.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        firstPersonHands.receiveShadows = false;
        handSourceRenderer = bodyRenderer;
    }

    private static float ArmWeight(BoneWeight weight, HashSet<int> armBones)
    {
        float total = 0f;
        if (armBones.Contains(weight.boneIndex0)) total += weight.weight0;
        if (armBones.Contains(weight.boneIndex1)) total += weight.weight1;
        if (armBones.Contains(weight.boneIndex2)) total += weight.weight2;
        if (armBones.Contains(weight.boneIndex3)) total += weight.weight3;
        return total;
    }

    private void ApplyViewVisibility()
    {
        bool hideFullCharacter = !thirdPerson;
        for (int i = 0; i < characterRenderers.Count; i++)
        {
            RendererState state = characterRenderers[i];
            if (state.renderer != null)
                state.renderer.forceRenderingOff = state.forceRenderingOff || hideFullCharacter;
        }
        if (firstPersonHands != null)
        {
            firstPersonHands.forceRenderingOff = thirdPerson;
            if(handSourceRenderer!=null)
            {
                if(handProperties==null) handProperties=new MaterialPropertyBlock();
                handSourceRenderer.GetPropertyBlock(handProperties);
                firstPersonHands.SetPropertyBlock(handProperties);
            }
        }
    }

    private void OnDisable()
    {
        followAnchorReady = false;
        for (int i = 0; i < characterRenderers.Count; i++)
        {
            RendererState state = characterRenderers[i];
            if (state.renderer != null)
                state.renderer.forceRenderingOff = state.forceRenderingOff;
        }
        if (firstPersonHands != null) firstPersonHands.forceRenderingOff = true;
    }

    private void OnDestroy()
    {
        if (firstPersonHandsMesh != null) Destroy(firstPersonHandsMesh);
    }

    private bool BelongsToTarget(Collider candidate)
    {
        if (candidate == null || target == null) return false;
        if (candidate.transform.IsChildOf(target.transform)) return true;

        // The physical ragdoll is deliberately a separate scene-root object,
        // so Transform.IsChildOf cannot identify it as part of the player.
        ImpactRelay relay = candidate.GetComponentInParent<ImpactRelay>();
        return relay != null && relay.owner == target;
    }
}
