using System;
using System.Linq;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(320)]
public sealed class WeaponController : MonoBehaviour
{
    [Header("Built-in robber guns")]
    [SerializeField] private GunDefinition[] guns = Array.Empty<GunDefinition>();
    [SerializeField] private int selectedWeapon;
    [SerializeField] private bool startEquipped;
    [SerializeField] private bool autoReload = true;
    [Header("Aiming")]
    [SerializeField, Range(2f,30f)] private float aimSharpness = 12f;
    [SerializeField] private Vector3 handOffset = new Vector3(.2f,-.03f,.38f);
    private PlayerController player;
    private ObjectCarryController carry;
    private ArmPoseDriver.Arm rightArm,leftArm;
    private Camera view;
    private bool holstered, virtualAim, virtualFire, reloading;
    private float nextShot,reloadEnd,aimBlend;
    private Quaternion smoothedHand;
    private bool poseReady;
    private bool[] ownedGuns;
    private bool[] borrowedGuns;
    public int WeaponCount { get { DiscoverGuns(); return guns.Length; } }
    public int SelectedWeapon => selectedWeapon;
    public GunDefinition HeldWeapon => !holstered && IsAvailable(selectedWeapon) ? guns[selectedWeapon] : null;
    public bool HasOwnedWeapons => ownedGuns!=null && ownedGuns.Any(owned=>owned);
    public bool HasAvailableWeapons => HasOwnedWeapons || (borrowedGuns!=null && borrowedGuns.Any(value=>value));
    public bool IsAvailable(int index) => IsOwned(index) || (borrowedGuns!=null && index>=0 && index<borrowedGuns.Length && borrowedGuns[index]);
    public Vector3 InteractionPosition => player!=null ? player.CameraAnchorPosition : transform.position;
    public Vector3 InteractionEyePosition => player!=null && player.Head!=null ? player.Head.position : InteractionPosition+Vector3.up*.7f;
    public bool IsOwned(int index) => ownedGuns!=null && index>=0 && index<ownedGuns.Length && ownedGuns[index];
    public ShopGunPickup NearbyShopGun => player!=null && !MenuManager.BlocksGameplay && !player.IsVehicleSeated &&
        !player.IsExternallyControlled && !player.IsPoseRecoveryLocked ? ShopGunPickup.FindNearest(this,view) : null;
    public bool IsAiming => isActiveAndEnabled && HeldWeapon!=null &&
        (FirstPerson || virtualAim || (!Application.isMobilePlatform && Input.GetMouseButton(1)));
    private bool FirstPerson => view!=null && view.GetComponent<PlayerCamera>()!=null && view.GetComponent<PlayerCamera>().IsFirstPerson;
    public bool IsReloading => reloading;
    public Vector3 AimForward => view != null ? view.transform.forward : transform.forward;
    public float ReloadProgress => !reloading || HeldWeapon==null ? 0f : 1f-(reloadEnd-Time.time)/HeldWeapon.ReloadSeconds;

    private void Awake()
    {
        player=GetComponent<PlayerController>(); view=Camera.main; carry=GetComponent<ObjectCarryController>();
        DiscoverGuns(); holstered=!startEquipped;
        ownedGuns=new bool[guns.Length];
        borrowedGuns=new bool[guns.Length];
        if(startEquipped) Array.Fill(ownedGuns,true);
        var wallet=GetComponent<PlayerWallet>();
        if(wallet!=null)for(int i=0;i<guns.Length;i++)ownedGuns[i]|=wallet.Owns(guns[i].name);
        HideAll();
    }
    private void Start() { CacheArms(); RefreshVisibility(); }
    public void DiscoverGuns()
    {
        if(guns==null || guns.Length==0 || guns.Any(g=>g==null))
            guns=GetComponentsInChildren<GunDefinition>(true).OrderBy(g=>g.name,StringComparer.Ordinal).ToArray();
    }
    public string GetWeaponName(int index) => index>=0 && index<WeaponCount ? guns[index].DisplayName : "";
    public Sprite GetInventoryIcon(int index) => index>=0 && index<WeaponCount ? guns[index].InventoryIcon : null;
    public void SelectWeapon(int index)
    {
        if(!IsAvailable(index) || MenuManager.BlocksGameplay) return;
        if(carry!=null && carry.IsHolding)carry.DropFromHud();
        selectedWeapon=index; holstered=false; reloading=false; poseReady=false;
        RefreshVisibility();
    }
    public void ToggleHolster()
    {
        if(MenuManager.BlocksGameplay || !HasAvailableWeapons) return;
        holstered=!holstered; reloading=false; poseReady=false;
        RefreshVisibility();
        if(holstered && player!=null) player.ResetUpperBodyAfterGrip();
    }
    public bool CollectShopGun(int index)
    {
        if(index<0 || index>=WeaponCount || ownedGuns==null || IsOwned(index) || MenuManager.BlocksGameplay) return false;
        ownedGuns[index]=true;
        if(borrowedGuns!=null)borrowedGuns[index]=false;
        SelectWeapon(index);
        return true;
    }
    public bool BorrowShopGun(int index)
    {
        if(index<0 || index>=WeaponCount || borrowedGuns==null || IsAvailable(index) || MenuManager.BlocksGameplay) return false;
        borrowedGuns[index]=true;SelectWeapon(index);return true;
    }
    public void RemoveBorrowedShopGun(int index)
    {
        if(borrowedGuns==null || index<0 || index>=borrowedGuns.Length) return;
        borrowedGuns[index]=false;
        if(index==selectedWeapon && !IsOwned(index))
        {
            holstered=true;reloading=false;poseReady=false;
            if(player!=null)player.ResetUpperBodyAfterGrip();
        }
        RefreshVisibility();
    }
    public bool TakeNearbyShopGun()
    {
        ShopGunPickup pickup=NearbyShopGun;
        return pickup!=null && pickup.TryTake(this);
    }
    public void UseFromHud()
    {
        if(carry!=null){carry.UseFromHud();return;}
        UseWithoutCarry();
    }
    public void HolsterForCarry()
    {
        holstered=true;reloading=false;poseReady=false;ClearTouchInput();HideAll();
        if(player!=null)player.ResetUpperBodyAfterGrip();
    }
    public void UseWithoutCarry()
    {
        if(ShopCheckoutView.TryUseAimedControl())return;
        if(TakeNearbyShopGun())return;
        if(ShopManager.Instance!=null && ShopManager.Instance.NearCheckout)
        { ShopManager.Instance.Interact();return; }
        ToggleHolster();
    }
    public void SetVirtualAim(bool held) => virtualAim=held;
    public void QueueVirtualFire() => virtualFire=true;
    public void ClearTouchInput() { virtualAim=false;virtualFire=false; }
    public void ReloadFromHud() => BeginReload();
    public bool BeginReload()
    {
        if(!CanUse() || reloading || !HeldWeapon.CanReload) return false;
        reloading=true; reloadEnd=Time.time+HeldWeapon.ReloadSeconds; return true;
    }
    public void PrepareForVehicleSeat()
    {
        reloading=false; ClearTouchInput(); HideAll(); poseReady=false;
        if(player!=null){player.ArmsReserved=false;player.SupportHandReserved=false;player.ResetUpperBodyAfterGrip();}
    }
    private bool CanUse() => !MenuManager.BlocksGameplay && (carry==null || !carry.IsHolding) && player!=null && !player.IsVehicleSeated &&
        !player.IsExternallyControlled && !player.IsPoseRecoveryLocked && HeldWeapon!=null;
    private void Update()
    {
        if(MenuManager.BlocksGameplay || player==null || player.IsVehicleSeated ||
            player.IsExternallyControlled || player.IsPoseRecoveryLocked) {virtualFire=false;return;}
        UpdateReload();
        if(ShopCheckoutView.IsAimingAtUI)
        {
            virtualFire=false;
            if(!Application.isMobilePlatform && Input.GetKeyDown(KeyCode.E))UseFromHud();
            return;
        }
        for(int i=0;i<guns.Length;i++)
            if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) SelectWeapon(i);
        if(Input.GetKeyDown(KeyCode.H)) ToggleHolster();
        if(!Application.isMobilePlatform && Input.GetKeyDown(KeyCode.E)) UseFromHud();
        if(!Application.isMobilePlatform && Input.GetKeyDown(KeyCode.B)) ShopManager.Instance?.Interact();
        if(!CanUse()) return;
        bool overUi=UnityEngine.EventSystems.EventSystem.current!=null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        if(!Application.isMobilePlatform && Input.GetKeyDown(KeyCode.R)) BeginReload();
        bool fire=virtualFire || (!Application.isMobilePlatform && !overUi && Input.GetMouseButtonDown(0));
        virtualFire=false;
        if(fire) TryFireHeldWeapon();
    }
    public bool TryFireHeldWeapon()
    {
        if(ShopCheckoutView.IsAimingAtUI)return false;
        if(!CanUse() || reloading || Time.time<nextShot) return false;
        if(!HeldWeapon.Consume()){if(autoReload)BeginReload();return false;}
        GunDefinition gun=HeldWeapon;
        nextShot=Time.time+gun.ShotInterval;
        Vector3 origin=gun.Muzzle.position;
        Vector3 direction=gun.transform.TransformDirection(gun.BarrelAxis).normalized;
        // Bullets and lasers leave the visible barrel. The wrist solver aligns
        // that barrel with the camera aim; close scenery still blocks the shot.
        for(int i=0;i<gun.Pellets;i++)
        {
            Vector3 shot=Quaternion.AngleAxis(UnityEngine.Random.Range(-gun.Spread,gun.Spread),Vector3.up)*
                Quaternion.AngleAxis(UnityEngine.Random.Range(-gun.Spread,gun.Spread),Vector3.right)*direction;
            WeaponShot.Fire(gun,origin,shot,transform);
        }
        WeaponShot.Flash(origin,gun.Type==GunDefinition.FireType.Laser ? gun.LaserColor : new Color(4,2,.3f));
        if(view!=null) view.GetComponent<PlayerCamera>()?.AddRecoil(gun.Recoil,UnityEngine.Random.Range(-.25f,.25f));
        if(autoReload && gun.Rounds==0)BeginReload();
        return true;
    }
    private void UpdateReload()
    {
        if(!CanUse())return;
        if(reloading && Time.time>=reloadEnd){HeldWeapon.Reload();reloading=false;}
        if(autoReload && !reloading && HeldWeapon.Rounds==0 && HeldWeapon.CanReload)BeginReload();
    }
    private void CacheArms()
    {
        if(player==null) player=GetComponent<PlayerController>();
        if(player==null || player.Pelvis==null) return;
        rightArm=new ArmPoseDriver.Arm(player.RightUpperArm,player.RightForearm,player.RightHand,player.Pelvis);
        leftArm=new ArmPoseDriver.Arm(player.LeftUpperArm,player.LeftForearm,player.LeftHand,player.Pelvis);
    }
    private void LateUpdate()
    {
        RefreshVisibility();
        if(!CanUse()){poseReady=false;return;}
        if(rightArm==null) CacheArms();
        if(rightArm==null || !rightArm.Valid) return;
        if(view==null) view=Camera.main;
        Vector3 forward=player.FacingDirection.normalized;
        Vector3 right=Vector3.Cross(Vector3.up,forward).normalized;
        bool aiming=IsAiming;
        float blend=1f-Mathf.Exp(-aimSharpness*Time.deltaTime);
        aimBlend=FirstPerson ? 1f : Mathf.Lerp(aimBlend,aiming ? 1f : 0f,blend);
        Vector3 aim=view!=null ? view.transform.forward : forward;
        float yaw=Vector3.SignedAngle(forward,Vector3.ProjectOnPlane(aim,Vector3.up),Vector3.up);
        float pitch=Mathf.Asin(Mathf.Clamp(aim.y,-1f,1f))*Mathf.Rad2Deg;
        Vector3 safeFlat=Quaternion.AngleAxis(Mathf.Clamp(yaw,-55f,55f),Vector3.up)*forward;
        Vector3 safeAim=(safeFlat*Mathf.Cos(pitch*Mathf.Deg2Rad)+Vector3.up*Mathf.Sin(pitch*Mathf.Deg2Rad)).normalized;
        Vector3 fireDirection=Vector3.Slerp(forward,safeAim,aimBlend);
        if(FirstPerson) fireDirection=aim.normalized;
        // Constrain the barrel AND the top of the gun; aligning one axis leaves arbitrary wrist roll.
        Vector3 up=FirstPerson?view.transform.up:Vector3.up;
        Quaternion gunRotation=Quaternion.LookRotation(fireDirection,up)*
            Quaternion.Inverse(Quaternion.LookRotation(HeldWeapon.BarrelAxis,HeldWeapon.UprightAxis));
        Quaternion desired=gunRotation*Quaternion.Inverse(HeldWeapon.transform.localRotation);
        if(!poseReady || FirstPerson){smoothedHand=desired;poseReady=true;} else smoothedHand=Quaternion.Slerp(smoothedHand,desired,blend);
        Transform chest=player.Chest!=null ? player.Chest : player.Pelvis;
        Vector3 target=chest.position+right*handOffset.x+Vector3.up*handOffset.y+fireDirection*handOffset.z;
        if(FirstPerson)
            target=view.transform.position+view.transform.right*.18f-view.transform.up*.18f+fireDirection*.42f;
        ArmPoseDriver.Solve(rightArm,target,smoothedHand,right+Vector3.down*.35f);
        player.ArmsReserved=true;player.SupportHandReserved=false;
    }
    private void HideAll(){foreach(GunDefinition gun in guns) if(gun!=null) gun.gameObject.SetActive(false);}
    private void RefreshVisibility()
    {
        DiscoverGuns();
        bool show=enabled && CanUse();
        for(int i=0;i<guns.Length;i++) if(guns[i]!=null)
        {
            bool visible=show && i==selectedWeapon;
            if(guns[i].gameObject.activeSelf!=visible) guns[i].gameObject.SetActive(visible);
            if(visible) foreach(Renderer renderer in guns[i].GetComponentsInChildren<Renderer>(true))
            { renderer.enabled=true;renderer.forceRenderingOff=false; }
        }
        if(player!=null && !show && !player.IsVehicleSeated){player.ArmsReserved=false;player.SupportHandReserved=false;}
    }
    public void ApplySteeringWheelPose(Transform left,Transform right,Transform wheel,bool active)
    {
        if(player==null) player=GetComponent<PlayerController>();
        if(player==null) return;
        if(!active){player.ArmsReserved=false;player.SupportHandReserved=false;return;}
        if(rightArm==null) CacheArms();
        if(left==null || right==null) return;
        Vector3 side=Vector3.Cross(Vector3.up,player.FacingDirection).normalized;
        ArmPoseDriver.Solve(leftArm,left.position,left.rotation,-side+Vector3.down*.3f);
        ArmPoseDriver.Solve(rightArm,right.position,right.rotation,side+Vector3.down*.3f);
        player.ArmsReserved=player.SupportHandReserved=true;
    }
    private void OnDisable(){HideAll();reloading=false;ClearTouchInput();poseReady=false;}
}
