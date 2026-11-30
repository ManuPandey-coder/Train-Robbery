using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

[DefaultExecutionOrder(250)]
public sealed class ShopCheckoutView : MonoBehaviour
{
    [SerializeField] private ShopManager shop;
    [SerializeField] private Canvas terminalCanvas;
    private static ShopCheckoutView active;
    private UnityEngine.UI.Button aimedButton;
    private bool screenAimed;
    private bool pointerOnScreen;
    private int lastUseFrame=-1;
    public static bool IsAimingAtUI => active!=null && active.screenAimed;
    public static bool HasAimedControl => active!=null && active.aimedButton!=null && active.aimedButton.interactable;
    private readonly List<Transform> panels = new List<Transform>();
    private static readonly Color Ink = new Color(.94f,.95f,.9f);
    private static readonly Color Dark = new Color(.035f,.055f,.065f,.98f);
    private static readonly Color Accent = new Color(.96f,.57f,.19f);
    private float refreshAt;

    public void Build(ShopManager manager, Transform terminal, Canvas existingCanvas)
    {
        shop=manager;
        Transform world=terminal.Find("Checkout Screen");
        if(world==null)
        {
            var go=new GameObject("Checkout Screen",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.GraphicRaycaster));
            go.transform.SetParent(terminal,false);world=go.transform;
        }
        terminalCanvas=world.GetComponent<Canvas>();terminalCanvas.renderMode=RenderMode.WorldSpace;
        world.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled=false;
        var worldRect=(RectTransform)world;worldRect.sizeDelta=new Vector2(1024,768);world.localScale=Vector3.one*.0017f;
        world.localPosition=Vector3.back*.035f;world.localRotation=Quaternion.identity;
        BuildPanel(world);
        // Remove only the generated popup: checkout now lives on the physical terminal.
        Transform oldPopup=existingCanvas.transform.Find("ShopCheckoutPanel");
        if(oldPopup!=null)
        {
#if UNITY_EDITOR
            UnityEditor.Undo.DestroyObjectImmediate(oldPopup.gameObject);
#endif
        }
        foreach(string oldName in new[]{"Open","Close"})
        {
            Transform old=world.Find(oldName);
            if(old!=null)
            {
#if UNITY_EDITOR
                UnityEditor.Undo.DestroyObjectImmediate(old.gameObject);
#endif
            }
        }
        CachePanels();Refresh();
    }
    private void OnEnable()
    {
        active=this;
        if(terminalCanvas!=null)terminalCanvas.worldCamera=Camera.main;
        CachePanels();BindButtons();
        if(shop!=null){shop.Changed-=Refresh;shop.Changed+=Refresh;}
        Refresh();
    }
    private void CachePanels()
    {
        panels.Clear();
        if(terminalCanvas!=null)panels.Add(terminalCanvas.transform);
    }
    private void BindButtons()
    {
        foreach(var panel in panels)
        {
            foreach(var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                button.onClick.RemoveAllListeners();
                if(button.name=="BuyAll")button.onClick.AddListener(()=>{if(shop!=null)shop.BuyAll();});
                else if(button.name=="ReturnItem")button.onClick.AddListener(()=>shop?.ReturnSelected());
                else if(button.name=="PlaceItems")button.onClick.AddListener(()=>shop?.PlaceAllCarriedItems());
                else if(button.name.StartsWith("ItemRow"))
                {int index=int.Parse(button.name.Substring(7));button.onClick.AddListener(()=>shop?.SelectItem(index));}
            }
        }
    }
    private void Update()
    {
        UpdateAim();
        bool freePointer=!Application.isMobilePlatform && Cursor.lockState!=CursorLockMode.Locked;
        if(!Application.isMobilePlatform && Input.GetMouseButtonDown(0) && (freePointer?pointerOnScreen:screenAimed))TryUseAimedControl();
        if(Time.unscaledTime>=refreshAt){refreshAt=Time.unscaledTime+.15f;Refresh();}
    }
    private void LateUpdate() => UpdateAim();
    private void UpdateAim()
    {
        screenAimed=false;
        pointerOnScreen=false;
        UnityEngine.UI.Button next=null;
        Camera camera=Camera.main;
        if(shop!=null && !MenuManager.BlocksGameplay && camera!=null && terminalCanvas!=null)
        {
            next=FindControl(camera.ViewportPointToRay(new Vector3(.5f,.5f,0f)),out screenAimed);
            if(!Application.isMobilePlatform && Cursor.lockState!=CursorLockMode.Locked && !Input.GetMouseButton(1))
            {
                var hovered=FindControl(camera.ScreenPointToRay(Input.mousePosition),out pointerOnScreen);
                if(pointerOnScreen){next=hovered;screenAimed=true;}
            }
        }
        aimedButton=next;
        ApplyAimFeedback();
    }
    private UnityEngine.UI.Button FindControl(Ray ray,out bool onScreen)
    {
        onScreen=false;
        var rect=terminalCanvas.transform as RectTransform;
        var plane=new Plane(rect.forward,rect.position);
        if(Vector3.Dot(ray.direction,rect.forward)<=0f || !plane.Raycast(ray,out float distance) || distance>=5f)return null;
        Vector3 point=ray.GetPoint(distance);
        foreach(var hit in Physics.RaycastAll(ray,Mathf.Max(0f,distance-.02f),~0,QueryTriggerInteraction.Ignore))
        {
            var owner=hit.collider.GetComponentInParent<PlayerController>();
            var relay=hit.collider.GetComponentInParent<ImpactRelay>();
            var carried=hit.collider.GetComponentInParent<CarryableItem>();
            if(owner!=null || relay!=null || (carried!=null && carried.Holder!=null))continue;
            return null;
        }
        Vector3 local=rect.InverseTransformPoint(point);
        onScreen=rect.rect.Contains(new Vector2(local.x,local.y));
        if(onScreen)
            foreach(var button in rect.GetComponentsInChildren<UnityEngine.UI.Button>())
            {
                var buttonRect=button.transform as RectTransform;
                Vector3 p=buttonRect.InverseTransformPoint(point);
                if(buttonRect.rect.Contains(new Vector2(p.x,p.y)))return button;
            }
        return null;
    }
    public static bool TryUseAimedControl()
    {
        if(active==null)return false;
        active.UpdateAim();
        if(!HasAimedControl)return false;
        if(active.lastUseFrame==Time.frameCount)return true;
        active.lastUseFrame=Time.frameCount;
        active.aimedButton.onClick.Invoke();return true;
    }
    public void Refresh()
    {
        if(shop==null)return;
        foreach(var panel in panels)
        {
            SetText(panel,"Balance","WALLET  $"+shop.Balance.ToString("N0"));
            SetText(panel,"Count",shop.Basket.Count+" ITEM"+(shop.Basket.Count==1?"":"S")+" ON PLATFORM");
            SetText(panel,"Total","TOTAL  $"+shop.Total.ToString("N0"));
            SetText(panel,"Message",shop.Message);
            if(shop.Total>shop.Balance)SetText(panel,"Message","You need $"+(shop.Total-shop.Balance)+" more. Return an item to reduce the total.");
            SetText(panel,"Empty",shop.Basket.Count==0?"Your platform is empty.\nPick up stock and place it here.":"");
            for(int i=0;i<7;i++)
            {
                var row=panel.Find("ItemRow"+i);
                if(row==null)continue;
                bool exists=i<shop.Basket.Count;row.gameObject.SetActive(exists);
                if(!exists)continue;
                var item=shop.Basket[i];
                row.GetComponentInChildren<TMP_Text>(true).text=item.DisplayName+"     $"+item.Price;
                row.GetComponent<UnityEngine.UI.Image>().color=item==shop.SelectedItem?new Color(.36f,.23f,.1f):new Color(.08f,.12f,.14f);
            }
            var selected=shop.SelectedItem;
            SetText(panel,"ItemName",selected!=null?selected.DisplayName.ToUpperInvariant():"ITEM DETAILS");
            string details=selected!=null?selected.Description:"Select a row to inspect its price and specifications.";
            string specifications="";
            if(selected!=null && selected.Gun!=null)
            {
                var gun=selected.Gun;
                specifications=(gun.Type==GunDefinition.FireType.Laser?"ENERGY / LASER":"CONVENTIONAL / BULLETS")+
                    "\nCapacity  "+gun.MagazineSize+" rounds\nRange  "+gun.Range.ToString("0")+" m\nReload  "+gun.ReloadSeconds.ToString("0.0")+" s";
            }
            SetText(panel,"Details",details);
            SetText(panel,"Specifications",specifications);
            SetText(panel,"ItemPrice",selected!=null?"UNIT PRICE  $"+selected.Price:"");
            var buy=panel.Find("BuyAll")?.GetComponent<UnityEngine.UI.Button>();if(buy!=null)buy.interactable=shop.CanBuy;
            var remove=panel.Find("ReturnItem")?.GetComponent<UnityEngine.UI.Button>();if(remove!=null)remove.interactable=selected!=null;
            var place=panel.Find("PlaceItems")?.GetComponent<UnityEngine.UI.Button>();if(place!=null)place.interactable=shop.NearCheckout&&shop.CarriedCount>0;
        }
        ApplyAimFeedback();
    }
    private void ApplyAimFeedback()
    {
        foreach(var panel in panels)
            foreach(var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                bool hover=button==aimedButton && button.gameObject.activeInHierarchy;
                bool selected=false;
                if(button.name.StartsWith("ItemRow") && int.TryParse(button.name.Substring(7),out int index))
                    selected=shop!=null && index<shop.Basket.Count && shop.Basket[index]==shop.SelectedItem;
                Color normal=button.name.StartsWith("ItemRow")?selected?new Color(.36f,.23f,.1f):new Color(.08f,.12f,.14f):new Color(.3f,.2f,.1f);
                button.transition=UnityEngine.UI.Selectable.Transition.None;
                Color highlight=button.interactable?new Color(.15f,.95f,.65f):new Color(1f,.68f,.12f);
                button.targetGraphic.color=hover?highlight:normal;
                var border=button.GetComponent<UnityEngine.UI.Outline>();if(border!=null){border.enabled=hover;border.effectColor=highlight;}
                var label=button.GetComponentInChildren<TMP_Text>(true);
                if(label!=null){label.color=hover?new Color(.015f,.08f,.055f):Ink;label.fontStyle=hover?FontStyles.Bold:FontStyles.Normal;}
            }
    }
    private static void SetText(Transform panel,string name,string value)
    {var text=panel.Find(name)?.GetComponent<TMP_Text>();if(text!=null)text.text=value;}
    private void OnDisable(){if(shop!=null)shop.Changed-=Refresh;if(active==this)active=null;}

    private static void BuildPanel(Transform panel)
    {
        Image(panel,"Background",Vector2.zero,Vector2.one,Dark,false);
        Label(panel,"Eyebrow","FRONTIER SUPPLY / SELF CHECKOUT",new Vector2(.05f,.91f),new Vector2(.8f,.96f),22,Accent);
        Label(panel,"Title","PURCHASE PLATFORM",new Vector2(.05f,.81f),new Vector2(.78f,.9f),42,Ink);
        Label(panel,"Balance","WALLET",new Vector2(.7f,.87f),new Vector2(.95f,.94f),26,Ink);
        Label(panel,"Count","",new Vector2(.05f,.73f),new Vector2(.52f,.79f),24,Accent);
        Label(panel,"Empty","",new Vector2(.07f,.37f),new Vector2(.49f,.66f),23,Ink);
        for(int i=0;i<7;i++)
        {
            float top=.715f-i*.061f;
            Button(panel,"ItemRow"+i,"",new Vector2(.05f,top-.052f),new Vector2(.53f,top),26);
        }
        Label(panel,"ItemName","",new Vector2(.58f,.65f),new Vector2(.95f,.75f),34,Ink);
        Label(panel,"Details","",new Vector2(.58f,.5f),new Vector2(.95f,.65f),28,Ink);
        Label(panel,"Specifications","",new Vector2(.58f,.34f),new Vector2(.95f,.49f),26,Ink);
        Label(panel,"ItemPrice","",new Vector2(.58f,.27f),new Vector2(.95f,.33f),26,Accent);
        Label(panel,"Total","",new Vector2(.05f,.19f),new Vector2(.52f,.27f),34,Ink);
        Label(panel,"Message","",new Vector2(.05f,.115f),new Vector2(.95f,.18f),18,Ink);
        Button(panel,"PlaceItems","PLACE CARRIED ITEMS",new Vector2(.05f,.025f),new Vector2(.35f,.095f),18);
        Button(panel,"ReturnItem","RETURN ITEM",new Vector2(.38f,.025f),new Vector2(.65f,.095f),18);
        Button(panel,"BuyAll","BUY ALL",new Vector2(.68f,.025f),new Vector2(.95f,.095f),24);
        Label(panel,"LiveStatus","LIVE CHECKOUT",new Vector2(.73f,.79f),new Vector2(.95f,.85f),16,Accent);
    }
    private static UnityEngine.UI.Image Image(Transform parent,string name,Vector2 min,Vector2 max,Color color,bool raycast)
    {
        Transform node=parent.Find(name);
        if(node==null){var go=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Image));go.transform.SetParent(parent,false);node=go.transform;}
        Rect(node,min,max);var image=node.GetComponent<UnityEngine.UI.Image>();image.color=color;image.raycastTarget=raycast;return image;
    }
    private static TMP_Text Label(Transform parent,string name,string value,Vector2 min,Vector2 max,int size,Color color)
    {
        Transform node=parent.Find(name);
        if(node==null){var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);node=go.transform;}
        Rect(node,min,max);var text=node.GetComponent<TMP_Text>();text.text=value;text.fontSize=size;text.color=color;
        text.font=TMP_Settings.defaultFontAsset;text.enableAutoSizing=true;text.fontSizeMin=size*.65f;text.fontSizeMax=size;
        text.overflowMode=TextOverflowModes.Ellipsis;
        text.raycastTarget=false;text.alignment=TextAlignmentOptions.MidlineLeft;return text;
    }
    private static void Button(Transform parent,string name,string value,Vector2 min,Vector2 max,int size)
    {
        var image=Image(parent,name,min,max,new Color(.3f,.2f,.1f),true);
        var button=image.GetComponent<UnityEngine.UI.Button>();if(button==null)button=image.gameObject.AddComponent<UnityEngine.UI.Button>();button.targetGraphic=image;
        var outline=image.GetComponent<UnityEngine.UI.Outline>();if(outline==null)outline=image.gameObject.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor=new Color(.15f,1f,.65f,.95f);outline.effectDistance=new Vector2(3f,-3f);outline.enabled=false;
        var label=Label(image.transform,"Label",value,new Vector2(.06f,.06f),new Vector2(.94f,.94f),size,Ink);
        label.alignment=TextAlignmentOptions.Center;
    }
    private static void Rect(Transform node,Vector2 min,Vector2 max)
    {var rect=node as RectTransform;rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;}
}
