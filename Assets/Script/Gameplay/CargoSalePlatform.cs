using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CargoSalePlatform : MonoBehaviour
{
    [SerializeField] private Transform surface;
    [SerializeField] private Vector2 platformSize = new Vector2(3f,2.5f);
    [SerializeField, Min(1f)] private float interactionReach = 3.5f;
    [SerializeField] private TMP_Text readout;
    public static CargoSalePlatform Instance { get; private set; }
    public Vector3 SurfacePosition => surface!=null?surface.position:transform.position;
    private float nextRefresh;
    public bool IsNear(Vector3 position) => Vector3.Distance(position,SurfacePosition+Vector3.up*.65f)<=interactionReach;
    private void OnEnable() => Instance=this;
    private void OnDisable() {if(Instance==this)Instance=null;}
    public List<TrainCargo> CargoOnPlatform()
    {
        var result=new List<TrainCargo>();
        Vector3 center=SurfacePosition;
        foreach(var collider in Physics.OverlapBox(center+Vector3.up*.6f,new Vector3(platformSize.x*.5f,.7f,platformSize.y*.5f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
        {
            var cargo=collider.GetComponentInParent<TrainCargo>();
            if(cargo==null || cargo.Sold || cargo.IsParkedOnTrain || result.Contains(cargo))continue;
            var item=cargo.GetComponent<CarryableItem>();
            if(item==null || item.Holder!=null)continue;
            Bounds bounds=item.WorldBounds;Vector3 offset=bounds.center-center;
            if(Mathf.Abs(offset.x)>platformSize.x*.5f || Mathf.Abs(offset.z)>platformSize.y*.5f ||
                bounds.min.y<center.y-.06f || bounds.min.y>center.y+.15f)continue;
            result.Add(cargo);
        }
        return result;
    }
    public int Total
    {
        get{int total=0;foreach(var cargo in CargoOnPlatform())total+=cargo.SaleValue;return total;}
    }
    public bool PlaceCarried(ObjectCarryController holder)
    {
        if(holder==null || !holder.IsHolding || holder.HeldItem.GetComponent<TrainCargo>()==null ||
            !IsNear(holder.GetComponent<PlayerController>().CameraAnchorPosition))return false;
        var body=holder.HeldItem.Body;var bounds=holder.HeldItem.WorldBounds;
        int count=CargoOnPlatform().Count;
        if(count>=6)return false;
        Vector3 offset=new Vector3((count%3-1)*.7f,0,((count/3)%2-.5f)*.75f);
        holder.ReleaseAt(SurfacePosition+offset+Vector3.up*(bounds.extents.y+.025f));
        body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;
        return true;
    }
    public int SellAll(PlayerWallet wallet,Vector3 collectorPosition)
    {
        if(wallet==null || MenuManager.BlocksGameplay || !IsNear(collectorPosition))return 0;
        int total=0;
        foreach(var cargo in CargoOnPlatform())if(cargo.MarkSold())total+=cargo.SaleValue;
        if(total>0)wallet.AddCash(total);
        RefreshReadout();return total;
    }
    private void Update()
    {
        if(Time.unscaledTime<nextRefresh)return;
        nextRefresh=Time.unscaledTime+.2f;RefreshReadout();
    }
    private void RefreshReadout()
    {
        if(readout==null)return;
        var crates=CargoOnPlatform();int total=0;foreach(var cargo in crates)total+=cargo.SaleValue;
        readout.text="CARGO BUYER\n"+crates.Count+" BOX"+(crates.Count==1?"":"ES")+"   /   $"+total+"\nPLACE BOXES HERE\nUSE SELL TO CASH OUT";
    }
}
