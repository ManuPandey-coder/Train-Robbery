using System.Collections.Generic;
using UnityEngine;

// World stock can be physically carried and thrown. Equipping is a separate owned-item action.
[DisallowMultipleComponent]
public sealed class ShopGunPickup : MonoBehaviour
{
    public enum ItemState { Display, Carried, OnPlatform, Purchased, Loose }
    [SerializeField] private int weaponIndex;
    [SerializeField] private string displayName;
    [SerializeField, Min(0)] private int price = 150;
    [SerializeField, TextArea(2,5)] private string description;
    [SerializeField] private ShopManager shop;
    [SerializeField] private GunDefinition gun;
    [SerializeField] private TMPro.TMP_Text priceLabel;
    [SerializeField, Min(.5f)] private float pickupReach = 3.5f;
    private Vector3 displayPosition;
    private Quaternion displayRotation;
    private static readonly List<ShopGunPickup> available = new List<ShopGunPickup>();
    public static ShopGunPickup AimedItem { get; private set; }
    private Renderer itemRenderer;
    private Material[] normalMaterials, highlightMaterials;
    private bool highlighted;
    public string DisplayName => displayName;
    public int WeaponIndex => weaponIndex;
    public int Price => price;
    public string Description => description;
    public string ItemId => gun != null ? gun.name : "shop."+displayName;
    public GunDefinition Gun => gun;
    public ItemState State { get; private set; }
    private void Awake() { displayPosition=transform.position;displayRotation=transform.rotation; }
    private void OnEnable() { if(!available.Contains(this)) available.Add(this); }
    private void OnDisable()
    {
        SetHighlighted(false);available.Remove(this);
        if(AimedItem==this)AimedItem=null;
    }
    public void Configure(int index,string label) { weaponIndex=index;displayName=label; }
    public void ConfigureShop(ShopManager owner,GunDefinition definition,int cost,string details)
    { shop=owner;gun=definition;price=Mathf.Max(0,cost);description=details; }
    public void SetPriceLabel(TMPro.TMP_Text label) => priceLabel=label;
    public bool TryTake(WeaponController weapons)
    {
        if(weapons==null || Vector3.Distance(weapons.InteractionPosition,transform.position)>pickupReach) return false;
        var carry=weapons.GetComponent<ObjectCarryController>();
        return carry!=null && carry.TryPickup(GetComponent<CarryableItem>());
    }
    public bool BeginPhysicalCarry() => shop!=null && shop.TakePhysicalItem(this);
    public void MarkCarried() { if(State!=ItemState.Purchased)State=ItemState.Carried;gameObject.SetActive(true); }
    public void MarkDropped() { if(State!=ItemState.Purchased)State=ItemState.Loose;shop?.Refresh(); }
    public void MarkStaged() { GetComponent<CarryableItem>()?.Park();State=ItemState.OnPlatform;gameObject.SetActive(true); }
    public void MarkPurchased()
    {
        GetComponent<CarryableItem>()?.Park();
        State=ItemState.Purchased;transform.SetPositionAndRotation(displayPosition,displayRotation);gameObject.SetActive(true);
        if(priceLabel!=null)priceLabel.text=displayName.ToUpperInvariant()+"\nOWNED";
    }
    public void PlaceOnSurface(Vector3 point)
    {
        var renderer=GetComponent<Renderer>();
        if(renderer!=null)transform.position+=point-renderer.bounds.center+Vector3.up*(renderer.bounds.extents.y+.012f);
    }
    public void ReturnToDisplay()
    { GetComponent<CarryableItem>()?.Park();transform.SetPositionAndRotation(displayPosition,displayRotation);State=ItemState.Display;gameObject.SetActive(true); }
    public static ShopGunPickup FindNearest(WeaponController weapons,Camera camera)
    {
        if(weapons==null || camera==null || MenuManager.BlocksGameplay || ShopCheckoutView.IsAimingAtUI)return null;
        var holder=weapons.GetComponent<ObjectCarryController>();
        if(holder!=null && holder.IsHolding)return null;
        Ray ray=camera.ViewportPointToRay(new Vector3(.5f,.5f,0));
        float range=Vector3.Distance(camera.transform.position,weapons.InteractionPosition)+5f;
        var hits=Physics.SphereCastAll(ray,.035f,range,~0,QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
        foreach(var hit in hits)
        {
            var relay=hit.collider.GetComponentInParent<ImpactRelay>();
            if(hit.transform.IsChildOf(weapons.transform) || (relay!=null && relay.owner==weapons.GetComponent<PlayerController>()))continue;
            var item=hit.collider.GetComponentInParent<ShopGunPickup>();
            if(item==null)return null;
            if(!item.isActiveAndEnabled || (item.State==ItemState.Purchased && !weapons.IsOwned(item.weaponIndex)) ||
                item.shop==null || (item.State!=ItemState.Purchased && !item.shop.IsInside) || Vector3.Distance(weapons.InteractionPosition,item.transform.position)>item.pickupReach)return null;
            return item;
        }
        return null;
    }
    public static void UpdateAimHighlight(WeaponController weapons,Camera camera)
    {
        var next=FindNearest(weapons,camera);
        if(AimedItem==next)return;
        if(AimedItem!=null)AimedItem.SetHighlighted(false);
        AimedItem=next;
        if(AimedItem!=null)AimedItem.SetHighlighted(true);
    }
    private void SetHighlighted(bool value)
    {
        if(highlighted==value)return;
        if(itemRenderer==null)itemRenderer=GetComponent<Renderer>();
        if(itemRenderer==null)return;
        if(normalMaterials==null)normalMaterials=itemRenderer.sharedMaterials;
        if(value && highlightMaterials==null)
        {
            highlightMaterials=new Material[normalMaterials.Length];
            for(int i=0;i<normalMaterials.Length;i++)
            {
                var material=new Material(normalMaterials[i]);material.name="Aimed shop item";
                material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",new Color(1.2f,.7f,.08f));
                if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",new Color(.75f,.48f,.08f));
                highlightMaterials[i]=material;
            }
        }
        highlighted=value;itemRenderer.sharedMaterials=value?highlightMaterials:normalMaterials;
    }
    private void OnDestroy()
    {
        if(highlightMaterials!=null)foreach(var material in highlightMaterials)if(material!=null)Destroy(material);
    }
}
