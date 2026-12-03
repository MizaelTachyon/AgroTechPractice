// Unity 6 URP. Run Tools > AgroPack > Build Agro Laboratory v062 after FBX import.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class AgroLaboratoryBuilder
{
    const string Zone = "Assets/All/AgroLaboratory";
    const string ScenePath = Zone + "/DemoScene.unity";
    [Serializable] public class MaterialSpec { public string name; public float[] color; public float metallic, smoothness, alpha; public bool emission; }
    [Serializable] public class Library { public MaterialSpec[] materials; }
    static readonly string[] Names = {"LaboratoryBuilding","LabTable_Sink","AgronomistDesk","OfficeChair","DualMonitorWorkstation","ReagentCabinet","OpticalMicroscope","Centrifuge","TestTube","TestTubeRack","ErlenmeyerFlask","WashBottle","Secateurs","LaserPrinter","LabStool"};
    static string FBX(string n) => $"{Zone}/Models/{n}/{n}.fbx";
    static string MatPath(string n) => $"{Zone}/Materials/{n}.mat";
    static string PrefabPath(string n) => $"{Zone}/Prefabs/{n}.prefab";

    [MenuItem("Tools/AgroPack/Build Agro Laboratory v062")]
    public static void Build()
    {
        if (GraphicsSettings.currentRenderPipeline == null || !GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal"))
        { EditorUtility.DisplayDialog("AgroPack", "Open a Unity 6 URP project first (not Built-in or HDRP).", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("AgroPack", "Build or replace the generated materials, prefabs and DemoScene for all 15 models? Back up manual edits first.", "Build", "Cancel")) return;
        try
        {
            AssetDatabase.Refresh();
            foreach (string n in Names) if (!File.Exists(FBX(n))) throw new Exception("Missing FBX: " + FBX(n) + " — run Generate_Laboratory.py and copy All after export.");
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
            EditorUtility.DisplayDialog("AgroPack", "15 FBX + 15 prefabs. Exhibition and building with sample equipment layout. Inspect materials, collider shapes, pivots and geometry in DemoScene. See Console for audit.", "OK");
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
        bool dirty = imp.textureType != type || imp.sRGBTexture != srgb || imp.alphaSource != TextureImporterAlphaSource.FromInput || imp.wrapMode != TextureWrapMode.Repeat;
        if (dirty) { imp.textureType = type; imp.sRGBTexture = srgb; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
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
        m.SetFloat("_ZWrite", transparent ? 0 : 1); m.SetFloat("_Cull", s.name == "Lab_Glass" ? 0 : 2); m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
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
    [MenuItem("Tools/AgroPack/Rebuild Laboratory Layout v062")]
    public static void RebuildLayout()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if(!EditorUtility.DisplayDialog("AgroPack", "Replace laboratory DemoScene only? Save a separate copy of any manual edits first.", "Rebuild", "Cancel")) return;
        try {
            foreach(string n in Names) if(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(n)) == null)
                throw new Exception("Missing prefab: " + n + ". Run Build Agro Laboratory v062 first.");
            var floor = AssetDatabase.LoadAssetAtPath<Material>(MatPath("Display_Floor"));
            var platform = AssetDatabase.LoadAssetAtPath<Material>(MatPath("Display_Platform"));
            if(floor == null || platform == null) throw new Exception("Missing display materials; run full Build first.");
            MakeScene(floor,platform);
            Debug.Log("AgroPack v062: laboratory layout rebuilt from orientation markers.");
        } catch(Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("AgroPack",e.Message,"OK"); }
    }
    static void Block(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name;go.transform.SetParent(parent,true);go.transform.position=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
    }
    static void MakeScene(Material floorMat, Material platformMat)
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var stage=new GameObject("Demo_Stage");
        Block("Exhibition_Floor",new Vector3(0,-.05f,0),new Vector3(10,.1f,9),floorMat,stage.transform);
        Block("Building_Pad",new Vector3(11,-.05f,0),new Vector3(10,.1f,9),floorMat,stage.transform);
        var light=new GameObject("Directional Light"); light.transform.rotation=Quaternion.Euler(46,-32,0); var l=light.AddComponent<Light>();l.type=LightType.Directional;l.intensity=1.35f;l.shadows=LightShadows.Soft;
        var fill=new GameObject("Fill Light");fill.transform.rotation=Quaternion.Euler(35,145,0); var fl=fill.AddComponent<Light>();fl.type=LightType.Directional;fl.intensity=.35f;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.49f,.52f,.55f);
        var display=new GameObject("01_Equipment_Exhibition");
        Place("LabTable_Sink",new Vector3(-3,0,2.7f),display.transform,scene);
        Place("AgronomistDesk",new Vector3(0,0,2.7f),display.transform,scene);
        Place("OfficeChair",new Vector3(0,0,1.6f),display.transform,scene);
        PlaceFacing("ReagentCabinet",new Vector3(3,0,2.7f),display.transform,scene,"DoorFrame","COL_Back",Vector3.back);
        Place("LabStool",new Vector3(-3,0,1.55f),display.transform,scene);
        var small=new[]{"DualMonitorWorkstation","OpticalMicroscope","Centrifuge","LaserPrinter","TestTube","TestTubeRack","ErlenmeyerFlask","WashBottle","Secateurs"};
        for(int i=0;i<small.Length;i++){
            float x=-3.6f+(i%5)*1.8f,z=-.3f-(i/5)*2f;
            Block("Display_"+small[i],new Vector3(x,.45f,z),new Vector3(i==0?1.45f:1.15f,.9f,1.15f),platformMat,display.transform);
            var prop = Place(small[i],new Vector3(x,.9f,z),display.transform,scene);
            if(small[i] == "DualMonitorWorkstation") Face(prop,"COL_Keyboard","COL_Monitor",Vector3.back);
        }
        var facility=new GameObject("02_Laboratory_Building");
        var building=Place("LaboratoryBuilding",new Vector3(11,.24f,0),facility.transform,scene);
        var inside=new GameObject("03_Example_Interior_Layout");inside.transform.SetParent(facility.transform,true); Vector3 c0=building.transform.position;
        // Locate entrance from its physical sign; derive coordinates independent of FBX axes.
        Vector3 front = FlatDirection(MarkerCenter(building,"BuildingSign") - c0);
        Vector3 right = Vector3.Cross(Vector3.up,-front).normalized;
        Vector3 P(float x,float y,float z) => c0 + right*x + Vector3.up*y + front*z;
        // Negative z is the wall opposite the entrance. Positive z is the entrance side.
        PlaceFacing("LabTable_Sink",P(-2.65f,0,-2.20f),inside.transform,scene,"DrawerFront","COL_UnderCounterCabinet",front);
        PlaceFacing("LabTable_Sink",P(-.55f,0,-2.20f),inside.transform,scene,"DrawerFront","COL_UnderCounterCabinet",front);
        // Props on the solid left section of the counters, away from sinks.
        Place("Centrifuge",P(-2.93f,.90f,-2.20f),inside.transform,scene);
        Place("WashBottle",P(-2.52f,.90f,-2.20f),inside.transform,scene);
        Place("OpticalMicroscope",P(-.84f,.90f,-2.20f),inside.transform,scene);
        Place("TestTubeRack",P(-.53f,.90f,-2.20f),inside.transform,scene);
        Place("ErlenmeyerFlask",P(-.31f,.90f,-2.20f),inside.transform,scene);
        PlaceFacing("ReagentCabinet",P(2.6f,0,-2.52f),inside.transform,scene,"DoorFrame","COL_Back",front);
        Place("LabStool",P(-2.65f,0,-1.38f),inside.transform,scene);
        Place("LabStool",P(-.55f,0,-1.38f),inside.transform,scene);
        // Desk against side wall, screens toward chair, chair toward desk.
        PlaceFacing("AgronomistDesk",P(3.05f,0,.30f),inside.transform,scene,"COL_Top","ModestyPanel",-right);
        PlaceFacing("DualMonitorWorkstation",P(3.05f,.75f,.30f),inside.transform,scene,"COL_Keyboard","COL_Monitor",-right);
        PlaceFacing("OfficeChair",P(2.15f,0,.30f),inside.transform,scene,"COL_Seat","COL_Back",right);
        PlaceFacing("AgronomistDesk",P(-3.05f,0,.35f),inside.transform,scene,"COL_Top","ModestyPanel",right);
        Place("LaserPrinter",P(-3.05f,.75f,.58f),inside.transform,scene);
        Place("Secateurs",P(-3.05f,.75f,.03f),inside.transform,scene);
        foreach(float x in new[]{-2f,2f}){var g=new GameObject("Interior Inspection Light");g.transform.SetParent(facility.transform,true);g.transform.position=c0+new Vector3(x,2.7f,0);var il=g.AddComponent<Light>();il.type=LightType.Point;il.range=6;il.intensity=1.4f;}
        var cam=new GameObject("Main Camera");cam.tag="MainCamera";cam.transform.position=new Vector3(18,12,-18);cam.transform.LookAt(new Vector3(5,1,0));var c=cam.AddComponent<Camera>();c.fieldOfView=48;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.32f,.38f,.43f);cam.AddComponent<AudioListener>();
        EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("DemoScene save failed.");
        Selection.objects=new UnityEngine.Object[]{display,facility};if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.FrameSelected();
    }

    [MenuItem("Tools/AgroPack/Audit Agro Laboratory v062")]
    public static void Audit()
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
