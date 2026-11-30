#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TrainLootSetup
{
    private const string CargoPath="Assets/Prefabs/Train/Loot Crate.prefab";
    [MenuItem("Tools/Game Setup/Set Up Train Loot And Cargo Buyer")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode first.");
        TrainPassengerSetup.Apply();
        var wood=Material("Cargo Wood",new Color(.37f,.20f,.085f));
        var band=Material("Cargo Bands",new Color(.095f,.105f,.11f));
        var crate=AssetDatabase.LoadAssetAtPath<GameObject>(CargoPath);
        if(crate==null)
        {
            crate=new GameObject("Loot Crate");
            try
            {
                Cube(crate.transform,"Wooden box",Vector3.zero,new Vector3(.56f,.56f,.56f),wood);
                for(int i=0;i<2;i++)
                {
                    float side=i==0?-.18f:.18f;
                    Cube(crate.transform,"Top strap "+i,new Vector3(side,.286f,0),new Vector3(.055f,.018f,.58f),band);
                    Cube(crate.transform,"Front strap "+i,new Vector3(side,0,.286f),new Vector3(.055f,.56f,.018f),band);
                    Cube(crate.transform,"Back strap "+i,new Vector3(side,0,-.286f),new Vector3(.055f,.56f,.018f),band);
                }
                var shape=crate.AddComponent<BoxCollider>();shape.size=Vector3.one*.58f;
                var body=crate.AddComponent<Rigidbody>();body.mass=4f;body.useGravity=true;body.isKinematic=true;
                body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                body.linearDamping=.15f;body.angularDamping=.8f;
                crate.AddComponent<CarryableItem>();crate.AddComponent<TrainCargo>();
                var friction=AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Materials/Shop/Item Friction.physicMaterial");if(friction!=null)shape.sharedMaterial=friction;
                PrefabUtility.SaveAsPrefabAsset(crate,CargoPath);
            }
            finally{UnityEngine.Object.DestroyImmediate(crate);}
            crate=AssetDatabase.LoadAssetAtPath<GameObject>(CargoPath);
        }
        var manager=UnityEngine.Object.FindFirstObjectByType<TrainManager>();
        var settings=new SerializedObject(manager);settings.FindProperty("cargoPrefab").objectReferenceValue=crate.GetComponent<TrainCargo>();
        settings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(manager);
        var shop=UnityEngine.Object.FindFirstObjectByType<ShopManager>();
        if(shop==null)throw new InvalidOperationException("The shop is missing.");
        var shopSettings=new SerializedObject(shop);
        var boundary=(BoxCollider)shopSettings.FindProperty("shopBoundary").objectReferenceValue;
        var door=(Transform)shopSettings.FindProperty("entranceDoor").objectReferenceValue;
        Vector3 outward=Vector3.ProjectOnPlane(door.position-boundary.bounds.center,Vector3.up).normalized;
        Vector3 position=door.position+outward*4f+Vector3.Cross(Vector3.up,outward)*3.5f;
        if(Physics.Raycast(position+Vector3.up*30,Vector3.down,out var hit,100,~0,QueryTriggerInteraction.Ignore))position.y=hit.point.y+.1f;
        var root=GameObject.Find("Cargo Sale Platform");
        if(root==null){root=new GameObject("Cargo Sale Platform");Undo.RegisterCreatedObjectUndo(root,"Add cargo sale platform");}
        root.transform.position=position;root.transform.rotation=Quaternion.identity;
        var baseNode=root.transform.Find("Platform");
        if(baseNode==null)
        {
            var physical=GameObject.CreatePrimitive(PrimitiveType.Cube);physical.name="Platform";physical.transform.SetParent(root.transform,false);
            physical.transform.localScale=new Vector3(3f,.2f,2.5f);physical.GetComponent<Renderer>().sharedMaterial=wood;
        }
        var surface=root.transform.Find("Item Surface");if(surface==null){surface=new GameObject("Item Surface").transform;surface.SetParent(root.transform,false);}
        surface.localPosition=Vector3.up*.1f;
        var board=root.transform.Find("Cargo Buyer Sign");
        if(board==null){board=new GameObject("Cargo Buyer Sign",typeof(TextMeshPro)).transform;board.SetParent(root.transform,false);}
        Vector3 signPosition=new Vector3(0,1.45f,-1.1f);
        board.localPosition=signPosition+outward*.05f;board.rotation=Quaternion.LookRotation(-outward,Vector3.up);
        if(root.transform.Find("Buyer sign backing")==null)
        {
            Cube(root.transform,"Buyer sign backing",signPosition,new Vector3(2.4f,.8f,.06f),band);
            root.transform.Find("Buyer sign backing").rotation=Quaternion.LookRotation(outward,Vector3.up);
            Cube(root.transform,"Buyer sign post",new Vector3(0,.7f,-1.1f),new Vector3(.1f,1.4f,.1f),wood);
        }
        var text=board.GetComponent<TextMeshPro>();text.font=TMP_Settings.defaultFontAsset;text.fontSize=1.3f;text.enableAutoSizing=true;text.fontSizeMin=.6f;text.fontSizeMax=1.3f;
        text.color=new Color(1f,.84f,.46f);text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=new Vector2(2.2f,.7f);
        text.text="CARGO BUYER\nPLACE BOXES HERE TO SELL";
        var sale=root.GetComponent<CargoSalePlatform>();if(sale==null)sale=root.AddComponent<CargoSalePlatform>();
        var saleSettings=new SerializedObject(sale);saleSettings.FindProperty("surface").objectReferenceValue=surface;saleSettings.FindProperty("readout").objectReferenceValue=text;
        saleSettings.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(root.scene);EditorSceneManager.SaveScene(root.scene);AssetDatabase.SaveAssets();
        Debug.Log("Train cargo and the outside cargo buyer are configured.");
    }
    private static void Cube(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
    {
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.name=name;cube.transform.SetParent(parent,false);
        cube.transform.localPosition=position;cube.transform.localScale=scale;cube.GetComponent<Renderer>().sharedMaterial=material;
        UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
    }
    private static Material Material(string name,Color color)
    {
        string folder="Assets/Materials/Shop";string path=folder+"/"+name+".mat";
        var result=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(result==null){result=new Material(Shader.Find("Universal Render Pipeline/Lit"));result.SetColor("_BaseColor",color);result.SetFloat("_Smoothness",0f);AssetDatabase.CreateAsset(result,path);}
        return result;
    }
}
#endif
