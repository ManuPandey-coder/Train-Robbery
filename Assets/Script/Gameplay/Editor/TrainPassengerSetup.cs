#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TrainPassengerSetup
{
    private const string Folder="Assets/Prefabs/Train";
    private const string AnimFolder="Assets/player animation/Passengers";
    private const string PhysicsFolder="Assets/Physics/Train";
    [MenuItem("Tools/Game Setup/Set Up Train Passengers")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode first.");
        EnsureFolder(AnimFolder);EnsureFolder(PhysicsFolder);
        var prefab=BuildPassenger();
        foreach(string path in AssetDatabase.FindAssets("t:Prefab",new[]{Folder}).Select(AssetDatabase.GUIDToAssetPath))
        {
            if(path.EndsWith("Train Passenger.prefab",StringComparison.Ordinal) || path.EndsWith("Loot Crate.prefab",StringComparison.Ordinal))continue;
            GameObject root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var filters=root.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh!=null).ToArray();
                if(filters.Length==0)continue;
                var layout=root.GetComponent<TrainCarInterior>();if(layout==null)layout=root.AddComponent<TrainCarInterior>();
                var pieces=filters.SelectMany(f=>Parts(f,root.transform)).ToList();
                var overall=pieces[0].bounds;foreach(var piece in pieces)overall.Encapsulate(piece.bounds);
                var wheels=pieces.Where(p=>p.bounds.max.y<overall.min.y+overall.size.y*.2f &&
                    p.bounds.size.y<overall.size.y*.25f && p.bounds.size.x>overall.size.x*.3f).Select(p=>p.bounds).ToArray();
                var so=new SerializedObject(layout);
                so.FindProperty("cargoFloor").boundsValue=pieces.OrderByDescending(p=>p.bounds.size.sqrMagnitude).First().bounds;
                var wheelArray=so.FindProperty("wheelZones");wheelArray.arraySize=wheels.Length;
                for(int i=0;i<wheels.Length;i++)wheelArray.GetArrayElementAtIndex(i).boundsValue=wheels[i];
                var meshes=so.FindProperty("collisionSurfaces");meshes.arraySize=filters.Length;
                for(int i=0;i<filters.Length;i++)
                {
                    var entry=meshes.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("source").objectReferenceValue=filters[i].sharedMesh;
                    entry.FindPropertyRelative("twoSided").objectReferenceValue=CollisionMesh(filters[i].sharedMesh,root.name+" "+i);
                }
                var seats=so.FindProperty("seats");seats.arraySize=0;
                if(path.IndexOf("Passenger Car",StringComparison.OrdinalIgnoreCase)>=0)
                {
                    var benches=pieces.Where(p=>p.bounds.size.x>overall.size.x*.25f && p.bounds.size.x<overall.size.x*.5f &&
                        p.bounds.size.y>.3f && p.bounds.size.y<overall.size.y*.5f && p.bounds.size.z<overall.size.z*.1f &&
                        p.bounds.min.y>overall.min.y+.05f).OrderBy(p=>p.bounds.center.z).ThenBy(p=>p.bounds.center.x).ToArray();
                    seats.arraySize=benches.Length;
                    var hull=pieces.OrderByDescending(p=>p.bounds.size.sqrMagnitude).First().bounds;
                    for(int i=0;i<benches.Length;i++)
                    {
                        var bench=benches[i];var bounds=bench.bounds;
                        var levels=bench.points.Select(v=>Mathf.Round(v.y*1000)/1000).Distinct().OrderBy(y=>y).ToArray();
                        float cushion=levels.First(y=>y>bounds.min.y+.05f && y<bounds.max.y-.05f);
                        float backZ=bench.points.Where(v=>v.y>cushion+.05f).Average(v=>v.z);
                        Vector3 facing=backZ<bounds.center.z?Vector3.forward:Vector3.back;
                        float side=Mathf.Sign(bounds.center.x);
                        Vector3 seat=new Vector3(side*(Mathf.Abs(bounds.center.x)-bounds.extents.x+.24f),cushion+.02f,bounds.center.z+facing.z*.03f);
                        var entry=seats.GetArrayElementAtIndex(i);
                        entry.FindPropertyRelative("cushion").vector3Value=seat;
                        entry.FindPropertyRelative("standingPoint").vector3Value=new Vector3(side*.23f,hull.min.y+.02f,seat.z);
                        entry.FindPropertyRelative("facing").vector3Value=facing;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        var manager=UnityEngine.Object.FindFirstObjectByType<TrainManager>();
        if(manager==null)throw new InvalidOperationException("Train Manager missing from the scene.");
        var settings=new SerializedObject(manager);settings.FindProperty("passengerPrefab").objectReferenceValue=prefab;
        settings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);EditorSceneManager.SaveScene(manager.gameObject.scene);AssetDatabase.SaveAssets();
        Debug.Log("Train interiors configured: authored sitting/panic animations, randomized passengers, two-sided collision meshes and precise wheel zones.");
    }
    private static TrainPassenger BuildPassenger()
    {
        var clips=AssetDatabase.LoadAllAssetsAtPath("Assets/meshes/robber mangl.fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
        var sit=LoopClip(clips.First(c=>c.name.EndsWith("|sit")),"Passenger Sitting");
        var panic=LoopClip(clips.First(c=>c.name.EndsWith("|panic")),"Passenger Surrender");
        string controllerPath=AnimFolder+"/Passenger.controller";
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        if(!controller.parameters.Any(p=>p.name=="Threatened"))controller.AddParameter("Threatened",AnimatorControllerParameterType.Bool);
        var sm=controller.layers[0].stateMachine;
        var sitting=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name=="Sitting")??sm.AddState("Sitting");
        var surrender=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name=="Surrender")??sm.AddState("Surrender");
        sitting.motion=sit;surrender.motion=panic;sm.defaultState=sitting;
        foreach(var t in sitting.transitions)sitting.RemoveTransition(t);
        foreach(var t in surrender.transitions)surrender.RemoveTransition(t);
        var up=sitting.AddTransition(surrender);up.hasExitTime=false;up.hasFixedDuration=true;up.duration=.45f;
        up.AddCondition(AnimatorConditionMode.If,0,"Threatened");
        var down=surrender.AddTransition(sitting);down.hasExitTime=false;down.hasFixedDuration=true;down.duration=.45f;
        down.AddCondition(AnimatorConditionMode.IfNot,0,"Threatened");EditorUtility.SetDirty(controller);
        var root=new GameObject("Train Passenger");
        try
        {
            var visual=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/meshes/robber mangl.fbx"),root.transform,false);
            visual.name="Character";visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.Euler(0,180,0);
            visual.transform.localScale=Vector3.one*.75f;
            foreach(var t in visual.GetComponentsInChildren<Transform>(true))
                if(t.name.StartsWith("Gun_")||t.name=="eyes"||t.name=="HAT.001")t.gameObject.SetActive(false);
            visual.AddComponent<CharacterAppearance>();
            var animator=visual.GetComponent<Animator>();if(animator==null)animator=visual.AddComponent<Animator>();
            animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
            sit.SampleAnimation(visual,0f);
            var hip=visual.GetComponentsInChildren<Transform>(true).First(t=>t.name=="hip");
            var npc=root.AddComponent<TrainPassenger>();
            var shape=root.AddComponent<CapsuleCollider>();shape.radius=.22f;shape.height=1.8f;shape.center=Vector3.up*.9f;
            var so=new SerializedObject(npc);so.FindProperty("animator").objectReferenceValue=animator;
            so.FindProperty("visual").objectReferenceValue=visual.transform;so.FindProperty("seatedHip").vector3Value=root.transform.InverseTransformPoint(hip.position);
            so.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Train Passenger.prefab").GetComponent<TrainPassenger>();
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    private static AnimationClip LoopClip(AnimationClip source,string name)
    {
        string path=AnimFolder+"/"+name+".anim";var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if(clip==null){clip=UnityEngine.Object.Instantiate(source);clip.name=name;AssetDatabase.CreateAsset(clip,path);}
        var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,settings);
        EditorUtility.SetDirty(clip);return clip;
    }
    private static Mesh CollisionMesh(Mesh source,string name)
    {
        string path=PhysicsFolder+"/"+name+" Collision.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh==null){mesh=new Mesh();mesh.name=name+" Two Sided Collision";AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
        mesh.indexFormat=source.indexFormat;mesh.vertices=source.vertices;
        int[] original=source.triangles;var triangles=new int[original.Length*2];Array.Copy(original,triangles,original.Length);
        for(int i=0;i<original.Length;i+=3){triangles[original.Length+i]=original[i];triangles[original.Length+i+1]=original[i+2];triangles[original.Length+i+2]=original[i+1];}
        mesh.triangles=triangles;mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
    }
    private sealed class Piece { public Bounds bounds;public List<Vector3> points=new List<Vector3>(); }
    private static List<Piece> Parts(MeshFilter filter,Transform relativeTo)
    {
        var mesh=filter.sharedMesh;var vertices=mesh.vertices;var parents=new int[vertices.Length];
        var welded=new Dictionary<Vector3Int,int>();var matrix=relativeTo.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        for(int i=0;i<vertices.Length;i++)
        {
            Vector3 p=matrix.MultiplyPoint3x4(vertices[i]);vertices[i]=p;
            var key=new Vector3Int(Mathf.RoundToInt(p.x*10000),Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));
            if(welded.TryGetValue(key,out int other))parents[i]=other;else{parents[i]=i;welded[key]=i;}
        }
        int Root(int i){while(parents[i]!=i){parents[i]=parents[parents[i]];i=parents[i];}return i;}
        var triangles=mesh.triangles;
        for(int i=0;i<triangles.Length;i+=3){int root=Root(triangles[i]);parents[Root(triangles[i+1])]=root;parents[Root(triangles[i+2])]=root;}
        var pieces=new Dictionary<int,Piece>();
        for(int i=0;i<vertices.Length;i++)
        {int key=Root(i);if(!pieces.TryGetValue(key,out var p)){p=new Piece{bounds=new Bounds(vertices[i],Vector3.zero)};pieces[key]=p;}p.bounds.Encapsulate(vertices[i]);p.points.Add(vertices[i]);}
        return pieces.Values.Where(p=>p.bounds.size.sqrMagnitude>.0001f).ToList();
    }
    private static void EnsureFolder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        string parent=path.Substring(0,path.LastIndexOf('/'));EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(parent.Length+1));
    }
}
#endif
