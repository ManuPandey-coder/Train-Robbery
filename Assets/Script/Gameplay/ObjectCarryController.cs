using System;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(350)]
public sealed class ObjectCarryController : MonoBehaviour
{
    [Header("Object pickup")]
    [SerializeField, Min(.5f)] private float pickupReach = 3.5f;
    [SerializeField, Min(1f)] private float maximumMass = 30f;
    [SerializeField, Min(.2f)] private float maximumSize = 1.6f;
    [SerializeField, Range(.5f,1.5f)] private float holdDistance = .85f;
    [SerializeField, Min(0f)] private float throwSpeed = 9f;
    private PlayerController player;
    private WeaponController weapons;
    private Camera view;
    private Collider[] playerColliders;
    private Quaternion rotationFromView;
    private Vector3 centerFromBody;
    private ArmPoseDriver.Arm leftArm, rightArm;
    public CarryableItem HeldItem { get; private set; }
    public bool IsHolding => HeldItem != null;
    public bool CanInteract => player != null && !MenuManager.BlocksGameplay && !player.IsVehicleSeated &&
        !player.IsExternallyControlled && !player.IsKnockedDown && !player.IsPoseRecoveryLocked;
    public bool CanStore => IsHolding && HeldItem.ShopItem != null && weapons != null &&
        weapons.IsOwned(HeldItem.ShopItem.WeaponIndex);
    public bool CanPlace => IsHolding && ((ShopManager.Instance != null && ShopManager.Instance.NearCheckout) ||
        (HeldItem.GetComponent<TrainCargo>()!=null && CargoSalePlatform.Instance!=null && CargoSalePlatform.Instance.IsNear(player.CameraAnchorPosition)));
    private void Awake()
    {
        player = GetComponent<PlayerController>(); weapons = GetComponent<WeaponController>(); view = Camera.main;
        playerColliders = GetComponentsInChildren<Collider>(true);
    }
    private void Start()
    {
        leftArm = new ArmPoseDriver.Arm(player.LeftUpperArm, player.LeftForearm, player.LeftHand, player.Pelvis);
        rightArm = new ArmPoseDriver.Arm(player.RightUpperArm, player.RightForearm, player.RightHand, player.Pelvis);
    }
    private bool IsPlayer(Collider collider)
    {
        var relay = collider.GetComponentInParent<ImpactRelay>();
        return collider.transform.IsChildOf(transform) || (relay != null && relay.owner == player);
    }
    private Rigidbody FindAimedBody()
    {
        if (!CanInteract || IsHolding || ShopCheckoutView.IsAimingAtUI) return null;
        if (view == null) view = Camera.main;
        if (view == null) return null;
        var hits = Physics.SphereCastAll(view.ViewportPointToRay(new Vector3(.5f,.5f,0)), .035f,
            Vector3.Distance(view.transform.position, player.CameraAnchorPosition) + pickupReach + 1f, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (IsPlayer(hit.collider)) continue;
            var body = hit.rigidbody;
            if (body == null || Vector3.Distance(player.CameraAnchorPosition, hit.point) > pickupReach) return null;
            var item = body.GetComponent<CarryableItem>();
            // Unmarked dynamic props work too; vehicles, people and jointed machinery do not.
            if (body.GetComponentInParent<PlayerController>() != null || body.GetComponentInParent<VehicleController>() != null ||
                body.GetComponent<Joint>() != null || body.mass > maximumMass ||
                (item == null && body.isKinematic) || (item != null && !item.CanCarry)) return null;
            Bounds bounds = item != null ? item.WorldBounds : hit.collider.bounds;
            if (bounds.size.x > maximumSize || bounds.size.y > maximumSize || bounds.size.z > maximumSize) return null;
            return body;
        }
        return null;
    }
    public bool HasAimedItem => FindAimedBody() != null;
    public bool TryPickupAimed()
    {
        var body = FindAimedBody();
        if (body == null) return false;
        var item = body.GetComponent<CarryableItem>();
        if (item == null) item = body.gameObject.AddComponent<CarryableItem>();
        return TryPickup(item);
    }
    public bool TryPickup(CarryableItem item)
    {
        if (!CanInteract || IsHolding || item == null || !item.CanCarry ||
            Vector3.Distance(player.CameraAnchorPosition,item.WorldBounds.ClosestPoint(player.CameraAnchorPosition)) > pickupReach) return false;
        var shopItem = item.ShopItem;
        if (shopItem != null && !shopItem.BeginPhysicalCarry()) return false;
        weapons?.HolsterForCarry();
        HeldItem = item;
        if (view == null) view = Camera.main;
        rotationFromView = Quaternion.Inverse(view.transform.rotation) * item.transform.rotation;
        centerFromBody = Quaternion.Inverse(item.transform.rotation) * (item.WorldBounds.center - item.transform.position);
        item.BeginCarry(this, playerColliders);
        return true;
    }
    public void UseFromHud()
    {
        if (!CanInteract) return;
        if (ShopCheckoutView.TryUseAimedControl()) return;
        if (IsHolding) { if (!TryPlace()) DropFromHud(); return; }
        if (!TryPickupAimed()) weapons?.UseWithoutCarry();
    }
    public bool TryPlace()
    {
        if (!CanInteract || !CanPlace) return false;
        if(HeldItem.GetComponent<TrainCargo>()!=null && CargoSalePlatform.Instance!=null && CargoSalePlatform.Instance.PlaceCarried(this))return true;
        if (HeldItem.ShopItem != null && HeldItem.ShopItem.State != ShopGunPickup.ItemState.Purchased)
            return ShopManager.Instance.StageCarriedItem(HeldItem.ShopItem);
        return ShopManager.Instance.PlacePhysicalItem(this);
    }
    private Vector3 InheritedVelocity => player != null && player.PhysicsBody != null ? player.PhysicsBody.linearVelocity : Vector3.zero;
    public void DropFromHud() => Release(InheritedVelocity);
    public void ThrowFromHud()
    {
        if (!CanInteract || view == null) return;
        Release(InheritedVelocity + view.transform.forward * throwSpeed + Vector3.up * .8f);
    }
    public void StoreFromHud()
    {
        if (!CanInteract || !CanStore) return;
        var item = HeldItem.ShopItem; int index = item.WeaponIndex;
        item.MarkPurchased(); // Return the world display; ownership is already in the inventory.
        weapons.SelectWeapon(index);
    }
    public void ReleaseAt(Vector3 center)
    {
        if (!IsHolding) return;
        var item = HeldItem; var body = item.Body;
        body.position += center - item.WorldBounds.center;
        Release(InheritedVelocity);
    }
    private void Release(Vector3 velocity)
    {
        if (!IsHolding) return;
        var item = HeldItem;
        item.Release(velocity); Detach(item);
        item.ShopItem?.MarkDropped();
    }
    public void Detach(CarryableItem item)
    {
        if (HeldItem != item) return;
        HeldItem = null;
        if (player != null) { player.ArmsReserved = player.SupportHandReserved = false; player.ResetUpperBodyAfterGrip(); }
    }
    private void Update()
    {
        if (IsHolding && player != null && (player.IsVehicleSeated || player.IsExternallyControlled || player.IsKnockedDown)) DropFromHud();
        if (!CanInteract || Application.isMobilePlatform || !IsHolding) return;
        if (Input.GetKeyDown(KeyCode.G)) DropFromHud();
        else if (Input.GetKeyDown(KeyCode.I)) StoreFromHud();
        else if (!ShopCheckoutView.IsAimingAtUI && Input.GetMouseButtonDown(0) &&
            (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())) ThrowFromHud();
    }
    private void FixedUpdate()
    {
        if (!IsHolding || view == null || MenuManager.BlocksGameplay) return;
        var item = HeldItem;
        Quaternion rotation = view.transform.rotation * rotationFromView;
        var bounds = item.WorldBounds;
        float radius = Mathf.Clamp(bounds.extents.magnitude, .05f, .45f);
        var cameraController=view.GetComponent<PlayerCamera>();
        Vector3 eye = cameraController!=null && cameraController.IsFirstPerson ? view.transform.position :
            player.CameraAnchorPosition + Vector3.up * .65f;
        Vector3 center = eye + view.transform.forward * Mathf.Max(holdDistance, radius + .35f) - Vector3.up * .22f;
        Vector3 delta = center - eye;
        var hits = Physics.SphereCastAll(eye, radius, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
            if (!IsPlayer(hit.collider) && hit.rigidbody != item.Body)
            { center = eye + delta.normalized * Mathf.Max(.08f, hit.distance - .025f); break; }
        item.Body.MoveRotation(rotation);
        item.Body.MovePosition(center - rotation * centerFromBody);
    }
    private void LateUpdate()
    {
        if (!IsHolding || !CanInteract || leftArm == null || rightArm == null) return;
        Bounds bounds = HeldItem.WorldBounds;
        Vector3 side = view.transform.right;
        float width = Mathf.Clamp(bounds.extents.magnitude * .65f, .08f, .26f);
        Vector3 grip = bounds.center - Vector3.up * Mathf.Min(bounds.extents.y, .12f);
        ArmPoseDriver.Solve(leftArm, grip - side * width, player.Pelvis.rotation * leftArm.restHandFromPelvis, -side + Vector3.down);
        ArmPoseDriver.Solve(rightArm, grip + side * width, player.Pelvis.rotation * rightArm.restHandFromPelvis, side + Vector3.down);
        player.ArmsReserved = player.SupportHandReserved = true;
    }
    private void OnDisable() => DropFromHud();
}
