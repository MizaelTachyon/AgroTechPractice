// Unity 6 URP. Run Tools > AgroPack > Build Warehouse v07 after FBX import.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class AgroSiteBuilder
{
    static string Zone;
    static string ScenePath => Zone + "/DemoScene.unity";
    [Serializable] public class MaterialSpec { public string name; public float[] color; public float metallic, smoothness, alpha; public bool emission; }
    [Serializable] public class Library { public MaterialSpec[] materials; }
    static string[] Names;
    static void SetZone(string name) {
        Zone="Assets/All/"+name;
        if(name=="Checkpoint") Names=new[]{"GuardHouse","BarrierGate","TruckScale"};
        else if(name=="SanitaryCheckpoint") Names=new[]{"SanitaryRoom","HandSanitizer","ShoeCoverStand","CoatLockers"};
        else Names=new[]{"Gazebo","ParkBench","ParkBin","LawnPatch","LampPost"};
    }
    [MenuItem("Tools/AgroPack/Build Checkpoint v08")] public static void BuildCheckpoint(){SetZone("Checkpoint");Build();}
    [MenuItem("Tools/AgroPack/Build Sanitary Checkpoint v08")] public static void BuildSanitary(){SetZone("SanitaryCheckpoint");Build();}
    [MenuItem("Tools/AgroPack/Build Exterior v08")] public static void BuildExterior(){SetZone("Exterior");Build();}
    [MenuItem("Tools/AgroPack/Audit Checkpoint v08")] public static void AuditCheckpoint(){SetZone("Checkpoint");Audit();}
    [MenuItem("Tools/AgroPack/Audit Sanitary Checkpoint v08")] public static void AuditSanitary(){SetZone("SanitaryCheckpoint");Audit();}
    [MenuItem("Tools/AgroPack/Audit Exterior v08")] public static void AuditExterior(){SetZone("Exterior");Audit();}
    static string FBX(string n) => $"{Zone}/Models/{n}/{n}.fbx";
    static string MatPath(string n) => $"{Zone}/Materials/{n}.mat";
    static string PrefabPath(string n) => $"{Zone}/Prefabs/{n}.prefab";

    static void Build()
    {
        if (GraphicsSettings.currentRenderPipeline == null || !GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal"))
        { EditorUtility.DisplayDialog("AgroPack", "Open a Unity 6 URP project first (not Built-in or HDRP).", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("AgroPack", "Build or replace the generated materials, prefabs and DemoScene for this zone? Back up manual edits first.", "Build", "Cancel")) return;
        try
        {
            AssetDatabase.Refresh();
            foreach (string n in Names) if (!File.Exists(FBX(n))) throw new Exception("Missing FBX: " + FBX(n) + " — run Generate_Site.py and copy All after export.");
            Directory.CreateDirectory(Zone + "/Materials"); Directory.CreateDirectory(Zone + "/Prefabs"); AssetDatabase.Refresh();
            var lib = JsonUtility.FromJson<Library>(File.ReadAllText(Zone + "/Textures/MaterialLibrary.json"));
            if (lib == null || lib.materials == null) throw new Exception("Invalid MaterialLibrary.json");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new Exception("URP/Lit shader not found.");
            var materials = new Dictionary<string, Material>();
            foreach (var spec in lib.materials) materials.Add(spec.name, CreateMaterial(spec, shader));
            AssetDatabase.SaveAssets();
            foreach (string name in Names) { Remap(name, materials); MakePrefab(name); }
            AssetDatabase.SaveAssets();
            MakeScene(materials["Display_Floor"], materials["Display_Platform"]);
            Audit();
            EditorUtility.DisplayDialog("AgroPack", "Zone FBX and prefabs created. Inspect materials, collider shapes, pivots and geometry in DemoScene. See Console for audit.", "OK");
        }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("AgroPack build stopped", e.Message, "OK"); }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static Texture2D TextureFor(string name, string suffix, bool srgb, bool normal = false)
    {
        string path = $"{Zone}/Textures/{name}_{suffix}.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) throw new Exception("Missing texture: " + path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        bool dirty = imp.textureType != type || imp.sRGBTexture != srgb || imp.alphaSource != TextureImporterAlphaSource.FromInput || imp.wrapMode != (name.StartsWith("Sign_") && suffix=="Base" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat);
        if (dirty) { imp.textureType = type; imp.sRGBTexture = srgb; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.wrapMode = name.StartsWith("Sign_") && suffix=="Base" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.SaveAndReimport(); }
        if (name.StartsWith("Sign_") && suffix=="Base") {
            bool change=imp.textureCompression!=TextureImporterCompression.Uncompressed || imp.maxTextureSize<1024 || imp.wrapMode!=TextureWrapMode.Clamp;
            if(change){imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=1024;imp.wrapMode=TextureWrapMode.Clamp;imp.SaveAndReimport();}
        }
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (t == null) throw new Exception("Cannot load " + path);
        return t;
    }

    static Material CreateMaterial(MaterialSpec s, Shader shader)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath(s.name));
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, MatPath(s.name)); } else m.shader = shader;
        var baseMap = TextureFor(s.name, "Base", true);
        m.SetTexture("_BaseMap", baseMap); m.SetColor("_BaseColor", new Color(1,1,1,s.alpha));
        m.SetTexture("_MetallicGlossMap", TextureFor(s.name, "Metallic", false)); m.SetFloat("_Metallic", s.metallic); m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0);
        m.SetTexture("_BumpMap", TextureFor(s.name, "Normal", false, true)); m.SetFloat("_BumpScale", s.name.StartsWith("Plastic") ? .12f : .25f);
        m.SetTexture("_OcclusionMap", TextureFor(s.name, "AO", false)); m.SetFloat("_OcclusionStrength", 1);
        m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_OCCLUSIONMAP");
        m.SetFloat("_WorkflowMode", 1); m.DisableKeyword("_SPECULAR_SETUP");
        if (s.emission) { m.SetTexture("_EmissionMap", baseMap); m.SetColor("_EmissionColor", Color.white * .65f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
        else { m.SetTexture("_EmissionMap", null); m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack; }
        bool transparent = s.alpha < .999f;
        m.SetFloat("_Surface", transparent ? 1 : 0); m.SetFloat("_Blend", 0); m.SetFloat("_AlphaClip", 0); m.DisableKeyword("_ALPHATEST_ON");
        m.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One)); m.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_ZWrite", transparent ? 0 : 1); m.SetFloat("_Cull", s.name == "Glass" ? 0 : 2); m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
        m.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
        if (transparent) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); m.DisableKeyword("_ALPHAMODULATE_ON"); m.SetShaderPassEnabled("ShadowCaster", !transparent);
        EditorUtility.SetDirty(m); return m;
    }

    static void Remap(string name, Dictionary<string, Material> mats)
    {
        string path = FBX(name); var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) throw new Exception("Missing ModelImporter: " + path);
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
        imp.globalScale = 1; imp.useFileScale = true; imp.importCameras = false; imp.importLights = false; imp.importAnimation = false;
        imp.SaveAndReimport();
        // Explicit remapping from the imported FBX material name to local URP assets.
        foreach (var item in mats) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), item.Key), item.Value);
        imp.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null) throw new Exception("No imported GameObject: " + path);
        foreach (var r in model.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials)
            if (m == null || !mats.Values.Contains(m)) throw new Exception($"FBX remap failed: {name}/{r.name}, material {(m == null ? "NULL" : m.name)}. See README manual remap.");
    }

    static void MakePrefab(string name)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(FBX(name));
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        try
        {
            go.name = name;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.StartsWith("COL_") || mf.sharedMesh == null) continue;
                var b=mf.sharedMesh.bounds; AddBox(mf.gameObject,b.center,b.size);
            }
            var result = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(name));
            if (result == null) throw new Exception("Failed to save prefab: " + name);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
    static void AddBox(GameObject go, Vector3 center, Vector3 size)
    { var c=go.AddComponent<BoxCollider>(); c.center=center; c.size=new Vector3(Mathf.Max(.002f,size.x),Mathf.Max(.002f,size.y),Mathf.Max(.002f,size.z)); }

    static GameObject Place(string name, Vector3 pos, Transform parent, Scene scene, float yaw=0)
    {
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(name));
        if(asset==null) throw new Exception("Missing prefab: "+name);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
        // Preserve the imported FBX root orientation (Blender Z-up conversion).
        // Apply optional scene yaw in Unity world space, not in the FBX local axes.
        Quaternion importedRotation = go.transform.rotation;
        go.transform.SetParent(parent,true);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * importedRotation;
        return go;
    }
    // Marker centers use mesh bounds in world coordinates, not imported root axes.
    static Vector3 MarkerCenter(GameObject go, string prefix)
    {
        var hits = go.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
        if(hits.Length == 0) throw new Exception("Orientation marker missing: " + go.name + "/" + prefix);
        Vector3 sum = Vector3.zero;
        foreach(var r in hits) sum += r.bounds.center;
        return sum / hits.Length;
    }
    static Vector3 FlatDirection(Vector3 v)
    {
        v.y = 0;
        if(v.sqrMagnitude < 0.000001f) throw new Exception("Invalid horizontal orientation marker");
        return v.normalized;
    }
    static void Face(GameObject go, string frontMarker, string backMarker, Vector3 desired)
    {
        Vector3 actual = FlatDirection(MarkerCenter(go, frontMarker) - MarkerCenter(go, backMarker));
        float turn = Vector3.SignedAngle(actual, FlatDirection(desired), Vector3.up);
        go.transform.rotation = Quaternion.AngleAxis(turn, Vector3.up) * go.transform.rotation;
    }
    static GameObject PlaceFacing(string name, Vector3 pos, Transform parent, Scene scene,
        string frontMarker, string backMarker, Vector3 desired)
    {
        var go = Place(name,pos,parent,scene);
        Face(go,frontMarker,backMarker,desired);
        return go;
    }
    static void Block(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name;go.transform.SetParent(parent,true);go.transform.position=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
    }
    static void MakeScene(Material floorMat, Material platformMat)
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var stage=new GameObject("Demo_Stage");
        var l=new GameObject("Directional Light").AddComponent<Light>();l.transform.rotation=Quaternion.Euler(46,-32,0);l.type=LightType.Directional;l.intensity=1.35f;l.shadows=LightShadows.Soft;
        var fl=new GameObject("Fill Light").AddComponent<Light>();fl.transform.rotation=Quaternion.Euler(35,145,0);fl.type=LightType.Directional;fl.intensity=.35f;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.49f,.52f,.55f);
        var layout=new GameObject("01_Example_Layout");
        var display=new GameObject("02_Asset_Exhibition");
        if(Zone.EndsWith("/Checkpoint")) {
            var asphalt=AssetDatabase.LoadAssetAtPath<Material>(MatPath("Asphalt"));
            Block("CheckpointPad",new Vector3(0,-.05f,0),new Vector3(15,.1f,22),floorMat,stage.transform);
            Block("Road",new Vector3(2,.012f,0),new Vector3(5,.025f,21),asphalt,stage.transform);
            Place("TruckScale",new Vector3(2,.025f,0),layout.transform,scene);
            var cabin=Place("GuardHouse",new Vector3(-3.7f,0,-6.5f),layout.transform,scene);
            Face(cabin,"BuildingSign","COL_BackWall",Vector3.right);
            var gate=Place("BarrierGate",new Vector3(-.25f,.025f,-9.6f),layout.transform,scene);
            Face(gate,"COL_StopPost","COL_Housing",Vector3.right);
            Block("ExhibitPad",new Vector3(17,-.05f,0),new Vector3(12,.1f,20),floorMat,stage.transform);
            Place("GuardHouse",new Vector3(15,0,-6),display.transform,scene);
            Place("BarrierGate",new Vector3(13,0,-1),display.transform,scene);
            Place("TruckScale",new Vector3(20,0,0),display.transform,scene);
        } else if(Zone.EndsWith("/SanitaryCheckpoint")) {
            Block("SanitaryPad",new Vector3(0,-.05f,0),new Vector3(9,.1f,8),floorMat,stage.transform);
            var room=Place("SanitaryRoom",Vector3.zero,layout.transform,scene);
            Vector3 front=FlatDirection(MarkerCenter(room,"BuildingSign")-room.transform.position);
            Vector3 right=Vector3.Cross(Vector3.up,-front).normalized;
            Vector3 P(float x,float z)=>room.transform.position+right*x+front*z+Vector3.up*.18f;
            PlaceFacing("HandSanitizer",P(-1.85f,.95f),layout.transform,scene,"SensorWindow","COL_Dispenser",right);
            PlaceFacing("ShoeCoverStand",P(1.75f,.90f),layout.transform,scene,"ShoesSign","Back",-right);
            PlaceFacing("CoatLockers",P(0,-1.55f),layout.transform,scene,"COL_LockerDoor","COL_Back",front);
            var il=new GameObject("Interior Light").AddComponent<Light>();il.transform.position=new Vector3(0,2.5f,0);il.type=LightType.Point;il.intensity=1.7f;il.range=6;
            Block("ExhibitPad",new Vector3(10,-.05f,0),new Vector3(8,.1f,7),floorMat,stage.transform);
            Place("HandSanitizer",new Vector3(8,0,0),display.transform,scene);
            Place("ShoeCoverStand",new Vector3(10,0,0),display.transform,scene);
            Place("CoatLockers",new Vector3(12,0,0),display.transform,scene);
        } else {
            Block("ParkPad",new Vector3(0,-.05f,0),new Vector3(15,.1f,15),floorMat,stage.transform);
            Place("Gazebo",Vector3.zero,layout.transform,scene);
            for(int i=0;i<4;i++) {
                float a=i*90; Quaternion q=Quaternion.AngleAxis(a,Vector3.up);Vector3 dir=q*Vector3.forward;
                Place("LawnPatch",q*new Vector3(4.6f,0,4.6f),layout.transform,scene);
                PlaceFacing("ParkBench",dir*3.35f,layout.transform,scene,"COL_SeatSlat","COL_BackSlat",-dir);
                Place("ParkBin",q*new Vector3(1.55f,0,3.55f),layout.transform,scene);
                Place("LampPost",q*new Vector3(-1.65f,0,5.75f),layout.transform,scene,a);
            }
            Block("ExhibitPad",new Vector3(14,-.05f,0),new Vector3(10,.1f,11),floorMat,stage.transform);
            Place("ParkBench",new Vector3(12,0,-3),display.transform,scene);
            Place("ParkBin",new Vector3(15,0,-3),display.transform,scene);
            Place("LampPost",new Vector3(17,0,-3),display.transform,scene);
            Place("LawnPatch",new Vector3(14,0,1.8f),display.transform,scene);
        }
        var cam=new GameObject("Main Camera");cam.tag="MainCamera";cam.transform.position=new Vector3(18,19,-27);cam.transform.LookAt(new Vector3(7,1,0));var c=cam.AddComponent<Camera>();c.fieldOfView=55;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.32f,.38f,.43f);cam.AddComponent<AudioListener>();
        EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("DemoScene save failed.");
        Selection.objects=new UnityEngine.Object[]{layout,display};if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.FrameSelected();
    }

    static void Audit()
    {
        int errors=0, models=0, prefabs=0;
        foreach (string n in Names)
        {
            foreach (string path in new[]{FBX(n),PrefabPath(n)})
            {
                var go=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(go==null){Debug.LogError("Missing: "+path);errors++;continue;}
                bool isPrefab=path.EndsWith(".prefab"); if(isPrefab)prefabs++;else models++;
                foreach(var r in go.GetComponentsInChildren<Renderer>(true)) foreach(var m in r.sharedMaterials)
                {
                    if(m==null || m.shader==null || m.shader.name!="Universal Render Pipeline/Lit" || m.GetTexture("_BaseMap")==null || m.GetTexture("_BumpMap")==null || m.GetTexture("_MetallicGlossMap")==null || m.GetTexture("_OcclusionMap")==null)
                    {Debug.LogError("Incomplete material: "+path+" / "+r.name);errors++;}
                }
                if(isPrefab && go.GetComponentsInChildren<Collider>(true).Length==0){Debug.LogError("No collider: "+path);errors++;}
                foreach(var pivot in go.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("PIVOT_"))) if(pivot.childCount==0){Debug.LogError("Empty pivot: "+path+" / "+pivot.name);errors++;}
            }
        }
        if(!File.Exists(ScenePath)){Debug.LogError("Missing DemoScene");errors++;}
        Debug.Log($"AgroPack audit: {models}/{Names.Length} FBX, {prefabs}/{Names.Length} prefabs, {errors} errors. Audit is structural only; inspect appearance, scale and movement manually.");
        if(errors>0) throw new Exception($"Audit: {errors} errors. See Unity Console.");
    }
}
