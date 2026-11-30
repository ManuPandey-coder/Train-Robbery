#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ItemIconSetup
{
    [MenuItem("Tools/Game Setup/Rebuild Inventory Pictures")]
    public static void Rebuild() => Build(UnityEngine.Object.FindFirstObjectByType<PlayerController>(),true);
    public static void Build(PlayerController player,bool force)
    {
        if(player==null)throw new InvalidOperationException("No scene player found.");
        if(!AssetDatabase.IsValidFolder("Assets/UI"))AssetDatabase.CreateFolder("Assets","UI");
        if(!AssetDatabase.IsValidFolder("Assets/UI/ItemIcons"))AssetDatabase.CreateFolder("Assets/UI","ItemIcons");
        foreach(var gun in player.GetComponentsInChildren<GunDefinition>(true))
        {
            string path="Assets/UI/ItemIcons/"+gun.name+".png";
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if(force || sprite==null)
            {
                var root=new GameObject("Inventory picture render"){hideFlags=HideFlags.HideAndDontSave};
                root.transform.position=new Vector3(0,-10000,0);
                var target=new RenderTexture(256,256,24,RenderTextureFormat.ARGB32);
                RenderTexture previous=RenderTexture.active;
                Texture2D texture=null;
                try
                {
                    var model=new GameObject("Item",typeof(MeshFilter),typeof(MeshRenderer));model.transform.SetParent(root.transform,false);model.layer=31;
                    model.GetComponent<MeshFilter>().sharedMesh=gun.GetComponent<MeshFilter>().sharedMesh;
                    model.GetComponent<MeshRenderer>().sharedMaterials=gun.GetComponent<Renderer>().sharedMaterials;
                    model.transform.localScale=gun.transform.lossyScale;
                    model.transform.localRotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
                    Bounds bounds=model.GetComponent<Renderer>().bounds;
                    var cameraNode=new GameObject("Picture Camera",typeof(Camera));cameraNode.transform.SetParent(root.transform,false);
                    var camera=cameraNode.GetComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<31;
                    camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.045f,.055f,0);
                    camera.orthographic=true;camera.orthographicSize=Mathf.Max(bounds.size.y,bounds.size.z)*.68f;
                    camera.nearClipPlane=.01f;camera.farClipPlane=10;camera.allowHDR=false;
                    camera.transform.position=bounds.center+new Vector3(1,.32f,-.5f).normalized*2f;
                    camera.transform.rotation=Quaternion.LookRotation(bounds.center-camera.transform.position);
                    for(int i=0;i<2;i++)
                    {
                        var lamp=new GameObject("Picture Light",typeof(Light));lamp.transform.SetParent(root.transform,false);
                        lamp.transform.rotation=Quaternion.Euler(i==0?30:320,i==0?-35:145,0);
                        var light=lamp.GetComponent<Light>();light.type=LightType.Directional;light.cullingMask=1<<31;light.intensity=i==0?2.4f:1.2f;
                    }
                    camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                    texture=new Texture2D(256,256,TextureFormat.RGBA32,false);texture.ReadPixels(new Rect(0,0,256,256),0,0);texture.Apply();
                    File.WriteAllBytes(Path.Combine(Application.dataPath,"UI/ItemIcons/"+gun.name+".png"),texture.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active=previous;target.Release();UnityEngine.Object.DestroyImmediate(target);
                    if(texture!=null)UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(root);
                }
                AssetDatabase.ImportAsset(path);
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.maxTextureSize=256;importer.SaveAndReimport();
                sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            var so=new SerializedObject(gun);so.FindProperty("inventoryIcon").objectReferenceValue=sprite;so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(player);
    }
}
#endif
