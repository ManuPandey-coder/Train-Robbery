using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(275)]
[DisallowMultipleComponent]
public sealed class ShopManager : MonoBehaviour
{
    public static ShopManager Instance { get; private set; }
    [Header("Shop")]
    [SerializeField] private BoxCollider shopBoundary;
    [SerializeField] private Transform purchasePlatform;
    [SerializeField] private Vector2 platformSize = new Vector2(1.7f, 1.7f);
    [SerializeField] private ShopGunPickup[] products = Array.Empty<ShopGunPickup>();
    [SerializeField] private PlayerController player;
    [SerializeField] private ShopCheckoutView screen;
    [Header("Interaction")]
    [SerializeField, Min(1f)] private float checkoutReach = 2.7f;
    [SerializeField] private Transform entranceDoor;
    [UnityEngine.Serialization.FormerlySerializedAs("doorOpenAngle")]
    [SerializeField, Tooltip("Rotation from the imported open pose to the closed pose.")] private float doorCloseAngle = -95f;
    private Quaternion openDoorRotation;
    private Quaternion closedDoorRotation;
    private WeaponController weapons;
    private PlayerWallet wallet;
    private readonly List<ShopGunPickup> staged = new List<ShopGunPickup>();
    private int selectedItem;
    private float outsideSince = -1f;
    public event Action Changed;
    public string Message { get; private set; } = "Pick up items, drop them on the platform, then buy all.";
    public IReadOnlyList<ShopGunPickup> Basket => staged;
    public IReadOnlyList<ShopGunPickup> Products => products;
    public ShopGunPickup SelectedItem => staged.Count > 0 ? staged[Mathf.Clamp(selectedItem,0,staged.Count-1)] : null;
    public int Total => staged.Sum(item => item.Price);
    public int Balance => wallet != null ? wallet.Balance : 0;
    public int CarriedCount => products.Count(item => item != null && item.State == ShopGunPickup.ItemState.Carried);
    public bool IsInside => player != null && Contains(player.CameraAnchorPosition);
    public bool NearCheckout => player != null && purchasePlatform != null && IsInside &&
        !player.IsVehicleSeated && !player.IsExternallyControlled && !player.IsKnockedDown &&
        Vector3.Distance(player.CameraAnchorPosition, purchasePlatform.position + Vector3.up * .6f) <= checkoutReach;
    public bool CanBuy => NearCheckout && staged.Count > 0 && Total <= Balance;
    public string ActionLabel => NearCheckout ? CarriedCount > 0 ? "PLACE ALL" : "CHECKOUT" : "";
    private void Awake()
    {
        Instance = this;
        if(player == null) player = FindFirstObjectByType<PlayerController>();
        if(player != null) { weapons = player.GetComponent<WeaponController>(); wallet = player.GetComponent<PlayerWallet>(); }
        if(entranceDoor != null)
        {
            // The imported shop already has its door open. Keep that as the
            // open pose, and derive the closed pose rather than reversing them.
            openDoorRotation=entranceDoor.localRotation;
            Vector3 axis=entranceDoor.parent!=null?entranceDoor.parent.InverseTransformDirection(Vector3.up):Vector3.up;
            closedDoorRotation=Quaternion.AngleAxis(doorCloseAngle,axis)*openDoorRotation;
            entranceDoor.localRotation=closedDoorRotation;
        }
    }
    private void OnEnable()
    {
        Instance=this;
        if(player==null)player=FindFirstObjectByType<PlayerController>();
        if(player!=null){weapons=player.GetComponent<WeaponController>();wallet=player.GetComponent<PlayerWallet>();}
        if(wallet!=null){wallet.Changed-=Refresh;wallet.Changed+=Refresh;}
    }
    private void OnDisable()
    {
        if(wallet!=null)wallet.Changed-=Refresh;
        if(Instance==this)Instance=null;
    }
    private void Start()
    {
        foreach(var item in products)
            if(item != null && wallet != null && wallet.Owns(item.ItemId)) item.MarkPurchased();
        Refresh();
    }
    private void Update()
    {
        if(player == null || weapons == null) return;
        bool inside = IsInside;
        bool unpaidOutside=products.Any(item=>item!=null &&
            ((item.State==ShopGunPickup.ItemState.Carried && !inside) ||
             (item.State==ShopGunPickup.ItemState.Loose && !Contains(item.transform.position))));
        if(unpaidOutside)
        {
            if(outsideSince < 0f) outsideSince = Time.unscaledTime;
            if(Time.unscaledTime - outsideSince > .15f)
            {
                foreach(var item in products.Where(p => p != null &&
                    ((p.State==ShopGunPickup.ItemState.Carried && !inside) ||
                     (p.State==ShopGunPickup.ItemState.Loose && !Contains(p.transform.position)))).ToArray()) ReturnItem(item);
                Message = "Unpaid items returned to the shop. Purchase them before leaving."; Refresh();
            }
        }
        else outsideSince = -1f;
        if(entranceDoor != null && !MenuManager.BlocksGameplay)
        {
            // Measure from the stationary hinge, not the swinging door bounds.
            bool near = Vector3.Distance(player.CameraAnchorPosition,entranceDoor.position) < 2.6f;
            Quaternion rotation = near ? openDoorRotation : closedDoorRotation;
            entranceDoor.localRotation = Quaternion.Slerp(entranceDoor.localRotation,rotation,1f-Mathf.Exp(-7f*Time.deltaTime));
        }
    }
    private void LateUpdate() => ShopGunPickup.UpdateAimHighlight(weapons,Camera.main);
    private void FixedUpdate()
    {
        if(purchasePlatform==null)return;
        foreach(var item in products)
        {
            if(item==null || item.State!=ShopGunPickup.ItemState.Loose)continue;
            var prop=item.GetComponent<CarryableItem>();if(prop==null || prop.Holder!=null)continue;
            Bounds bounds=prop.WorldBounds;Vector3 offset=bounds.center-purchasePlatform.position;
            if(Mathf.Abs(offset.x)<platformSize.x*.5f && Mathf.Abs(offset.z)<platformSize.y*.5f &&
                bounds.min.y>=purchasePlatform.position.y-.04f && bounds.min.y<=purchasePlatform.position.y+.075f &&
                Mathf.Abs(prop.Body.linearVelocity.y)<.6f)
                StageCarriedItem(item);
        }
    }
    public bool Contains(Vector3 position)
    {
        if(shopBoundary == null) return false;
        Vector3 local = shopBoundary.transform.InverseTransformPoint(position) - shopBoundary.center;
        Vector3 half = shopBoundary.size * .5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }
    public bool TryBorrow(ShopGunPickup item, WeaponController owner)
    {
        return item!=null && owner==weapons && owner.GetComponent<ObjectCarryController>()!=null &&
            owner.GetComponent<ObjectCarryController>().TryPickup(item.GetComponent<CarryableItem>());
    }
    public bool TakePhysicalItem(ShopGunPickup item)
    {
        if(item==null || !products.Contains(item) || MenuManager.BlocksGameplay)return false;
        if(item.State!=ShopGunPickup.ItemState.Purchased && (!IsInside || !Contains(item.transform.position)))return false;
        staged.Remove(item);item.MarkCarried();
        Message = item.DisplayName + " selected. Bring it to the purchase platform.";
        LayoutBasket(); Refresh(); return true;
    }
    public bool StageCarriedItem(ShopGunPickup item)
    {
        if(item==null || !products.Contains(item) || item.State==ShopGunPickup.ItemState.Purchased)return false;
        // Physical landings work even when the player has walked away from checkout.
        if(item.GetComponent<CarryableItem>()?.Holder!=null && !NearCheckout)return false;
        if(!staged.Contains(item))staged.Add(item);
        item.MarkStaged();LayoutBasket();Message="Review your items, then buy the entire basket.";Refresh();return true;
    }
    public bool PlacePhysicalItem(ObjectCarryController holder)
    {
        if(!NearCheckout || holder==null || !holder.IsHolding)return false;
        var bounds=holder.HeldItem.WorldBounds;
        holder.ReleaseAt(purchasePlatform.position+Vector3.up*(bounds.extents.y+.025f));
        return true;
    }
    public void Interact()
    {
        if(!NearCheckout || MenuManager.BlocksGameplay) return;
        if(CarriedCount > 0 || (player.GetComponent<ObjectCarryController>()!=null && player.GetComponent<ObjectCarryController>().IsHolding)) PlaceAllCarriedItems();
        Message="Aim at a screen button and use it to review or buy your items.";Refresh();
    }
    public void PlaceAllCarriedItems()
    {
        if(!NearCheckout) return;
        foreach(var item in products.Where(p => p != null && p.State == ShopGunPickup.ItemState.Carried))
        {
            if(item.WeaponIndex >= 0) weapons.RemoveBorrowedShopGun(item.WeaponIndex);
            StageCarriedItem(item);
        }
        var holder=player.GetComponent<ObjectCarryController>();
        if(holder!=null && holder.IsHolding)holder.TryPlace();
        LayoutBasket();
        Message = staged.Count > 0 ? "Review your items, then buy the entire basket." : "Place selected items on the platform.";
        Refresh();
    }
    private void LayoutBasket()
    {
        if(purchasePlatform == null) return;
        int columns = Mathf.Min(3,Mathf.Max(1,staged.Count));
        int rows = Mathf.CeilToInt(staged.Count/(float)columns);
        for(int i=0;i<staged.Count;i++)
        {
            float x=((i%columns+.5f)/columns-.5f)*platformSize.x;
            float z=((i/columns+.5f)/Mathf.Max(1,rows)-.5f)*platformSize.y;
            staged[i].PlaceOnSurface(purchasePlatform.position + new Vector3(x,0f,z));
        }
        selectedItem = Mathf.Clamp(selectedItem,0,Mathf.Max(0,staged.Count-1));
    }
    public bool BuyAll()
    {
        if(!NearCheckout || wallet == null) return false;
        if(staged.Count == 0) { Message="The platform is empty."; Refresh(); return false; }
        int total=Total;
        if(total > Balance) { Message="Not enough cash. Return an item or add funds."; Refresh(); return false; }
        string[] ids=staged.Select(item=>item.ItemId).ToArray();
        if(!wallet.TryPurchase(total,ids)) { Message="Purchase could not be completed."; Refresh(); return false; }
        int count=staged.Count;
        foreach(var item in staged)
        {
            item.MarkPurchased();
            if(item.WeaponIndex >= 0) weapons.CollectShopGun(item.WeaponIndex);
        }
        staged.Clear(); selectedItem=0;
        Message="Purchased "+count+" item"+(count==1?"":"s")+" for $"+total+". You may take them outside.";
        Refresh(); return true;
    }
    public void SelectItem(int index) { selectedItem=Mathf.Clamp(index,0,Mathf.Max(0,staged.Count-1)); Refresh(); }
    public void StepSelection(int delta)
    {
        if(staged.Count>0) selectedItem=(selectedItem+delta+staged.Count)%staged.Count;
        Refresh();
    }
    public void ReturnSelected() { if(SelectedItem!=null)ReturnItem(SelectedItem); }
    public void ReturnItem(ShopGunPickup item)
    {
        if(item == null || item.State == ShopGunPickup.ItemState.Purchased) return;
        if(item.WeaponIndex >= 0 && weapons != null) weapons.RemoveBorrowedShopGun(item.WeaponIndex);
        staged.Remove(item); item.ReturnToDisplay(); LayoutBasket();
        Message="Item returned to its display."; Refresh();
    }
    public void Refresh() => Changed?.Invoke();
    private void OnDestroy()
    {
        if(wallet!=null)wallet.Changed-=Refresh;
        if(Instance==this)Instance=null;
    }
}
