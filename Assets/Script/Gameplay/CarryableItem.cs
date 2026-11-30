using System.Collections.Generic;
using UnityEngine;

// Add this to a Rigidbody prop to explicitly allow carrying it (including kinematic displays).
[DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
public sealed class CarryableItem : MonoBehaviour
{
    [SerializeField] private bool canCarry = true;
    private readonly List<(Collider item, Collider player)> ignoredPairs = new List<(Collider, Collider)>();
    private float releasedAt;
    private bool gravity;
    private RigidbodyConstraints constraints;
    private CollisionDetectionMode collisionMode;
    public Rigidbody Body { get; private set; }
    public ObjectCarryController Holder { get; private set; }
    public bool CanCarry => canCarry && Holder == null;
    public ShopGunPickup ShopItem => GetComponent<ShopGunPickup>();
    public Bounds WorldBounds
    {
        get
        {
            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            bool found = false;
            foreach (var collider in GetComponentsInChildren<Collider>())
                if (collider.enabled && !collider.isTrigger && collider.attachedRigidbody == Body)
                { if (!found) { bounds = collider.bounds; found = true; } else bounds.Encapsulate(collider.bounds); }
            return bounds;
        }
    }
    private void Awake() => Body = GetComponent<Rigidbody>();
    public void BeginCarry(ObjectCarryController holder, Collider[] playerColliders)
    {
        if (Body == null) Body = GetComponent<Rigidbody>();
        GetComponent<TrainCargo>()?.LeaveTrain();
        RestoreIgnoredPairs(true);
        gravity = Body.useGravity; constraints = Body.constraints; collisionMode = Body.collisionDetectionMode;
        Holder = holder;
        if (!Body.isKinematic) { Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero; }
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Body.isKinematic = true; Body.useGravity = false; Body.constraints = RigidbodyConstraints.None;
        foreach (var own in GetComponentsInChildren<Collider>())
            if (own.enabled && !own.isTrigger && own.attachedRigidbody == Body)
                foreach (var player in playerColliders)
                    if (player != null && !Physics.GetIgnoreCollision(own, player))
                    { Physics.IgnoreCollision(own, player, true); ignoredPairs.Add((own, player)); }
    }
    public void Release(Vector3 velocity)
    {
        if (Holder == null) return;
        Holder = null;
        Body.isKinematic = false; Body.useGravity = gravity; Body.constraints = constraints;
        Body.collisionDetectionMode = ShopItem != null || GetComponent<TrainCargo>()!=null ? CollisionDetectionMode.ContinuousDynamic : collisionMode;
        Body.linearVelocity = velocity; Body.angularVelocity = Vector3.zero;
        Body.WakeUp(); releasedAt = Time.time;
    }
    public void Park()
    {
        if (Body == null) Body = GetComponent<Rigidbody>();
        if (Holder != null) Holder.Detach(this);
        Holder = null;
        if (!Body.isKinematic) { Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero; }
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Body.isKinematic = true; Body.useGravity = true; releasedAt = Time.time;
    }
    private void FixedUpdate()
    {
        if (Holder == null && Time.time - releasedAt > .2f) RestoreIgnoredPairs(false);
    }
    private void RestoreIgnoredPairs(bool force)
    {
        for (int i = ignoredPairs.Count - 1; i >= 0; i--)
        {
            var pair = ignoredPairs[i];
            if (pair.item != null && pair.player != null)
            {
                // Keep the player ignored only until a released item has cleared their body.
                if (!force && pair.item.bounds.Intersects(pair.player.bounds)) continue;
                Physics.IgnoreCollision(pair.item, pair.player, false);
            }
            ignoredPairs.RemoveAt(i);
        }
    }
    private void OnDisable()
    {
        if (Holder != null) Holder.Detach(this);
        Holder = null;
        RestoreIgnoredPairs(true);
    }
    private void OnDestroy() => RestoreIgnoredPairs(true);
}
