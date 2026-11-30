using UnityEngine;

// An animated train passenger. No player movement, ragdoll or camera drivers run on this prefab.
[DisallowMultipleComponent]
public sealed class TrainPassenger : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Transform visual;
    [SerializeField] private Vector3 seatedHip;
    [SerializeField, Min(.1f)] private float bodyHeight = 1.8f;
    [Header("Passenger cash")]
    [SerializeField, Min(1)] private int minimumCash = 25;
    [SerializeField, Min(1)] private int maximumCash = 150;
    [SerializeField, Min(.5f)] private float lootReach = 3.5f;
    [SerializeField, HideInInspector] private bool looted;
    private static readonly int Threatened = Animator.StringToHash("Threatened");
    private static readonly int Sitting = Animator.StringToHash("Sitting");
    private CapsuleCollider shape;
    private Vector3 seatedOffset;
    private float standDuration, calmDelay, threatenedUntil, standBlend;
    private bool initialized, surrendered;
    public bool IsSurrendering => surrendered;
    public bool HasBeenLooted => looted;
    public Transform Visual => visual;
    private void Awake() => shape = GetComponent<CapsuleCollider>();

    public void Initialize(Vector3 seat, Vector3 standingPoint, Vector3 facing, System.Random random,
        float transitionSeconds, float relaxSeconds)
    {
        transform.SetPositionAndRotation(standingPoint, Quaternion.LookRotation(facing, Vector3.up));
        seatedOffset = transform.InverseTransformPoint(seat) - seatedHip;
        visual.localPosition = seatedOffset;
        standDuration = Mathf.Max(.1f, transitionSeconds); calmDelay = Mathf.Max(1f, relaxSeconds);
        var appearance = visual.GetComponent<CharacterAppearance>();
        if (appearance != null)
            foreach (CharacterAppearance.Category category in System.Enum.GetValues(typeof(CharacterAppearance.Category)))
                appearance.SetIndex(category, random.Next(appearance.GetOptionCount(category)), false);
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Play(Sitting, 0, (float)random.NextDouble());
        animator.Update(0f);
        initialized = true;
        UpdateShape();
    }
    public void Threaten() => threatenedUntil = Time.time + calmDelay;
    private void Update()
    {
        if (!initialized || MenuManager.BlocksGameplay) return;
        bool threatened = Time.time < threatenedUntil;
        if (surrendered != threatened)
        { surrendered = threatened; animator.SetBool(Threatened, surrendered); }
        standBlend = Mathf.MoveTowards(standBlend, surrendered ? 1f : 0f, Time.deltaTime / standDuration);
        visual.localPosition = Vector3.Lerp(seatedOffset, Vector3.zero, Mathf.SmoothStep(0,1,standBlend));
        UpdateShape();
    }
    private void UpdateShape()
    {
        if (shape == null) return;
        float blend = Mathf.SmoothStep(0,1,standBlend);
        shape.height = Mathf.Lerp(bodyHeight * .7f, bodyHeight, blend);
        // The sitting collider covers the torso above the cushion, leaving the aisle clear.
        shape.center = Vector3.Lerp(seatedOffset + seatedHip + Vector3.up * (bodyHeight * .28f),
            Vector3.up * (bodyHeight * .5f), blend);
    }
    public bool CanLootAt(Vector3 position) => !looted && surrendered && standBlend>=.95f &&
        Vector3.Distance(position,shape!=null?shape.bounds.center:transform.position)<=lootReach;
    public bool TryLoot(PlayerWallet wallet,Vector3 collectorPosition,out int amount)
    {
        amount=0;
        if(wallet==null || MenuManager.BlocksGameplay || !CanLootAt(collectorPosition))return false;
        int low=Mathf.Clamp(minimumCash,1,1000000),high=Mathf.Clamp(maximumCash,low,1000000);
        amount=Random.Range(low,high+1);looted=true;wallet.AddCash(amount);return true;
    }
    public static TrainPassenger LootTarget(WeaponController weapons,Camera camera)
    {
        var passenger=FindAimedPassenger(weapons,camera,22f);
        return passenger!=null && passenger.CanLootAt(weapons.InteractionPosition)?passenger:null;
    }
    public static void UpdateGunThreat(WeaponController weapons, Camera camera, float range)
    {
        FindAimedPassenger(weapons,camera,range)?.Threaten();
    }
    private static TrainPassenger FindAimedPassenger(WeaponController weapons,Camera camera,float range)
    {
        if (weapons == null || camera == null || !weapons.IsAiming || MenuManager.BlocksGameplay || ShopCheckoutView.IsAimingAtUI) return null;
        var player=weapons.GetComponent<PlayerController>();
        if(player==null || player.IsVehicleSeated || player.IsExternallyControlled || player.IsPoseRecoveryLocked)return null;
        var hits = Physics.RaycastAll(camera.ViewportPointToRay(new Vector3(.5f,.5f,0)), range, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            var relay = hit.collider.GetComponentInParent<ImpactRelay>();
            if (hit.collider.transform.IsChildOf(weapons.transform) || (relay != null && relay.owner == weapons.GetComponent<PlayerController>())) continue;
            var passenger = hit.collider.GetComponentInParent<TrainPassenger>();
            return passenger; // Walls and other people block the aim ray.
        }
        return null;
    }
}
