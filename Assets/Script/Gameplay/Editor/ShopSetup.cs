#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ShopSetup
{
    private static Transform Find(Transform root,string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
    public static string InspectBoards()
    {
        Transform shop=GameObject.Find("SHOP").transform;
        string report="";
        foreach(string name in new[]{"Shop_Sign_Boards","Stock_Shelf_Label_Plates"})
        {
            Transform node=Find(shop,name);if(node==null)continue;
            report+=name+"\n";
            foreach(Bounds b in Parts(node.GetComponent<MeshFilter>()).OrderByDescending(b=>b.size.x*b.size.y+b.size.z*b.size.y))
                report+="center="+b.center+" size="+b.size+"\n";
        }
        return report;
    }

    [MenuItem("Tools/Game Setup/Set Up Purchase Shop")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode first.");
        var shop=GameObject.Find("SHOP");
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if(shop==null||player==null)throw new InvalidOperationException("Scene shop or player missing.");
        Undo.RegisterFullObjectHierarchyUndo(shop,"Set up purchase shop");
        Undo.RegisterFullObjectHierarchyUndo(player.gameObject,"Add player wallet");
        var manager=shop.GetComponent<ShopManager>();if(manager==null)manager=Undo.AddComponent<ShopManager>(shop);
        var wallet=player.GetComponent<PlayerWallet>();if(wallet==null)wallet=Undo.AddComponent<PlayerWallet>(player.gameObject);
        if(player.GetComponent<ObjectCarryController>()==null)Undo.AddComponent<ObjectCarryController>(player.gameObject);
        var guns=player.GetComponentsInChildren<GunDefinition>(true).OrderBy(g=>g.name,StringComparer.Ordinal).ToArray();
        ItemIconSetup.Build(player,false);
        var house=Find(shop.transform,"GUN SHOP").GetComponent<Renderer>().bounds;
        foreach(string name in new[]{"GUN SHOP","Shop_Floor_and_Wall_Panels","Shop_Furniture_and_Fixtures","Shop_Stock_Crates_and_Accessories","TABLE.001","TABLE.002","Purchase_Platform","Roof_Interior_Ceiling","Entrance_Door_Hinged"})
        {
            var node=Find(shop.transform,name);if(node==null)continue;
            var mesh=node.GetComponent<MeshFilter>();if(mesh==null||mesh.sharedMesh==null)continue;
            var collider=node.GetComponent<MeshCollider>();if(collider==null)collider=Undo.AddComponent<MeshCollider>(node.gameObject);
            collider.sharedMesh=mesh.sharedMesh;collider.convex=false;
        }
        Transform systems=Find(shop.transform,"Shop Systems");if(systems==null){var go=new GameObject("Shop Systems");go.transform.SetParent(shop.transform,false);systems=go.transform;Undo.RegisterCreatedObjectUndo(go,"Add shop systems");}
        Transform boundary=WorldNode(systems,"Shop Boundary",house.center,Quaternion.identity);
        var region=boundary.GetComponent<BoxCollider>();if(region==null)region=boundary.gameObject.AddComponent<BoxCollider>();
        region.isTrigger=true;region.center=Vector3.zero;region.size=house.size+new Vector3(.4f,.5f,.4f);
        Bounds platform=Find(shop.transform,"Purchase_Platform").GetComponent<Renderer>().bounds;
        Transform platformAnchor=WorldNode(systems,"Platform Item Surface",new Vector3(platform.center.x,platform.max.y,platform.center.z),Quaternion.identity);
        Transform terminal=WorldNode(systems,"Checkout Terminal",new Vector3(platform.min.x+.1f,platform.max.y+1.45f,platform.center.z),Quaternion.LookRotation(Vector3.left,Vector3.up));
        Material dark=Material("Checkout Housing",new Color(.035f,.055f,.065f));
        Cube(systems,"Terminal Stand",new Vector3(platform.min.x+.04f,platform.max.y+.7f,platform.center.z),new Vector3(.1f,1.4f,.12f),dark);
        Cube(systems,"Terminal Frame",terminal.position+Vector3.left*.04f,new Vector3(.08f,1.37f,1.82f),dark);
        foreach(string tableName in new[]{"TABLE.001","TABLE.002"})
        {
            Bounds table=Find(shop.transform,tableName).GetComponent<Renderer>().bounds;
            var lightNode=WorldNode(systems,"Display Light "+tableName,new Vector3(table.center.x,2.55f,table.center.z),Quaternion.identity);
            var light=lightNode.GetComponent<Light>();if(light==null)light=lightNode.gameObject.AddComponent<Light>();
            light.type=LightType.Point;light.color=new Color(1f,.87f,.7f);light.intensity=1.7f;light.range=4f;light.shadows=LightShadows.None;
        }
        var view=systems.GetComponent<ShopCheckoutView>();if(view==null)view=systems.gameObject.AddComponent<ShopCheckoutView>();
        var canvas=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .First(c=>c.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="customize menu"));
        view.Build(manager,terminal,canvas);
        Transform displays=Find(shop.transform,"Shop Weapon Displays");if(displays==null){var go=new GameObject("Shop Weapon Displays");go.transform.SetParent(shop.transform,false);displays=go.transform;}
        var frames=Parts(Find(shop.transform,"Shop_Sign_Boards").GetComponent<MeshFilter>())
            .Where(b=>b.size.y>1f&&b.size.z>3f&&b.size.x<.5f).ToArray();
        var racks=new[]{frames.Where(b=>b.center.x<house.center.x).OrderBy(b=>b.size.sqrMagnitude).First(),
            frames.Where(b=>b.center.x>house.center.x).OrderBy(b=>b.size.sqrMagnitude).First()};
        int[] prices={150,200,350,600,300,750,900};
        const string frictionPath="Assets/Materials/Shop/Item Friction.physicMaterial";
        var friction=AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(frictionPath);
        if(friction==null)
        {
            friction=new PhysicsMaterial("Item Friction"){staticFriction=.8f,dynamicFriction=.65f,bounciness=0f,frictionCombine=PhysicsMaterialCombine.Maximum};
            AssetDatabase.CreateAsset(friction,frictionPath);
        }
        var products=new List<ShopGunPickup>();
        for(int i=0;i<guns.Length;i++)
        {
            var gun=guns[i];
            Transform node=displays.Find("Shop "+gun.DisplayName);bool created=node==null;
            if(node==null){var go=new GameObject("Shop "+gun.DisplayName,typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider),typeof(ShopGunPickup));node=go.transform;}
            node.SetParent(null,true);
            node.GetComponent<MeshFilter>().sharedMesh=gun.GetComponent<MeshFilter>().sharedMesh;
            node.GetComponent<MeshRenderer>().sharedMaterials=gun.GetComponent<Renderer>().sharedMaterials;
            int tableIndex=gun.Type==GunDefinition.FireType.Laser?1:0;
            node.localScale=gun.transform.lossyScale;node.rotation=Quaternion.LookRotation(Vector3.up,tableIndex==0?Vector3.forward:Vector3.back);
            int index=products.Count(p=>(p.Gun.Type==GunDefinition.FireType.Laser?1:0)==tableIndex);
            int count=guns.Count(g=>(g.Type==GunDefinition.FireType.Laser?1:0)==tableIndex);
            Bounds rack=racks[tableIndex];
            Vector3 normal=tableIndex==0?Vector3.right:Vector3.left;
            Vector3 point=new Vector3(tableIndex==0?rack.max.x:rack.min.x,rack.center.y+.18f,
                Mathf.Lerp(rack.min.z+.28f,rack.max.z-.28f,(index+.5f)/count));
            var item=node.GetComponent<ShopGunPickup>();item.Configure(i,gun.DisplayName);
            int cost=created?prices[Mathf.Min(i,prices.Length-1)]:item.Price;
            string description=string.IsNullOrEmpty(item.Description)?gun.Type==GunDefinition.FireType.Laser?"Future-ready energy weapon with a visible laser beam.":"Reliable conventional firearm with physical bullets and muzzle flash.":item.Description;
            item.ConfigureShop(manager,gun,cost,description);
            var renderer=node.GetComponent<Renderer>();
            node.position+=point-renderer.bounds.center+normal*(renderer.bounds.extents.x+.025f);
            node.SetParent(displays,true);
            var box=node.GetComponent<BoxCollider>();box.center=node.GetComponent<MeshFilter>().sharedMesh.bounds.center;box.size=node.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            var scale=node.lossyScale;var size=box.size;
            box.size=new Vector3(Mathf.Max(size.x,.025f/Mathf.Abs(scale.x)),Mathf.Max(size.y,.025f/Mathf.Abs(scale.y)),Mathf.Max(size.z,.025f/Mathf.Abs(scale.z)));
            box.sharedMaterial=friction;
            var body=node.GetComponent<Rigidbody>();if(body==null)body=node.gameObject.AddComponent<Rigidbody>();
            body.isKinematic=true;body.useGravity=true;body.mass=.8f;body.interpolation=RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            body.linearDamping=.1f;body.angularDamping=.8f;body.solverIterations=12;body.solverVelocityIterations=4;
            if(node.GetComponent<CarryableItem>()==null)node.gameObject.AddComponent<CarryableItem>();
            products.Add(item);gun.gameObject.SetActive(false);
            Vector3 labelPoint=point+normal*.015f-Vector3.up*.3f;
            Sign(systems,"Price "+gun.DisplayName,gun.DisplayName.ToUpperInvariant()+"\n$"+item.Price,labelPoint,normal,new Vector2(.48f,.19f));
            item.SetPriceLabel(systems.Find("Price "+gun.DisplayName).GetComponent<TMP_Text>());
        }
        var so=new SerializedObject(manager);
        so.FindProperty("shopBoundary").objectReferenceValue=region;
        so.FindProperty("purchasePlatform").objectReferenceValue=platformAnchor;
        so.FindProperty("platformSize").vector2Value=new Vector2(platform.size.x*.87f,platform.size.z*.87f);
        so.FindProperty("player").objectReferenceValue=player;so.FindProperty("screen").objectReferenceValue=view;
        so.FindProperty("entranceDoor").objectReferenceValue=Find(shop.transform,"Entrance_Door_Hinged");
        var array=so.FindProperty("products");array.arraySize=products.Count;for(int i=0;i<products.Count;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=products[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        var weaponSettings=new SerializedObject(player.GetComponent<WeaponController>());weaponSettings.FindProperty("startEquipped").boolValue=false;weaponSettings.ApplyModifiedPropertiesWithoutUndo();
        AddBoardSigns(shop.transform,systems,platform,house);
        PrefabUtility.SaveAsPrefabAsset(player.gameObject,"Assets/Prefabs/Player/WobblyPlayer.prefab");
        EditorUtility.SetDirty(manager);EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(shop.scene);EditorSceneManager.SaveScene(shop.scene);AssetDatabase.SaveAssets();
        Debug.Log("Purchase shop configured: "+products.Count+" priced products, checkout platform, wallet, and signs.");
    }

    private static void AddBoardSigns(Transform shop,Transform parent,Bounds platform,Bounds house)
    {
        foreach(var old in parent.Cast<Transform>().Where(t=>t.name.StartsWith("Board ")||t.name.StartsWith("Shelf label ")).ToArray())
            Undo.DestroyObjectImmediate(old.gameObject);
        var boards=Find(shop,"Shop_Sign_Boards");
        if(boards!=null)
        {
            var parts=new List<Bounds>();
            foreach(var candidate in Parts(boards.GetComponent<MeshFilter>()).Where(b=>b.size.y>.09f&&Mathf.Max(b.size.x,b.size.z)>.3f).OrderBy(b=>b.size.sqrMagnitude))
                if(!parts.Any(b=>Vector3.Distance(b.center,candidate.center)<.25f))parts.Add(candidate);
            for(int i=0;i<parts.Count;i++)
            {
                Bounds b=parts[i];bool thinX=b.size.x<b.size.z;Vector3 normal=thinX?Vector3.right:Vector3.forward;
                float width=thinX?b.size.z:b.size.x;float thickness=thinX?b.extents.x:b.extents.z;
                string title=b.center.y>2.8f?"FRONTIER SUPPLY\nGUNS / GEAR / AMMO":Vector3.Distance(b.center,platform.center)<2.5f?"PURCHASE PLATFORM\nPAY BEFORE YOU LEAVE":b.center.z<house.min.z+.6f?"HOW TO SHOP\n\nPICK YOUR ITEMS\nPLACE ON THE PLATFORM\nBUY ALL AT THE SCREEN\nTAKE PURCHASED ITEMS HOME":b.center.x<house.center.x?"CLASSIC FIREARMS\nBULLET WEAPONS":"ENERGY WEAPONS\nLASER / PLASMA / PULSE";
                int side=Vector3.Dot(normal,house.center-b.center)>=0?1:-1;
                if(b.center.y>2.8f)side=-side;
                Vector3 face=b.center+normal*(side*(thickness+.012f));
                if(thinX && width>3f && b.size.y>1f)
                    Sign(parent,"Board "+i,b.center.x<house.center.x?"CLASSIC FIREARMS":"ENERGY WEAPONS",
                        face+Vector3.up*(b.extents.y-.13f),normal*side,new Vector2(width*.9f,.17f));
                else if(b.center.z<house.min.z+.6f && b.center.y<2.8f)
                {
                    Sign(parent,"Board "+i+" title","HOW TO SHOP",face+Vector3.up*.67f,normal*side,new Vector2(width*.86f,.24f));
                    Sign(parent,"Board "+i+" center","PAY\nHERE",face,normal*side,new Vector2(width*.45f,.42f));
                    Sign(parent,"Board "+i+" footer","PICK / PLACE / PURCHASE\nPAY BEFORE EXIT",face-Vector3.up*.65f,normal*side,new Vector2(width*.86f,.32f));
                }
                else Sign(parent,"Board "+i,title,face,normal*side,new Vector2(width*.91f,b.size.y*.78f));
            }
        }
        var plates=Find(shop,"Stock_Shelf_Label_Plates");
        if(plates!=null)
        {
            int i=0;
            foreach(Bounds b in Parts(plates.GetComponent<MeshFilter>()).Where(b=>b.size.y>.03f&&Mathf.Max(b.size.x,b.size.z)>.15f))
            {
                bool thinX=b.size.x<b.size.z;Vector3 normal=thinX?Vector3.right:Vector3.forward;
                float width=thinX?b.size.z:b.size.x;float thickness=thinX?b.extents.x:b.extents.z;
                string title=i%2==0?"PICK / PLACE / PURCHASE":"PAY BEFORE EXIT";
                int side=Vector3.Dot(normal,house.center-b.center)>=0?1:-1;
                Sign(parent,"Shelf label "+i,title,b.center+normal*(side*(thickness+.009f)),normal*side,new Vector2(width*.9f,b.size.y*.8f));i++;
            }
        }
        Sign(parent,"Platform instructions","PURCHASE PLATFORM\nPLACE YOUR ITEMS HERE",platform.center+new Vector3(0,.065f,0),Vector3.up,new Vector2(platform.size.x*.8f,.38f));
    }
    private static Transform WorldNode(Transform parent,string name,Vector3 position,Quaternion rotation)
    {
        Transform node=parent.Find(name);if(node==null)node=new GameObject(name).transform;
        node.SetParent(null,true);node.SetPositionAndRotation(position,rotation);node.localScale=Vector3.one;node.SetParent(parent,true);return node;
    }
    private static void Cube(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
    {
        Transform node=parent.Find(name);if(node==null){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;node=go.transform;}
        node.SetParent(null,true);node.SetPositionAndRotation(position,Quaternion.identity);node.localScale=scale;node.SetParent(parent,true);node.GetComponent<Renderer>().sharedMaterial=material;
    }
    private static Material Material(string name,Color color)
    {
        if(!AssetDatabase.IsValidFolder("Assets/Materials/Shop"))AssetDatabase.CreateFolder("Assets/Materials","Shop");
        string path="Assets/Materials/Shop/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.15f);AssetDatabase.CreateAsset(m,path);}return m;
    }
    private static void Sign(Transform parent,string name,string value,Vector3 position,Vector3 normal,Vector2 size)
    {
        Transform node=parent.Find(name);if(node==null){var go=new GameObject(name,typeof(TextMeshPro));node=go.transform;}
        Vector3 up=Mathf.Abs(Vector3.Dot(normal,Vector3.up))>.9f?Vector3.forward:Vector3.up;
        node.SetParent(null,true);node.SetPositionAndRotation(position,Quaternion.LookRotation(-normal,up));node.localScale=Vector3.one;node.SetParent(parent,true);
        var text=node.GetComponent<TextMeshPro>();text.text=value;text.font=TMP_Settings.defaultFontAsset;text.color=new Color(.96f,.84f,.53f);
        text.rectTransform.sizeDelta=size;text.enableAutoSizing=true;text.fontSizeMin=.05f;text.fontSizeMax=size.y*10f;text.fontSize=size.y*8f;
        text.alignment=TextAlignmentOptions.Center;text.overflowMode=TextOverflowModes.Ellipsis;text.textWrappingMode=TextWrappingModes.Normal;
        text.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    private static List<Bounds> Parts(MeshFilter filter)
    {
        if(filter==null||filter.sharedMesh==null)return new List<Bounds>();
        Mesh mesh=filter.sharedMesh;Vector3[] vertices=mesh.vertices;int[] parents=new int[vertices.Length];
        var welded=new Dictionary<Vector3Int,int>();
        for(int i=0;i<vertices.Length;i++)
        {
            Vector3 p=filter.transform.TransformPoint(vertices[i]);vertices[i]=p;
            var key=new Vector3Int(Mathf.RoundToInt(p.x*10000),Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));
            if(welded.TryGetValue(key,out int other))parents[i]=other;else{parents[i]=i;welded[key]=i;}
        }
        int Root(int index){while(parents[index]!=index){parents[index]=parents[parents[index]];index=parents[index];}return index;}
        int[] triangles=mesh.triangles;
        for(int i=0;i<triangles.Length;i+=3){int root=Root(triangles[i]);parents[Root(triangles[i+1])]=root;parents[Root(triangles[i+2])]=root;}
        var bounds=new Dictionary<int,Bounds>();
        for(int i=0;i<vertices.Length;i++){int root=Root(i);if(bounds.TryGetValue(root,out Bounds b)){b.Encapsulate(vertices[i]);bounds[root]=b;}else bounds[root]=new Bounds(vertices[i],Vector3.zero);}
        return bounds.Values.Where(b=>b.size.sqrMagnitude>.0001f).ToList();
    }
}
#endif
