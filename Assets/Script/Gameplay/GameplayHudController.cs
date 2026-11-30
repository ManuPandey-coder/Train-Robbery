using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
public sealed class GameplayHudController : MonoBehaviour
{
    [Header("Touch controls")]
    [SerializeField, Range(.75f,1.15f)] private float controlScale=.9f;
    private Canvas canvas;
    private PlayerController player;
    private WeaponController weapons;
    private ObjectCarryController carry;
    private GameObject hudRoot;
    private Button[] slotButtons;
    private TMP_Text[] slotLabels;
    private Image[] slotImages;
    private Image[] slotPreviews;
    private TMP_Text[] slotBadges;
    private TMP_Text ammoLabel;
    private TMP_Text walletLabel;
    private Button shopButton;
    private PlayerWallet wallet;
    private Image aimDot;
    private float nextRefresh;
    private static Sprite joystickCircle;
    private static GameplayHudController visibleHud;
    public static bool IsTouchHudVisible => visibleHud != null && visibleHud.hudRoot != null &&
        visibleHud.hudRoot.activeInHierarchy;
    private VehicleInteraction vehicle;
    private ClimbController climb;
    private PlayerCamera view;
    private VehicleController drivenVehicle;
    private Vector2 stickInput;
    private bool running, jumpHeld, fireHeld, brakeHeld;
    private Button runButton, aimButton, reloadButton, jumpButton, fireButton, takeButton;
    private Button enterButton, doorButton, seatButton, fallButton;
    private Button menuButton, viewButton, moreButton;
    private Button dropButton, throwButton;
    private Button lootButton, sellButton;
    private TMP_Text lootNotice;
    private float lootNoticeUntil;
    private bool moreControls;
    private Rect lastSafeArea;
    private Vector2 lastScreenSize;

    private static readonly Color Panel = new Color(0.035f, 0.045f, 0.055f, 0.78f);
    private static readonly Color Slot = new Color(0.07f, 0.085f, 0.095f, 0.9f);
    private static readonly Color Accent = new Color(1f, 0.58f, 0.12f, 0.98f);
    private static readonly Color Text = new Color(0.96f, 0.96f, 0.92f, 1f);

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        weapons = player != null ? player.GetComponent<WeaponController>() : null;
        carry = player != null ? player.GetComponent<ObjectCarryController>() : null;
        wallet = player != null ? player.GetComponent<PlayerWallet>() : null;
        int count = weapons != null ? Mathf.Max(1,weapons.WeaponCount) : 7;
        slotButtons = new Button[count]; slotLabels = new TMP_Text[count]; slotImages = new Image[count];
        slotPreviews = new Image[count];slotBadges = new TMP_Text[count];
        BuildHud();
        BuildAdditionalControls();
        SetGameplayVisible(false);
    }

    private void Update()
    {
        if (hudRoot == null || !hudRoot.activeSelf || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.15f;
        ApplySafeArea();
        RefreshSlots();
        RefreshActions();
    }

    private void LateUpdate()
    {
        if (hudRoot == null || !hudRoot.activeInHierarchy || MenuManager.BlocksGameplay) return;
        if(aimDot!=null && Camera.main!=null)
        {
            var root=hudRoot.transform as RectTransform;
            Camera uiCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            if(RectTransformUtility.ScreenPointToWorldPointInRectangle(root,Camera.main.pixelRect.center,uiCamera,out Vector3 point))aimDot.transform.position=point;
            aimDot.color=ShopCheckoutView.HasAimedControl?new Color(.3f,1f,.55f):ShopGunPickup.AimedItem!=null || (carry!=null && carry.HasAimedItem)?new Color(1f,.72f,.15f):Text;
            aimDot.transform.SetAsLastSibling();
        }
        ResolveTargets();
        ApplyMovement();
        if (fireHeld && weapons != null && (vehicle == null || !vehicle.IsSeated)) weapons.QueueVirtualFire();
    }

    public void SetGameplayVisible(bool visible)
    {
        if (!visible) ResetTouchInput();
        if (hudRoot != null) hudRoot.SetActive(visible);
        if (visible) visibleHud = this;
        if (visible) ApplySafeArea();
        if (!visible)
        {
            if (player != null) player.SetVirtualMovement(Vector2.zero);
            if (weapons != null) weapons.SetVirtualAim(false);
        }
        RefreshSlots();
        RefreshActions();
    }

    public void OpenMenu()
    {
        MenuManager manager = GetComponent<MenuManager>();
        if (manager != null) manager.OpenMenuFromHud();
    }

    private void ApplySafeArea()
    {
        if (hudRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
        Rect area = Screen.safeArea;
        Vector2 size = new Vector2(Screen.width,Screen.height);
        if (area == lastSafeArea && size == lastScreenSize) return;
        lastSafeArea = area; lastScreenSize = size;
        RectTransform rect = hudRoot.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(area.xMin / size.x,area.yMin / size.y);
        rect.anchorMax = new Vector2(area.xMax / size.x,area.yMax / size.y);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        if(jumpButton!=null)ApplyCompactLayout();
    }

    private void BuildHud()
    {
        if (canvas == null) return;
        Transform existing = transform.Find("GameplayHUD");
        if (existing != null)
        {
            hudRoot = existing.gameObject;
            return;
        }

        hudRoot = new GameObject("GameplayHUD", typeof(RectTransform));
        hudRoot.transform.SetParent(transform, false);
        RectTransform root = hudRoot.GetComponent<RectTransform>();
        Stretch(root);

        // Left movement stick.
        Image stickBase = CreateImage("MovementJoystick", hudRoot.transform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(132f, 132f), new Vector2(28f, 24f), Panel);
        stickBase.sprite = GetJoystickCircle();
        stickBase.type = Image.Type.Simple;
        stickBase.raycastTarget = true;
        RectTransform knobRect = CreateRect("StickKnob", stickBase.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(54f, 54f), Vector2.zero);
        Image knobImage = knobRect.gameObject.AddComponent<Image>();
        knobImage.sprite = GetJoystickCircle();
        knobImage.color = new Color(1f, 0.68f, 0.25f, 0.88f);
        knobImage.raycastTarget = false;
        MobileJoystick joystick = stickBase.gameObject.AddComponent<MobileJoystick>();
        joystick.Initialize(knobRect, player);

        // All authored guns are switched by visibility; no pickup inventory.
        Image inventoryPanel = CreateImage("InventoryPanel", hudRoot.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(310f, 58f), new Vector2(0f, 16f), Panel);
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int slotIndex = i;
            float stride = Mathf.Min(60f,300f / slotButtons.Length);
            float x = (i - (slotButtons.Length-1)*.5f) * stride;
            Image slotImage = CreateImage("Slot" + (i + 1), inventoryPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(stride-5f, 46f), new Vector2(x, 0f), Slot);
            Button button = slotImage.gameObject.AddComponent<Button>();
            button.targetGraphic = slotImage;
            button.onClick.AddListener(() => SelectSlot(slotIndex));
            slotImages[i] = slotImage;
            slotButtons[i] = button;
            TMP_Text label = CreateText("SlotLabel", slotImage.transform,
                (i + 1) + "\nEMPTY", 10, Text, TextAlignmentOptions.Center);
            RectTransform labelRect = label.rectTransform;
            Stretch(labelRect);
            labelRect.offsetMin = new Vector2(3f, 3f);
            labelRect.offsetMax = new Vector2(-3f, -3f);
            slotLabels[i] = label;
        }

        // Three compact touch actions keep the right side clear.
        Button useButton = CreateHudButton("UseButton", "USE", new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 0f), new Vector2(58f, 58f), new Vector2(-42f, 48f),
            () => weapons?.UseFromHud(), 11);
        MakeCircular(useButton);
        Button jumpButton = CreateHudButton("JumpButton", "JUMP", new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 0f), new Vector2(58f, 58f), new Vector2(-112f, 48f),
            () => { if (player != null) player.QueueVirtualJump(); }, 11);
        MakeCircular(jumpButton);
        Button fireButton = CreateHudButton("FireButton", "FIRE", new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 0f), new Vector2(68f, 68f), new Vector2(-48f, 126f),
            () => { if (weapons != null) weapons.QueueVirtualFire(); }, 11);
        MakeCircular(fireButton);
        CreateHudButton("MenuButton", "MENU", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(88f, 40f), new Vector2(-22f, -18f), OpenMenu, 14);
    }

    private void ResolveTargets()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            if (weapons == null) weapons = player.GetComponent<WeaponController>();
            if (carry == null) carry = player.GetComponent<ObjectCarryController>();
            if (vehicle == null) vehicle = player.GetComponent<VehicleInteraction>();
            if (climb == null) climb = player.GetComponent<ClimbController>();
        }
        if (view == null && Camera.main != null) view = Camera.main.GetComponent<PlayerCamera>();
    }

    private void BuildAdditionalControls()
    {
        ResolveTargets();
        if (hudRoot == null) return;
        Transform look = hudRoot.transform.Find("CameraLookArea");
        if (look == null)
        {
            var image = CreateImage("CameraLookArea", hudRoot.transform, new Vector2(.48f,.15f),
                new Vector2(1f,1f), new Vector2(.5f,.5f), Vector2.zero, Vector2.zero, Color.clear);
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.raycastTarget = true;
            look = image.transform;
        }
        look.SetAsFirstSibling();
        var lookPad = look.GetComponent<MobileLookPad>();
        if (lookPad == null) lookPad = look.gameObject.AddComponent<MobileLookPad>();
        lookPad.Dragged = delta => { ResolveTargets(); if (view != null) view.AddTouchLook(delta); };

        var joystick = hudRoot.GetComponentInChildren<MobileJoystick>(true);
        if (joystick != null) joystick.MovementChanged = SetTouchMovement;
        // Reuse the existing inventory slots and actions if the HUD was saved
        // in the scene. Keep their references and layout intact.
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int index = i;
            Transform slot = hudRoot.transform.Find("InventoryPanel/Slot" + (i + 1));
            if (slot == null) continue;
            slotButtons[i] = slot.GetComponent<Button>();
            slotImages[i] = slot.GetComponent<Image>();
            slotLabels[i] = slot.GetComponentInChildren<TMP_Text>(true);
            slotButtons[i].onClick.RemoveAllListeners();
            slotButtons[i].onClick.AddListener(() => SelectSlot(index));
            Transform preview=slot.Find("ItemPreview");
            if(preview==null)slotPreviews[i]=CreateImage("ItemPreview",slot,new Vector2(.06f,.25f),new Vector2(.94f,.94f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,Color.white);
            else slotPreviews[i]=preview.GetComponent<Image>();
            slotPreviews[i].preserveAspect=true;slotPreviews[i].raycastTarget=false;
            var labelRect=slotLabels[i].rectTransform;labelRect.anchorMin=new Vector2(.04f,.015f);labelRect.anchorMax=new Vector2(.96f,.24f);labelRect.offsetMin=labelRect.offsetMax=Vector2.zero;
            slotBadges[i]=CreateText("LoanBadge",slot,"UNPAID",6,Accent,TextAlignmentOptions.TopRight);
            var badge=slotBadges[i].rectTransform;badge.anchorMin=new Vector2(.03f,.78f);badge.anchorMax=new Vector2(.97f,.99f);badge.offsetMin=badge.offsetMax=Vector2.zero;
            var outline=slot.GetComponent<UnityEngine.UI.Outline>();if(outline==null)outline=slot.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectDistance=new Vector2(1.2f,-1.2f);outline.enabled=false;
        }

        jumpButton = ActionButton("JumpButton", "JUMP", new Vector2(-24,24), () => {});
        Hold(jumpButton, held =>
        {
            jumpHeld = held;
            if (held && player != null && (climb == null || !climb.IsClimbing)) player.QueueVirtualJump();
            if (climb != null) climb.SetTouchClimbInput(stickInput.y, held);
        });
        fireButton = ActionButton("FireButton", "FIRE", new Vector2(-24,100), () => {});
        Hold(fireButton, held =>
        {
            if(held && carry!=null && carry.IsHolding){carry.ThrowFromHud();fireHeld=false;brakeHeld=false;return;}
            fireHeld = held; brakeHeld = held; ApplyMovement();
        });
        takeButton = ActionButton("UseButton", "HOLSTER", new Vector2(-96,24), () => weapons?.UseFromHud());
        aimButton = ActionButton("AimButton", "AIM", new Vector2(-96,100), () => {});
        Hold(aimButton, held => { if (weapons != null) weapons.SetVirtualAim(held); });
        reloadButton = ActionButton("ReloadButton", "RELOAD", new Vector2(-168,170), () =>
        {if(carry!=null && carry.IsHolding)carry.StoreFromHud();else weapons?.ReloadFromHud();});
        dropButton=ActionButton("DropButton","DROP",Vector2.zero,()=>carry?.DropFromHud());
        throwButton=ActionButton("ThrowButton","THROW",Vector2.zero,()=>carry?.ThrowFromHud());
        var letGo = ActionButton("LetGoButton", "LET GO", new Vector2(-168,24), () => climb?.ReleaseFromHud());
        letGo.gameObject.SetActive(false);
        ammoLabel = CreateText("WeaponAmmo",hudRoot.transform,"",16,Text,TextAlignmentOptions.Center);
        RectTransform ammoRect=ammoLabel.rectTransform;
        ammoRect.anchorMin=ammoRect.anchorMax=new Vector2(.5f,1f);
        ammoRect.pivot=new Vector2(.5f,1f); ammoRect.sizeDelta=new Vector2(260,44); ammoRect.anchoredPosition=new Vector2(0,-18);
        walletLabel=CreateText("WalletBalance",hudRoot.transform,"",16,Text,TextAlignmentOptions.Left);
        var walletRect=walletLabel.rectTransform;walletRect.anchorMin=walletRect.anchorMax=new Vector2(0,1);
        walletRect.pivot=new Vector2(0,1);walletRect.sizeDelta=new Vector2(150,32);walletRect.anchoredPosition=new Vector2(20,-18);
        shopButton=ActionButton("ShopButton","CHECKOUT",Vector2.zero,()=>
        {if(carry!=null && carry.IsHolding)carry.TryPlace();else ShopManager.Instance?.Interact();});
        lootButton=ActionButton("LootButton","LOOT",Vector2.zero,()=>
        {
            var target=TrainPassenger.LootTarget(weapons,Camera.main);
            if(target!=null && target.TryLoot(wallet,player.CameraAnchorPosition,out int amount))ShowCashNotice(amount,"LOOT");
            RefreshActions();
        });
        sellButton=ActionButton("SellCargoButton","SELL ALL",Vector2.zero,()=>
        {
            var sale=CargoSalePlatform.Instance;
            if(sale!=null && player!=null){int amount=sale.SellAll(wallet,player.CameraAnchorPosition);if(amount>0)ShowCashNotice(amount,"SOLD");}
            RefreshActions();
        });
        var notice=hudRoot.transform.Find("LootNotice");
        lootNotice=notice!=null?notice.GetComponent<TMP_Text>():CreateText("LootNotice",hudRoot.transform,"",12,Accent,TextAlignmentOptions.Center);
        lootNotice.rectTransform.anchorMin=lootNotice.rectTransform.anchorMax=new Vector2(.5f,1);
        lootNotice.rectTransform.pivot=new Vector2(.5f,1);lootNotice.rectTransform.sizeDelta=new Vector2(220,28);lootNotice.rectTransform.anchoredPosition=new Vector2(0,-43);
        Place(shopButton,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(100,42),new Vector2(0,138));
        aimDot=CreateImage("AimDot",hudRoot.transform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(3.5f,3.5f),Vector2.zero,Text);
        aimDot.sprite=GetJoystickCircle();aimDot.raycastTarget=false;
        var dotShadow=aimDot.gameObject.AddComponent<UnityEngine.UI.Shadow>();dotShadow.effectColor=new Color(0,0,0,.85f);dotShadow.effectDistance=new Vector2(.8f,-.8f);
        runButton = ActionButton("RunButton", "RUN", new Vector2(26,174), () => { running = !running; ApplyMovement(); RefreshActions(); });
        Place(runButton, new Vector2(0,0), new Vector2(0,0), new Vector2(68,42), new Vector2(26,174));
        fallButton = ActionButton("FallButton", "FALL", new Vector2(26,228), () =>
        { if (player == null) return; if (player.IsKnockedDown) player.RecoverFromRagdoll(); else player.TriggerRagdoll(); });
        Place(fallButton, Vector2.zero, Vector2.zero, new Vector2(68,42), new Vector2(26,228));
        viewButton = ActionButton("ViewButton", "VIEW", new Vector2(-24,-70), () => view?.ToggleViewFromHud());
        Place(viewButton, Vector2.one, Vector2.one, new Vector2(68,40), new Vector2(-24,-70));
        enterButton = ActionButton("VehicleButton", "GET IN", Vector2.zero, () => vehicle?.EnterOrExitFromHud());
        doorButton = ActionButton("DoorButton", "OPEN", Vector2.zero, () => vehicle?.DoorFromHud());
        seatButton = ActionButton("SeatButton", "SEAT", Vector2.zero, () => vehicle?.SwitchSeatFromHud());
        Place(enterButton, new Vector2(.5f,0), new Vector2(.5f,0), new Vector2(76,42), new Vector2(-85,88));
        Place(doorButton, new Vector2(.5f,0), new Vector2(.5f,0), new Vector2(76,42), new Vector2(0,88));
        Place(seatButton, new Vector2(.5f,0), new Vector2(.5f,0), new Vector2(76,42), new Vector2(85,88));
        menuButton=hudRoot.transform.Find("MenuButton")?.GetComponent<Button>();
        moreButton=ActionButton("MoreButton","...",Vector2.zero,()=>{moreControls=!moreControls;RefreshActions();});
        ApplyCompactLayout();
    }

    private void ApplyCompactLayout()
    {
        float scale=controlScale;
        void Put(Button button,Vector2 anchor,Vector2 pivot,Vector2 size,Vector2 position)
        {if(button!=null)Place(button,anchor,pivot,size*scale,position*scale);}
        Transform stick=hudRoot.transform.Find("MovementJoystick");
        if(stick!=null)
        {
            var rect=stick as RectTransform;rect.sizeDelta=new Vector2(100,100)*scale;rect.anchoredPosition=new Vector2(18,22)*scale;
            var knob=stick.Find("StickKnob") as RectTransform;if(knob!=null)knob.sizeDelta=new Vector2(40,40)*scale;
        }
        Put(runButton,Vector2.zero,Vector2.zero,new Vector2(56,30),new Vector2(39,132));
        Put(fireButton,Vector2.right,Vector2.right,new Vector2(60,60),new Vector2(-18,98));
        Put(throwButton,Vector2.right,Vector2.right,new Vector2(60,60),new Vector2(-18,98));
        Put(jumpButton,Vector2.right,Vector2.right,new Vector2(45,45),new Vector2(-24,32));
        Put(aimButton,Vector2.right,Vector2.right,new Vector2(42,42),new Vector2(-94,108));
        Put(dropButton,Vector2.right,Vector2.right,new Vector2(42,42),new Vector2(-94,108));
        Put(reloadButton,Vector2.right,Vector2.right,new Vector2(34,34),new Vector2(-98,53));
        Put(takeButton,Vector2.right,Vector2.right,new Vector2(58,38),new Vector2(-153,59));
        Put(lootButton,Vector2.right,Vector2.right,new Vector2(58,38),new Vector2(-153,59));
        Put(sellButton,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(120,32),new Vector2(0,86));
        var letGo=hudRoot.transform.Find("LetGoButton")?.GetComponent<Button>();
        Put(letGo,Vector2.right,Vector2.right,new Vector2(64,38),new Vector2(-153,59));
        Put(menuButton,Vector2.one,Vector2.one,new Vector2(54,27),new Vector2(-14,-12));
        Put(viewButton,Vector2.one,Vector2.one,new Vector2(43,27),new Vector2(-78,-12));
        Put(moreButton,Vector2.one,Vector2.one,new Vector2(28,27),new Vector2(-131,-12));
        Put(fallButton,new Vector2(0,1),new Vector2(0,1),new Vector2(65,28),new Vector2(14,-48));
        Put(shopButton,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(90,30),new Vector2(0,86));
        Put(enterButton,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(60,30),new Vector2(-69,86));
        Put(doorButton,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(60,30),new Vector2(0,86));
        Put(seatButton,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(60,30),new Vector2(69,86));
        if(ammoLabel!=null){ammoLabel.fontSize=12;ammoLabel.rectTransform.sizeDelta=new Vector2(230,32);ammoLabel.rectTransform.anchoredPosition=new Vector2(0,-12);}
        if(walletLabel!=null){walletLabel.fontSize=12;walletLabel.rectTransform.sizeDelta=new Vector2(140,25);walletLabel.rectTransform.anchoredPosition=new Vector2(14,-12);}
        foreach(var button in new[]{runButton,fireButton,throwButton,jumpButton,aimButton,dropButton,reloadButton,takeButton,lootButton,sellButton,menuButton,viewButton,moreButton,fallButton,shopButton,enterButton,doorButton,seatButton,letGo})
            if(button!=null && button.targetGraphic!=null)button.targetGraphic.color=Panel;
    }

    private Button ActionButton(string name, string label, Vector2 position, UnityEngine.Events.UnityAction clicked)
    {
        Transform existing = hudRoot.transform.Find(name);
        Button button = existing != null ? existing.GetComponent<Button>() : null;
        if (button == null) button = CreateHudButton(name, label, Vector2.right, Vector2.right,
            Vector2.right, new Vector2(58,58), position, clicked, 11);
        else { button.onClick.RemoveAllListeners(); button.onClick.AddListener(clicked); }
        Place(button, Vector2.right, Vector2.right, new Vector2(58,58), position);
        SetLabel(button, label);
        MakeCircular(button);
        return button;
    }

    private static void Place(Button button, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 position)
    {
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot; rect.sizeDelta = size; rect.anchoredPosition = position;
    }

    private static void Hold(Button button, System.Action<bool> pressed)
    {
        button.onClick.RemoveAllListeners();
        var hold = button.GetComponent<MobileHoldButton>();
        if (hold == null) hold = button.gameObject.AddComponent<MobileHoldButton>();
        hold.Pressed = pressed;
    }

    public void SetTouchMovement(Vector2 value) { stickInput = Vector2.ClampMagnitude(value,1f); ApplyMovement(); }

    private void ApplyMovement()
    {
        VehicleController nextVehicle = vehicle != null && vehicle.IsDriving ? vehicle.CurrentVehicle : null;
        if (drivenVehicle != null && drivenVehicle != nextVehicle) drivenVehicle.SetTouchDriveInput(Vector2.zero,false);
        drivenVehicle = nextVehicle;
        if (drivenVehicle != null) drivenVehicle.SetTouchDriveInput(stickInput,brakeHeld);
        if (player != null) player.SetVirtualMovement(vehicle != null && vehicle.IsSeated ? Vector2.zero : stickInput,running);
        if (climb != null) climb.SetTouchClimbInput(stickInput.y,jumpHeld);
    }

    private void ResetTouchInput()
    {
        stickInput = Vector2.zero;
        running = jumpHeld = fireHeld = brakeHeld = false;
        if (hudRoot != null)
        {
            foreach(var hold in hudRoot.GetComponentsInChildren<MobileHoldButton>(true)) hold.Release();
            hudRoot.GetComponentInChildren<MobileJoystick>(true)?.Release();
            hudRoot.GetComponentInChildren<MobileLookPad>(true)?.Release();
        }
        if (weapons != null) weapons.ClearTouchInput();
        if (drivenVehicle != null) drivenVehicle.SetTouchDriveInput(Vector2.zero,false);
        if (climb != null) climb.SetTouchClimbInput(0f,false);
        if (player != null) player.ClearTouchInput();
    }

    private void RefreshActions()
    {
        if (runButton == null) return;
        ResolveTargets();
        bool seated = vehicle != null && vehicle.IsSeated;
        if(viewButton!=null)viewButton.gameObject.SetActive(view!=null && view.CanSwitchView);
        bool climbing = climb != null && climb.IsClimbing;
        bool hasWeapon = weapons != null && weapons.HeldWeapon != null;
        bool carrying=carry!=null && carry.IsHolding;
        bool canCarry=carry!=null && carry.CanInteract;
        var shop=ShopManager.Instance;
        bool atCheckout=shop!=null && shop.NearCheckout;
        var sale=CargoSalePlatform.Instance;
        bool atSale=sale!=null && player!=null && sale.IsNear(player.CameraAnchorPosition);
        int saleTotal=atSale?sale.Total:0;
        var lootTarget=TrainPassenger.LootTarget(weapons,Camera.main);
        bool canLoot=!seated && !climbing && lootTarget!=null;
        if(lootButton!=null)lootButton.gameObject.SetActive(canLoot);
        if(sellButton!=null){sellButton.gameObject.SetActive(!seated && !climbing && atSale && saleTotal>0);SetLabel(sellButton,"SELL  $"+saleTotal);}
        if(lootNotice!=null && Time.unscaledTime>lootNoticeUntil)lootNotice.text="";
        if(walletLabel!=null)walletLabel.text=wallet!=null?"CASH  $"+wallet.Balance.ToString("N0"):"";
        if(shopButton!=null){shopButton.gameObject.SetActive((atCheckout && (shop.CarriedCount>0 || carrying)) ||
            (atSale && carrying && carry.HeldItem.GetComponent<TrainCargo>()!=null && saleTotal==0));SetLabel(shopButton,"PLACE ITEM");}
        ShopGunPickup shopGun = weapons != null ? weapons.NearbyShopGun : null;
        if(ammoLabel!=null) ammoLabel.text = !hasWeapon ? "" : weapons.HeldWeapon.DisplayName.ToUpperInvariant()+"  "+
            weapons.HeldWeapon.Rounds+" / "+weapons.HeldWeapon.Reserve+(weapons.IsReloading ? "   RELOADING" : "");
        if(ammoLabel!=null && hasWeapon && !weapons.IsOwned(weapons.SelectedWeapon))ammoLabel.text+="   UNPAID";
        if(ammoLabel!=null && !hasWeapon && shopGun!=null) ammoLabel.text=shopGun.DisplayName.ToUpperInvariant();
        if(ammoLabel!=null && ShopCheckoutView.IsAimingAtUI)ammoLabel.text="";
        if(ammoLabel!=null && carrying)ammoLabel.text=carry.HeldItem.ShopItem!=null?
            carry.HeldItem.ShopItem.DisplayName.ToUpperInvariant()+(carry.HeldItem.ShopItem.State==ShopGunPickup.ItemState.Purchased?"":"   UNPAID"):
            carry.HeldItem.name.ToUpperInvariant();
        bool canUseWeapon = player != null && !player.IsKnockedDown && !player.IsExternallyControlled;
        bool driving = vehicle != null && vehicle.IsDriving;
        takeButton.gameObject.SetActive(!canLoot && !seated && !climbing && (ShopCheckoutView.HasAimedControl || carrying || shopGun!=null || (carry!=null && carry.HasAimedItem) || (moreControls && weapons!=null && weapons.HasAvailableWeapons)));
        SetLabel(takeButton,ShopCheckoutView.HasAimedControl?"USE":carrying?carry.CanPlace?"PLACE":"DROP":shopGun!=null || (carry!=null && carry.HasAimedItem)?"PICK UP":"HOLSTER");
        takeButton.interactable = canUseWeapon;
        runButton.gameObject.SetActive(!seated && !climbing);
        runButton.GetComponent<Image>().color = running ? Accent : Panel;
        SetLabel(jumpButton,climbing ? "CLIMB" : "JUMP");
        jumpButton.gameObject.SetActive(!seated);
        SetLabel(fireButton,driving ? "BRAKE" : carrying ? "THROW" : "FIRE");
        fireButton.gameObject.SetActive(driving || (!seated && !climbing && !carrying && hasWeapon && !ShopCheckoutView.IsAimingAtUI));
        if(throwButton!=null){throwButton.gameObject.SetActive(!seated && !climbing && carrying);throwButton.interactable=canCarry;}
        fireButton.interactable = driving || (carrying && canCarry) || (hasWeapon && canUseWeapon && !ShopCheckoutView.IsAimingAtUI);
        aimButton.gameObject.SetActive(!seated && !climbing && !carrying && hasWeapon && !ShopCheckoutView.IsAimingAtUI);
        aimButton.interactable = hasWeapon && canUseWeapon;
        reloadButton.gameObject.SetActive(!seated && !climbing && ((carrying && carry.CanStore) || (!carrying && hasWeapon && !ShopCheckoutView.IsAimingAtUI)));
        SetLabel(reloadButton,carrying?"STORE":"RELOAD");
        reloadButton.interactable = carrying ? carry.CanStore && canCarry : hasWeapon && canUseWeapon;
        if(dropButton!=null)dropButton.gameObject.SetActive(!seated && !climbing && carrying && carry.CanPlace && !ShopCheckoutView.IsAimingAtUI);
        Transform letGo=hudRoot.transform.Find("LetGoButton");
        if(letGo!=null) letGo.gameObject.SetActive(climbing);
        enterButton.gameObject.SetActive(vehicle != null && (seated || vehicle.CanEnterFromHud));
        SetLabel(enterButton,seated ? "GET OUT" : "GET IN");
        doorButton.gameObject.SetActive(vehicle != null && vehicle.CanUseDoorFromHud);
        if (vehicle != null) SetLabel(doorButton,vehicle.DoorActionLabel);
        seatButton.gameObject.SetActive(seated);
        fallButton.gameObject.SetActive(!seated && !climbing && (moreControls || (player!=null && player.IsKnockedDown)));
        SetLabel(fallButton,player != null && player.IsKnockedDown ? "GET UP" : "FALL");
        if(moreButton!=null)moreButton.targetGraphic.color=moreControls?Accent:Panel;
        fireButton.targetGraphic.color=fireHeld?Accent:Panel;
    }

    private static void SetLabel(Button button,string value)
    {
        TMP_Text text = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        if (text != null) { text.text=value; text.enableAutoSizing=true; text.fontSizeMin=8; text.fontSizeMax=12; }
    }
    private void ShowCashNotice(int amount,string reason)
    {
        lootNoticeUntil=Time.unscaledTime+2.5f;
        if(lootNotice!=null)lootNotice.text=reason+"  +$"+amount;
    }

    private void OnApplicationFocus(bool focused) { if(!focused) ResetTouchInput(); }
    private void OnDisable() { ResetTouchInput(); if (visibleHud == this) visibleHud = null; }

    private void SelectSlot(int index)
    {
        if (weapons == null) return;
        weapons.SelectWeapon(index);
        RefreshSlots();
    }

    private static void MakeCircular(Button button)
    {
        Image image = button != null ? button.GetComponent<Image>() : null;
        if (image == null) return;
        image.sprite = GetJoystickCircle();
        image.type = Image.Type.Simple;
    }

    private void RefreshSlots()
    {
        if (weapons == null) return;
        int ownedCount=0;
        for(int i=0;i<slotLabels.Length;i++) if(weapons.IsAvailable(i)) ownedCount++;
        Transform panel=hudRoot!=null ? hudRoot.transform.Find("InventoryPanel") : null;
        bool inventoryVisible=ownedCount>0 && (vehicle==null || !vehicle.IsSeated) && (climb==null || !climb.IsClimbing);
        if(panel!=null)panel.gameObject.SetActive(inventoryVisible);
        float width=(hudRoot.transform as RectTransform).rect.width;
        float available=Mathf.Clamp(width-280f*controlScale,150f,340f);
        float stride=Mathf.Min(48f,available/Mathf.Max(1,ownedCount));
        float iconScale=Mathf.Clamp(width/600f,.75f,1f);
        if(panel!=null){var rect=panel as RectTransform;rect.sizeDelta=new Vector2(stride*ownedCount+10,58*iconScale);rect.anchoredPosition=new Vector2(0,10);}
        int visibleIndex=0;
        for (int i = 0; i < slotLabels.Length; i++)
        {
            if (slotLabels[i] == null) continue;
            slotButtons[i].gameObject.SetActive(weapons.IsAvailable(i));
            if(!weapons.IsAvailable(i)) continue;
            var slotRect=slotButtons[i].GetComponent<RectTransform>();
            slotRect.anchoredPosition=new Vector2((visibleIndex++-(ownedCount-1)*.5f)*stride,0f);
            slotRect.sizeDelta=new Vector2(stride-5f,50f*iconScale);
            string item = weapons.GetWeaponName(i);
            slotLabels[i].text = string.IsNullOrEmpty(item) ? "EMPTY" : item.ToUpperInvariant();
            if(slotPreviews[i]!=null){slotPreviews[i].sprite=weapons.GetInventoryIcon(i);slotPreviews[i].enabled=slotPreviews[i].sprite!=null;}
            if(slotBadges[i]!=null)slotBadges[i].gameObject.SetActive(!weapons.IsOwned(i));
            slotLabels[i].enableAutoSizing = true;
            slotLabels[i].fontSizeMin = 5f;
            slotLabels[i].fontSizeMax = 8f;
            slotLabels[i].textWrappingMode = TextWrappingModes.NoWrap;
            slotLabels[i].overflowMode = TextOverflowModes.Ellipsis;
            if (slotImages[i] != null)
                slotImages[i].color = i == weapons.SelectedWeapon && weapons.HeldWeapon!=null ? new Color(.24f,.17f,.08f,.94f) : Slot;
            var border=slotButtons[i].GetComponent<UnityEngine.UI.Outline>();
            if(border!=null){border.enabled=i==weapons.SelectedWeapon || !weapons.IsOwned(i);border.effectColor=Accent;}
        }
    }

    private Button CreateHudButton(string name, string label, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 size, Vector2 position, UnityEngine.Events.UnityAction onClick, int fontSize = 17)
    {
        Image image = CreateImage(name, hudRoot.transform, anchorMin, anchorMax, pivot, size, position, Accent);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);
        TMP_Text text = CreateText("Label", image.transform, label, fontSize, Text, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.raycastTarget = false;
        return button;
    }

    private static Image CreateImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 size, Vector2 position, Color color)
    {
        RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, size, position);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static TMP_Text CreateText(string name, Transform parent, string value, int size,
        Color color, TextAlignmentOptions alignment)
    {
        GameObject item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        TMP_Text text = item.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = FontStyles.Bold;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 position)
    {
        GameObject item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        RectTransform rect = item.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite GetJoystickCircle()
    {
        if (joystickCircle != null) return joystickCircle;
        const int size = 96;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "HUD Joystick Circle",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
            float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
            float edge = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * size * 0.5f);
            texture.SetPixel(x, y, new Color(1f, 1f, 1f, edge));
        }
        texture.Apply(false, true);
        joystickCircle = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return joystickCircle;
    }
}
