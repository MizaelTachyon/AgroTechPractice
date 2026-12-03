// Unity 6 URP. Editor-only. Built for the eight DemoScene files in All.zip.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class AgroparkCompleteBuilder
{
    const string All = "Assets/All/";
    const string Output = All + "Agropark_DemoScene.unity";
    const string Menu = "Tools/AgroPack/";
    static readonly string[] Zones = {"VegetableGreenhouse", "BerryGreenhouse", "FertilizerRoom", "AgroLaboratory", "Warehouse", "Checkpoint", "SanitaryCheckpoint", "Exterior"};
    static Material grass, asphalt, concrete, white, blue;

    [MenuItem(Menu + "Build Complete Agropark")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("Exit Play Mode first."); return; }
        try { Preflight(); }
        catch (Exception e) { Debug.LogError(e.Message); EditorUtility.DisplayDialog("Agropark", e.Message, "OK"); return; }
        if (!EditorUtility.DisplayDialog("Agropark", "Create or replace only Agropark_DemoScene.unity? All eight source DemoScenes, FBX, materials and prefabs remain unchanged. Back up any manual edits to the combined scene first.", "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var previous = EditorSceneManager.GetSceneManagerSetup();
        Scene target = default;
        try
        {
            target = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(target);
            var campus = new GameObject("01_Agropark_Zones").transform;
            var road = new GameObject("02_Site_Roads_and_Paths").transform;
            var samples = new GameObject("03_Technical_Samples").transform;
            EditorUtility.DisplayProgressBar("Agropark", "Copying greenhouse layouts...", .12f);
            Transfer(target,campus,"VegetableGreenhouse", new[]{"01_Greenhouse","03_Plants_v05","04_Extras_v081"},"VegetableGreenhouse",new Vector3(-17,0,22),Vector3.right,new[]{"DoorSensor","DoorTrack","COL_DoorGlass"});
            Transfer(target,campus,"BerryGreenhouse", new[]{"01_Greenhouse","03_Plants_v05","04_Extras_v081"},"BerryGreenhouse",new Vector3(-17,0,3),Vector3.right,new[]{"DoorSensor","DoorTrack","COL_DoorGlass"});
            EditorUtility.DisplayProgressBar("Agropark", "Copying technical buildings...", .34f);
            Transfer(target,campus,"FertilizerRoom",new[]{"02_Fertilizer_Building"},"FertilizerBuilding",new Vector3(14,0,23),Vector3.left,new[]{"BuildingSign"});
            Transfer(target,campus,"AgroLaboratory",new[]{"02_Laboratory_Building"},"LaboratoryBuilding",new Vector3(14,0,9),Vector3.left,new[]{"BuildingSign"});
            Transfer(target,campus,"Warehouse",new[]{"02_Warehouse"},"WarehouseBuilding",new Vector3(19,0,-9),Vector3.left,new[]{"BuildingSign"});
            EditorUtility.DisplayProgressBar("Agropark", "Copying gate, sanitary building and park...", .53f);
            var gate = Transfer(target,campus,"Checkpoint",new[]{"01_Example_Layout"},"TruckScale",new Vector3(0,0,-31),Vector3.zero,null);
            AlignCheckpoint(gate);
            Transfer(target,campus,"SanitaryCheckpoint",new[]{"01_Example_Layout","Interior Light"},"SanitaryRoom",new Vector3(13,0,-29),Vector3.left,new[]{"BuildingSign"});
            Transfer(target,campus,"Exterior",new[]{"01_Example_Layout"},"Gazebo",new Vector3(-18,0,-24),Vector3.zero,null);
            EditorUtility.DisplayProgressBar("Agropark", "Building the site roads and technical samples...", .73f);
            Site(road);
            var catalog = Catalog();
            var present = Present(campus);
            AddSamples(samples,catalog.Where(p=>!present.Contains(p)).ToArray(),target,road);
            SetupLightingAndCamera();
            // Enforce one scene and keep source files unmodified. Save only after successful assembly.
            var allPresent=Present(campus); allPresent.UnionWith(Present(samples));
            var absent=catalog.Where(p=>!allPresent.Contains(p)).ToArray();
            if(absent.Length>0) throw new Exception("Missing prefab instances: "+string.Join(", ",absent));
            EditorSceneManager.MarkSceneDirty(target);
            if(!EditorSceneManager.SaveScene(target,Output)) throw new Exception("Could not save "+Output);
            AssetDatabase.Refresh();
            Selection.activeGameObject=campus.gameObject;
            if(SceneView.lastActiveSceneView!=null) SceneView.lastActiveSceneView.LookAt(new Vector3(0,0,3),Quaternion.Euler(55,-25,0),67f,false,true);
            Debug.Log($"Agropark: saved {Output}. Zones: {campus.childCount}/8. Prefab assets represented: {allPresent.Intersect(catalog).Count()}/{catalog.Length}. Source DemoScenes not saved or changed.");
            EditorUtility.DisplayDialog("Agropark",$"Combined scene created. 8 zones; {catalog.Length} prefab types represented. See Console and inspect site, materials, access paths and colliders.","OK");
        }
        catch(Exception e)
        {
            Debug.LogException(e);
            // Discard the incomplete, unsaved combined scene. Restore previous scene setup if possible.
            if(target.IsValid() && target.isLoaded && string.IsNullOrEmpty(target.path))
            {
                try { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single); } catch { }
            }
            if(previous.Length>0 && previous.All(s=>!string.IsNullOrEmpty(s.path)))
                try { EditorSceneManager.RestoreSceneManagerSetup(previous); } catch(Exception restore) { Debug.LogWarning(restore.Message); }
            EditorUtility.DisplayDialog("Agropark", "Build failed. See Console. Source DemoScenes were not saved.\n"+e.Message, "OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void Preflight()
    {
        foreach(var zone in Zones)
        {
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(All+zone+"/DemoScene.unity")==null) throw new Exception("Missing scene: "+All+zone+"/DemoScene.unity");
        }
        if(GraphicsSettings.currentRenderPipeline==null || !GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal")) throw new Exception("Open the original Unity 6 URP project (Universal Render Pipeline).");
        grass=MaterialAt("Exterior","Grass"); asphalt=MaterialAt("Checkpoint","Asphalt"); concrete=MaterialAt("Exterior","Concrete_Floor"); white=MaterialAt("Exterior","Plastic_White"); blue=MaterialAt("Exterior","Steel_Painted");
        if(Catalog().Length==0) throw new Exception("No prefabs under the eight zones.");
    }
    static Material MaterialAt(string zone,string name)
    {
        var path=All+zone+"/Materials/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null) throw new Exception("Missing material: "+path);
        return mat;
    }
    static string[] Catalog() => Zones.SelectMany(z=>AssetDatabase.FindAssets("t:Prefab",new[]{All+z+"/Prefabs"}).Select(AssetDatabase.GUIDToAssetPath)).Where(p=>p.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)).Distinct().OrderBy(p=>p).ToArray();
    static Transform FindPrefab(Transform parent,string name)
    {
        var expected="/"+name+".prefab";
        foreach(var t in parent.GetComponentsInChildren<Transform>(true))
            if(PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)??"").EndsWith(expected,StringComparison.OrdinalIgnoreCase)) return t;
        throw new Exception("Missing instance of "+name+" in "+parent.name);
    }
    static bool Marker(Transform parent,string prefix,out Vector3 center)
    {
        var ts=parent.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(ts.Length==0){center=Vector3.zero;return false;}
        var sum=Vector3.zero;
        foreach(var t in ts) { var r=t.GetComponent<Renderer>(); sum+=r!=null?r.bounds.center:t.position; }
        center=sum/ts.Length;return true;
    }
    static Vector3 Flat(Vector3 v){v.y=0;return v;}
    static Transform Transfer(Scene target, Transform campus, string zone, string[] rootNames,string anchorName,Vector3 destination,Vector3 facing,string[] markers)
    {
        Scene source=EditorSceneManager.OpenScene(All+zone+"/DemoScene.unity",OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(target);
            var roots=source.GetRootGameObjects();
            var group=new GameObject(zone).transform;group.SetParent(campus,false);
            foreach(string name in rootNames)
            {
                var root=roots.SingleOrDefault(g=>g.name==name);
                if(root==null) throw new Exception("Missing root "+name+" in "+zone+". Use the submitted All.zip or update the zone first.");
                // Move non-prefab parent roots: preserve their existing prefab instance overrides and transforms.
                SceneManager.MoveGameObjectToScene(root,target);
                root.transform.SetParent(group,true);
            }
            // Only remove these exhibition children from the moved copies, never from the saved source scene.
            foreach(var t in group.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Specimen_Display"||t.name=="Extras_Display").ToArray()) UnityEngine.Object.DestroyImmediate(t.gameObject);
            var anchor=FindPrefab(group,anchorName);
            if(facing.sqrMagnitude>.01f && markers!=null)
            {
                Vector3 front=Vector3.zero;
                foreach(var m in markers) if(Marker(anchor,m,out var c)){front=Flat(c-anchor.position);if(front.sqrMagnitude>.01f)break;}
                if(front.sqrMagnitude>.01f) group.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(front,facing,Vector3.up),Vector3.up)*group.rotation;
                else Debug.LogWarning("No facade marker on "+zone+"; kept the source orientation.");
            }
            group.position+=Flat(destination-anchor.position); // Keep the original ground height of the source scene.
            return group;
        }
        finally
        {
            // Closing without SaveScene discards temporary source-scene changes.
            if(source.IsValid()&&source.isLoaded) EditorSceneManager.CloseScene(source,true);
            if(target.IsValid()&&target.isLoaded) SceneManager.SetActiveScene(target);
        }
    }
    static Bounds BoundsOf(Transform t)
    {
        var rs=t.GetComponentsInChildren<Renderer>(true).Where(r=>r.gameObject.activeInHierarchy && r.enabled).ToArray();
        if(rs.Length==0) throw new Exception("No visible renderers: "+t.name);
        Bounds b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
    }
    static void AlignCheckpoint(Transform group)
    {
        var scale=FindPrefab(group,"TruckScale");
        // Use the physical platform mesh, not its indicator post, to determine the truck direction.
        var deck=scale.GetComponentsInChildren<Renderer>(true).Where(r=>r.name.StartsWith("COL_WeighDeck")).ToArray();
        if(deck.Length>0){var b=deck[0].bounds;foreach(var r in deck.Skip(1))b.Encapsulate(r.bounds);if(b.size.x>b.size.z)scale.Rotate(Vector3.up,90,Space.World);}
        var gate=FindPrefab(group,"BarrierGate");
        if(Marker(gate,"COL_StopPost",out var stop)&&Marker(gate,"COL_Housing",out var housing)){
            Vector3 axis=Flat(stop-housing);if(axis.sqrMagnitude>.01f)gate.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(axis,Vector3.right,Vector3.up),Vector3.up)*gate.rotation;
        }
        // Keep both posts within the roadway, ahead of the weighing platform.
        Bounds g=BoundsOf(gate); gate.position+=new Vector3(-g.center.x,0,-42-g.center.z);
        var guard=FindPrefab(group,"GuardHouse"); guard.position=new Vector3(-6.3f,guard.position.y,-37.4f);
        if(Marker(guard,"BuildingSign",out var sign)){
            var f=Flat(sign-guard.position);if(f.sqrMagnitude>.01f)guard.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(f,Vector3.right,Vector3.up),Vector3.up)*guard.rotation;
        }
    }
    static void Block(Transform parent,string name,float x,float z,float width,float depth,Material mat,float top=0,float thickness=.12f,bool collision=true)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.position=new Vector3(x,top-thickness/2,z);go.transform.localScale=new Vector3(width,thickness,depth);go.GetComponent<Renderer>().sharedMaterial=mat;
        if(!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }
    static void Site(Transform p)
    {
        // Separate levels to avoid coplanar surfaces: grass -0.035m, pads 0, road +0.025m, paint +0.029m.
        Block(p,"Ground_Grass",0,4,70,102,grass,-.035f,.25f);
        Block(p,"Main_Access_Road",0,-5,7,82,asphalt,.025f,.14f);
        Block(p,"Guardhouse_Pad",-6.4f,-37.5f,5.6f,7,concrete,0);
        Block(p,"Vegetable_Greenhouse_Pad",-17,22,17,13,concrete);
        Block(p,"Berry_Greenhouse_Pad",-17,3,17,13,concrete);
        Block(p,"Fertilizer_Pad",14,23,11,12,concrete);
        Block(p,"Laboratory_Pad",14,9,11,12,concrete);
        Block(p,"Warehouse_Yard",19,-9,24,16,concrete);
        Block(p,"Sanitary_Pad",13,-29,9,9,concrete);
        Block(p,"Park_Pad",-18,-24,15,15,concrete);
        // Paths meet the pads and main road. No intersection with building footprints.
        foreach(float z in new[]{22f,3f}) Block(p,"Greenhouse_Walkway",-6, z,5,2.4f,concrete,0);
        foreach(float z in new[]{23f,9f}) Block(p,"Service_Walkway",6,z,5,2.4f,concrete,0);
        Block(p,"Warehouse_Drive",5.25f,-9,3.5f,8,asphalt,.025f,.14f);
        Block(p,"Sanitary_Walkway",6,-29,5,2.4f,concrete,0);
        Block(p,"Park_Walkway",-7,-24,7,2.5f,concrete,0);
        // Road markings leave the weighbridge and gate clear.
        for(int z=-19;z<33;z+=5) if(Math.Abs(z+9)>4 && Math.Abs(z-3)>2 && Math.Abs(z-22)>2) Block(p,"Road_Centerline",0,z,.12f,2.4f,white,.029f,.003f,false);
        foreach(float z in new[]{3f,22f}) for(int i=0;i<7;i++) Block(p,"Pedestrian_Crossing",-2.7f+i*.9f,z,.48f,1.8f,white,.03f,.003f,false);
        // Parking bays in loading yard away from the loading ramp.
        for(int i=0;i<4;i++) Block(p,"Loading_Bay_Line",9+i*2.6f,-15.8f,.08f,2f,white,.006f,.003f,false);
    }
    static HashSet<string> Present(Transform root)
    {
        var paths=new HashSet<string>();
        void Walk(Transform t)
        {
            if(PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
            {
                var path=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                if(!string.IsNullOrEmpty(path)&&path.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)) {paths.Add(path);return;}
            }
            foreach(Transform child in t) Walk(child);
        }
        Walk(root);return paths;
    }
    static void AddSamples(Transform group,string[] missing,Scene scene,Transform site)
    {
        if(missing.Length==0) return;
        // Only prefab types not present in the eight real layouts: no duplicate display copies of whole zones.
        // Size-aware rows. Small tools have simple inspection benches; large greenhouse modules stay on grade.
        float left=-30, right=30, x=left, z=39, rowDepth=0;
        foreach(string path in missing.OrderBy(p=>p.Contains("GreenhouseBay")?0:p.Contains("SlidingEntrance")?1:2).ThenBy(p=>p))
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(asset==null)throw new Exception("Missing sample prefab: "+path);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);go.transform.SetParent(group,true);
            var b=BoundsOf(go.transform);
            bool small=b.size.y<.65f && Mathf.Max(b.size.x,b.size.z)<1.6f;
            float w=Mathf.Max(small?1.3f:1f,b.size.x+.35f), d=Mathf.Max(small?1.1f:1f,b.size.z+.35f);
            if(x+w>right&&x>left){x=left;z+=rowDepth+1.6f;rowDepth=0;}
            float cx=x+w/2,cz=z+d/2,baseY=small?.85f:0f;
            go.transform.position+=new Vector3(cx-b.center.x,baseY-b.min.y,cz-b.center.z);
            if(small)
            {
                Block(group,"Inspection_Bench_"+asset.name,cx,cz,w,d,blue,.85f,.08f);
                foreach(float sx in new[]{-.35f,.35f}) foreach(float sz in new[]{-.3f,.3f}) Block(group,"Bench_Leg",cx+sx*w,cz+sz*d,.08f,.08f,blue,.77f,.77f);
            }
            x+=w+1.1f;rowDepth=Mathf.Max(rowDepth,d);
        }
        float end=z+rowDepth+1.5f;
        Block(site,"Technical_Samples_Pad",0,(37+end)/2,64,end-37,concrete,0);
        Block(site,"Technical_Samples_Access",0,36.5f,3,1,concrete,0);
        if(end>55f) Block(site,"Technical_Ground_Extension",0,(55f+end+2)/2,70,end+2-55f,grass,-.035f,.25f);
        Debug.Log("Agropark technical samples: "+missing.Length+" additional prefab types.");
    }
    static void SetupLightingAndCamera()
    {
        var rig=new GameObject("04_Lighting_and_Camera").transform;
        var sun=new GameObject("Sun").AddComponent<Light>();sun.transform.SetParent(rig,false);sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(48,-32,0);sun.intensity=1.35f;sun.shadows=LightShadows.Soft;
        RenderSettings.sun=sun;
        var fill=new GameObject("Sky_Fill").AddComponent<Light>();fill.transform.SetParent(rig,false);fill.type=LightType.Directional;fill.transform.rotation=Quaternion.Euler(35,145,0);fill.intensity=.30f;fill.shadows=LightShadows.None;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.49f,.52f,.55f);RenderSettings.fog=false;
        var camera=new GameObject("Main Camera");camera.transform.SetParent(rig,false);camera.tag="MainCamera";camera.transform.position=new Vector3(62,85,-91);camera.transform.LookAt(new Vector3(0,0,4));
        var c=camera.AddComponent<Camera>();c.orthographic=true;c.orthographicSize=59;c.nearClipPlane=.3f;c.farClipPlane=350;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.38f,.46f,.53f);camera.AddComponent<AudioListener>();
    }
    [MenuItem(Menu+"Audit Complete Agropark")]
    public static void Audit()
    {
        var s=SceneManager.GetActiveScene();if(s.path!=Output){Debug.LogError("Open "+Output+" first.");return;}
        var catalog=Catalog();var paths=new HashSet<string>();foreach(var root in s.GetRootGameObjects())paths.UnionWith(Present(root.transform));
        int errors=0,renderers=0;foreach(var p in catalog)if(!paths.Contains(p)){Debug.LogError("Missing prefab type: "+p);errors++;}
        foreach(var root in s.GetRootGameObjects())foreach(var r in root.GetComponentsInChildren<Renderer>(true))
        {
            renderers++;foreach(var m in r.sharedMaterials)if(m==null||m.shader==null||m.shader.name=="Hidden/InternalErrorShader"){Debug.LogError("Missing/error material on "+r.name,r);errors++;}
        }
        Debug.Log($"Agropark audit: {catalog.Count(paths.Contains)}/{catalog.Length} prefab types, {renderers} renderers, {errors} missing prefab/material errors. Manual visual, collider, pivot and performance inspection still required.");
    }
}
