// Unity 6 URP. Greenhouse zones; preserves FBX root orientation.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class AgroPackGreenhouseExtrasBuilder
{
    static string Zone;
    static string ScenePath => Zone + "/DemoScene.unity";
    [Serializable] public class MaterialSpec { public string name; public float[] color; public float metallic, smoothness, alpha; public bool emission; }
    [Serializable] public class Library { public MaterialSpec[] materials; }
    static string[] Names;
    static string FBX(string n) => $"{Zone}/Models/{n}/{n}.fbx";
    static string MatPath(string n) => $"{Zone}/Materials/{n}.mat";
    static string PrefabPath(string n) => $"{Zone}/Prefabs/{n}.prefab";

    static void SetZone(bool berry)
    {
        string name=berry?"BerryGreenhouse":"VegetableGreenhouse";
        Zone="Assets/All/"+name;
        Names=berry?new[]{"MicroclimateSensor","SeedlingTable","SeedlingTray"}:new[]{"MicroclimateSensor"};
    }
    [MenuItem("Tools/AgroPack/Add Vegetable Extras v081")]
    public static void BuildVegetable(){Build(false);}
    [MenuItem("Tools/AgroPack/Add Berry Extras v081")]
    public static void BuildBerry(){Build(true);}
    [MenuItem("Tools/AgroPack/Audit Vegetable Extras v081")]
    public static void AuditVegetable(){SetZone(false);Audit();}
    [MenuItem("Tools/AgroPack/Audit Berry Extras v081")]
    public static void AuditBerry(){SetZone(true);Audit();}
    static void Build(bool berry)
    {
        SetZone(berry);
        if (GraphicsSettings.currentRenderPipeline == null || !GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal"))
        { EditorUtility.DisplayDialog("AgroPack", "Open Unity 6 URP project first.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("AgroPack", "Add or replace only the v081 extras group in " + Zone + "? Back up manual edits first.", "Build", "Cancel")) return;
        try
        {
            AssetDatabase.Refresh();
            foreach(string n in Names) if(!File.Exists(FBX(n))) throw new Exception("Missing FBX: "+FBX(n)+". Run Generate_Greenhouse_Extras.py in Blender and merge All into Assets.");
            Directory.CreateDirectory(Zone+"/Materials"); Directory.CreateDirectory(Zone+"/Prefabs"); AssetDatabase.Refresh();
            var lib=JsonUtility.FromJson<Library>(File.ReadAllText(Zone+"/Textures/ExtrasMaterialLibrary.json"));
            if(lib==null || lib.materials==null) throw new Exception("Invalid ExtrasMaterialLibrary.json");
            var shader=Shader.Find("Universal Render Pipeline/Lit"); if(shader==null) throw new Exception("URP/Lit shader not found.");
            var mats=new Dictionary<string,Material>();
            foreach(var spec in lib.materials) mats.Add(spec.name,CreateMaterial(spec,shader));
            AssetDatabase.SaveAssets();
            foreach(string n in Names){Remap(n,mats);MakePrefab(n);}
            AssetDatabase.SaveAssets();
            AddExtras(berry,mats["GHX_Display_Platform"]);
            Audit();
            EditorUtility.DisplayDialog("AgroPack", Names.Length+" FBX and prefabs in "+Zone+". Existing plants and architecture preserved. Inspect placements.","OK");
        }
        catch(Exception e){Debug.LogException(e);EditorUtility.DisplayDialog("AgroPack build stopped",e.Message,"OK");}
        finally{EditorUtility.ClearProgressBar();}
    }

    static Texture2D TextureFor(string name, string suffix, bool srgb, bool normal = false)
    {
        string path = $"{Zone}/Textures/{name}_{suffix}.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) throw new Exception("Missing texture: " + path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        bool dirty = imp.textureType != type || imp.sRGBTexture != srgb || imp.alphaSource != TextureImporterAlphaSource.FromInput || imp.wrapMode != TextureWrapMode.Repeat;
        if (dirty) { imp.textureType = type; imp.sRGBTexture = srgb; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
        if(name=="GHX_LCD" && imp.textureCompression!=TextureImporterCompression.Uncompressed){imp.textureCompression=TextureImporterCompression.Uncompressed;imp.SaveAndReimport();}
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
        m.SetTexture("_BumpMap", TextureFor(s.name, "Normal", false, true)); m.SetFloat("_BumpScale", s.name.StartsWith("GHX_Plastic") ? .12f : .25f);
        m.SetTexture("_OcclusionMap", TextureFor(s.name, "AO", false)); m.SetFloat("_OcclusionStrength", 1);
        m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_OCCLUSIONMAP");
        m.SetFloat("_WorkflowMode", 1); m.DisableKeyword("_SPECULAR_SETUP");
        if (s.emission) { m.SetTexture("_EmissionMap", baseMap); m.SetColor("_EmissionColor", Color.white * .65f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
        else { m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); }
        bool transparent = s.alpha < .999f;
        m.SetFloat("_Surface", transparent ? 1 : 0); m.SetFloat("_Blend", 0); m.SetFloat("_AlphaClip", 0); m.DisableKeyword("_ALPHATEST_ON");
        m.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One)); m.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_ZWrite", transparent ? 0 : 1); m.SetFloat("_Cull", s.name=="GHX_Leaf" ? 0 : 2); m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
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
    static void Block(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name;go.transform.SetParent(parent,true);go.transform.position=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
    }
    static void AddExtras(bool berry, Material platformMat)
    {
        if(!File.Exists(ScenePath)) throw new Exception("Build greenhouse v04 and add plants v05 first.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var building=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="01_Greenhouse");
        if(building==null || building.transform.childCount==0) throw new Exception("Missing v04 greenhouse root.");
        var plants=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="03_Plants_v05");
        if(plants==null) throw new Exception("Add plants v05 before adding extras.");
        var origin=building.transform.GetChild(0).position;
        foreach(var g in scene.GetRootGameObjects().Where(g=>g.name=="04_Extras_v081").ToArray()) UnityEngine.Object.DestroyImmediate(g);
        var group=new GameObject("04_Extras_v081");
        // Hanging beneath the central truss: top at local 3.8m, bottom at 3.0m.
        Place("MicroclimateSensor",origin+new Vector3(0,3f,0),group.transform,scene);
        var display=new GameObject("Extras_Display");display.transform.SetParent(group.transform,false);
        Block("Sensor_Platform",new Vector3(19,.45f,-3.3f),new Vector3(.65f,.9f,.65f),platformMat,display.transform);
        Place("MicroclimateSensor",new Vector3(19,.9f,-3.3f),display.transform,scene);
        if(berry)
        {
            // End aisle beyond the 9m growing rows; keep central doorway clear.
            var p=origin+new Vector3(-2.2f,0,5.25f);
            Place("SeedlingTable",p,group.transform,scene);
            foreach(float x in new[]{-.4f,.4f})Place("SeedlingTray",p+new Vector3(x,.9f,0),group.transform,scene);
            var q=new Vector3(19,0,3.2f);
            Place("SeedlingTable",q,display.transform,scene);
            Place("SeedlingTray",q+new Vector3(0,.9f,0),display.transform,scene);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("DemoScene save failed.");
        Selection.activeGameObject=group;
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
