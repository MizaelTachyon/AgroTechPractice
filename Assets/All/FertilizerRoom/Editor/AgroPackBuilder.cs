// Unity 6 URP. Run Tools > AgroPack > Build Fertilizer Room v03 after FBX import.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class AgroPackBuilder
{
    const string Zone = "Assets/All/FertilizerRoom";
    const string ScenePath = Zone + "/DemoScene.unity";
    [Serializable] public class MaterialSpec { public string name; public float[] color; public float metallic, smoothness, alpha; public bool emission; }
    [Serializable] public class Library { public MaterialSpec[] materials; }
    static readonly string[] Names = {"IBC_1000L","SolutionTank_A_500L","SolutionTank_B_500L","Canister_Iron_20L","Canister_Potassium_20L","Canister_Calcium_20L","BallValve","PH_EC_Meter","FertilizerBuilding","CentrifugalPump","PipeManifold","PipeSupport","PumpControlCabinet","PipeStraight_1m","PipeElbow_90"};
    static string FBX(string n) => $"{Zone}/Models/{n}/{n}.fbx";
    static string MatPath(string n) => $"{Zone}/Materials/{n}.mat";
    static string PrefabPath(string n) => $"{Zone}/Prefabs/{n}.prefab";

    [MenuItem("Tools/AgroPack/Build Fertilizer Room v03")]
    public static void Build()
    {
        if (GraphicsSettings.currentRenderPipeline == null || !GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal"))
        { EditorUtility.DisplayDialog("AgroPack", "Open a Unity 6 URP project first (not Built-in or HDRP).", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("AgroPack", "Build or replace the generated materials, prefabs and DemoScene for all 15 models? Back up manual edits first.", "Build", "Cancel")) return;
        try
        {
            AssetDatabase.Refresh();
            foreach (string n in Names) if (!File.Exists(FBX(n))) throw new Exception("Missing FBX: " + FBX(n) + " — ensure the v02 FBX files are in the project and run Generate_Fertilizer_Extension.py for the seven new models.");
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
        else { m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); }
        bool transparent = s.alpha < .999f;
        m.SetFloat("_Surface", transparent ? 1 : 0); m.SetFloat("_Blend", 0); m.SetFloat("_AlphaClip", 0); m.DisableKeyword("_ALPHATEST_ON");
        m.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One)); m.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_ZWrite", transparent ? 0 : 1); m.SetFloat("_Cull", 2); m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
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
                if (mf.name.StartsWith("COL_TankShell"))
                {
                    // Determine the vertical axis from the tallest mesh dimension,
                    // independent of FBX local-axis conversion. Approximate square walls.
                    var b = mf.sharedMesh.bounds; float t = .045f;
                    int vertical = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : (b.size.y >= b.size.z ? 1 : 2);
                    for(int axis=0;axis<3;axis++) if(axis!=vertical)
                    {
                        Vector3 size=b.size; size[axis]=t;
                        Vector3 offset=Vector3.zero; offset[axis]=b.extents[axis]-t/2;
                        AddBox(mf.gameObject,b.center+offset,size); AddBox(mf.gameObject,b.center-offset,size);
                    }
                }
                else { var b=mf.sharedMesh.bounds; AddBox(mf.gameObject,b.center,b.size); }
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
    static void Block(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name;go.transform.SetParent(parent,true);go.transform.position=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
    }
    static void MakeScene(Material floorMat, Material platformMat)
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var stage=new GameObject("Demo_Stage");
        Block("Exhibition_Floor",new Vector3(3,-.05f,1.5f),new Vector3(10,.1f,8),floorMat,stage.transform);
        Block("Building_Pad",new Vector3(13,-.05f,2),new Vector3(10,.1f,9),floorMat,stage.transform);
        var light=new GameObject("Directional Light");light.transform.rotation=Quaternion.Euler(46,-32,0);var l=light.AddComponent<Light>();l.type=LightType.Directional;l.intensity=1.35f;l.shadows=LightShadows.Soft;
        var fill=new GameObject("Fill Light");fill.transform.rotation=Quaternion.Euler(35,145,0);var fl=fill.AddComponent<Light>();fl.type=LightType.Directional;fl.intensity=.35f;fl.shadows=LightShadows.None;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.49f,.52f,.55f);
        var display=new GameObject("01_Equipment_Exhibition");
        var sequence=new[]{"IBC_1000L","IBC_1000L","SolutionTank_A_500L","SolutionTank_B_500L","Canister_Iron_20L","Canister_Potassium_20L","Canister_Calcium_20L","BallValve","PH_EC_Meter"};
        for(int i=0;i<sequence.Length;i++)
        {
            bool large=i<4;float x=large?i*2f:(i-4)*1.5f;float z=large?2.3f:-.5f;float y=0;
            if(!large){Block("Display_Platform_"+sequence[i],new Vector3(x,.35f,z),new Vector3(.9f,.7f,.9f),platformMat,display.transform);y=.7f;}
            var go=Place(sequence[i],new Vector3(x,y,z),display.transform,scene);if(i==1)go.name="IBC_1000L_02";
        }
        Place("CentrifugalPump",new Vector3(0,0,4.1f),display.transform,scene);
        Place("PipeManifold",new Vector3(2.2f,0,4.1f),display.transform,scene);
        Place("PipeSupport",new Vector3(4.5f,0,4.1f),display.transform,scene);
        Place("PumpControlCabinet",new Vector3(6,0,4.1f),display.transform,scene);
        Block("Pipe_Module_Platform",new Vector3(7,.35f,2.1f),new Vector3(1.35f,.7f,1.35f),platformMat,display.transform);
        Place("PipeStraight_1m",new Vector3(7,.7f,1.9f),display.transform,scene);
        Place("PipeElbow_90",new Vector3(7,.7f,2.45f),display.transform,scene);
        var facility=new GameObject("02_Fertilizer_Building");
        var building=Place("FertilizerBuilding",new Vector3(13,.24f,2),facility.transform,scene);
        var inside=new GameObject("03_Example_Interior_Layout");inside.transform.SetParent(facility.transform,true);
        Vector3 c0=building.transform.position;
        // Sample arrangement only; not a functioning hydraulic simulation.
        Place("IBC_1000L",c0+new Vector3(-2.8f,0,1.9f),inside.transform,scene);
        Place("IBC_1000L",c0+new Vector3(-1.3f,0,1.9f),inside.transform,scene);
        Place("SolutionTank_A_500L",c0+new Vector3(1.0f,0,1.9f),inside.transform,scene);
        Place("SolutionTank_B_500L",c0+new Vector3(2.5f,0,1.9f),inside.transform,scene);
        Place("PipeManifold",c0+new Vector3(2.3f,0,.35f),inside.transform,scene,90);
        Place("CentrifugalPump",c0+new Vector3(2.25f,0,-.85f),inside.transform,scene);
        Place("PipeSupport",c0+new Vector3(2.25f,0,-1.7f),inside.transform,scene,90);
        Place("PumpControlCabinet",c0+new Vector3(-3.2f,0,-1.45f),inside.transform,scene,90);
        for(int i=0;i<3;i++)Place(sequence[4+i],c0+new Vector3(-2.7f+i*.43f,0,.1f),inside.transform,scene);
        var interiorLight=new GameObject("Interior Inspection Light");interiorLight.transform.SetParent(facility.transform,true);interiorLight.transform.position=c0+new Vector3(0,2.7f,0);var il=interiorLight.AddComponent<Light>();il.type=LightType.Point;il.range=7;il.intensity=1.8f;
        var cam=new GameObject("Main Camera");cam.tag="MainCamera";cam.transform.position=new Vector3(19,12,-16);cam.transform.LookAt(new Vector3(8,1,2));var c=cam.AddComponent<Camera>();c.fieldOfView=48;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.32f,.38f,.43f);cam.AddComponent<AudioListener>();
        EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("DemoScene save failed.");
        Selection.objects=new UnityEngine.Object[]{display,facility};if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.FrameSelected();
    }

    [MenuItem("Tools/AgroPack/Rebuild DemoScene v03 (Axis Fix)")]
    public static void RebuildDemoSceneAxisFix()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("AgroPack", "Replace generated DemoScene? Existing FBX, materials and prefabs will not be modified. Back up manual scene edits first.", "Rebuild", "Cancel")) return;
        try
        {
            foreach (string name in Names)
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(name)) == null)
                    throw new Exception("Missing prefab: " + name + ". Run Build Fertilizer Room v03 first.");
            var floor = AssetDatabase.LoadAssetAtPath<Material>(MatPath("Display_Floor"));
            var platform = AssetDatabase.LoadAssetAtPath<Material>(MatPath("Display_Platform"));
            if (floor == null || platform == null)
                throw new Exception("Missing display materials. Run Build Fertilizer Room v03 first.");
            MakeScene(floor, platform);
            Debug.Log("AgroPack: DemoScene rebuilt with original FBX root rotations preserved.");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("AgroPack rebuild stopped", e.Message, "OK");
        }
    }

    [MenuItem("Tools/AgroPack/Audit Fertilizer Room v03")]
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
