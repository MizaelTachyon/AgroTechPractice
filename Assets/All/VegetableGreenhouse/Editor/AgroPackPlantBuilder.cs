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

public static class AgroPackPlantBuilder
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
        Zone="Assets/All/"+(berry?"BerryGreenhouse":"VegetableGreenhouse");
        Names=berry?new[]{"StrawberryPlant","RockwoolMat"}:new[]{"TomatoPlant","TomatoPlant_Chlorosis","RockwoolMat","BumblebeeHive","HiveStand"};
    }
    [MenuItem("Tools/AgroPack/Add Plants to Vegetable Greenhouse v05")]
    public static void BuildVegetable(){Build(false);}
    [MenuItem("Tools/AgroPack/Add Plants to Berry Greenhouse v05")]
    public static void BuildBerry(){Build(true);}
    [MenuItem("Tools/AgroPack/Audit Vegetable Plants v05")]
    public static void AuditVeg(){SetZone(false);Audit();}
    [MenuItem("Tools/AgroPack/Audit Berry Plants v05")]
    public static void AuditBerry(){SetZone(true);Audit();}
    static void Build(bool berry)
    {
        SetZone(berry);
        if(GraphicsSettings.currentRenderPipeline==null || !GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal")){EditorUtility.DisplayDialog("AgroPack","Open a Unity URP project.","OK");return;}
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(!EditorUtility.DisplayDialog("AgroPack","Add or replace only the v05 plant group in "+ScenePath+"? Back up the scene first.","Build","Cancel"))return;
        try{
            AssetDatabase.Refresh();
            if(!File.Exists(ScenePath))throw new Exception("Build the greenhouse v04 first: "+ScenePath);
            foreach(var n in Names)if(!File.Exists(FBX(n)))throw new Exception("Missing FBX: "+FBX(n)+". Run Generate_Plants.py and merge All.");
            Directory.CreateDirectory(Zone+"/Materials");Directory.CreateDirectory(Zone+"/Prefabs");AssetDatabase.Refresh();
            var lib=JsonUtility.FromJson<Library>(File.ReadAllText(Zone+"/Textures/PlantsMaterialLibrary.json"));
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(shader==null)throw new Exception("URP/Lit not found");
            var mats=new Dictionary<string,Material>();foreach(var spec in lib.materials)mats.Add(spec.name,CreateMaterial(spec,shader));
            AssetDatabase.SaveAssets();
            foreach(var n in Names){Remap(n,mats);MakePrefab(n);}
            AssetDatabase.SaveAssets();AddPlants(berry);Audit();
            EditorUtility.DisplayDialog("AgroPack","v05.1 plants added. Inspect foliage, trough alignment and cut pivots.","OK");
        }catch(Exception e){Debug.LogException(e);EditorUtility.DisplayDialog("AgroPack",e.Message,"OK");}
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
        m.SetFloat("_ZWrite", transparent ? 0 : 1); m.SetFloat("_Cull", s.name.EndsWith("Leaf") || s.name == "Plant_Chlorosis" || s.name == "Plant_Petal" || s.name == "Plant_Stem" ? 0 : 2); m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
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
                if (name.StartsWith("TomatoPlant") && !mf.name.Contains("Plant_Stem")) continue;
                if (name == "StrawberryPlant" && !mf.name.Contains("Plant_Stem")) continue;
                var b=mf.sharedMesh.bounds;
                AddBox(mf.gameObject,b.center,b.size);
                if (name.StartsWith("TomatoPlant") || name == "StrawberryPlant") mf.GetComponent<BoxCollider>().isTrigger=true;
            }
            // Small trigger colliders on removable compound leaves (no solid wall of foliage).
            if(name.StartsWith("TomatoPlant")) foreach(var t in go.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("PIVOT_")))
            {
                var mf=t.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f=>f.name.Contains("Plant_TomatoLeaf") || f.name.Contains("Plant_Chlorosis"));
                if(mf==null || mf.sharedMesh==null) continue;
                var b=mf.sharedMesh.bounds; AddBox(mf.gameObject,b.center,b.size); mf.GetComponent<BoxCollider>().isTrigger=true;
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
    static void AddPlants(bool berry)
    {
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var building=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="01_Greenhouse");
        if(building==null || building.transform.childCount==0)throw new Exception("v04 greenhouse root not found. Build v04 first.");
        var origin=building.transform.GetChild(0).position;
        foreach(var g in scene.GetRootGameObjects().Where(g=>g.name=="03_Plants_v05").ToArray())UnityEngine.Object.DestroyImmediate(g);
        var group=new GameObject("03_Plants_v05");var rows=new GameObject("Growing_Rows");rows.transform.SetParent(group.transform,false);
        var rng=new System.Random(87);
        foreach(float x in new[]{-2.7f,-.9f,.9f,2.7f})
        {
            var row=new GameObject("Row_"+x.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture));row.transform.SetParent(rows.transform,false);
            foreach(float level in berry?new[]{.82f,1.48f}:new[]{.78f})
            for(int i=0;i<18;i++){
                float z=-4.25f+i*.5f;float y=level+.0175f;
                Vector3 p=origin+new Vector3(x,y,z);
                Place("RockwoolMat",p,row.transform,scene);
                string n=berry?"StrawberryPlant":(i==4 && x>0?"TomatoPlant_Chlorosis":"TomatoPlant");
                // Berry model fruit hangs along local X. Only 0/180 yaw keeps it clear of trough edges.
                float yaw=berry ? (i%2)*180f+(float)(rng.NextDouble()*10-5) : (float)rng.Next(0,360);
                var plant=Place(n,p+Vector3.up*.086f,row.transform,scene,yaw);
            }
        }
        if(!berry)foreach(float x in new[]{-3.1f,3.1f}){
            Vector3 p=origin+new Vector3(x,0,5.25f);Place("HiveStand",p,group.transform,scene);Place("BumblebeeHive",p+Vector3.up*1.0875f,group.transform,scene);
        }
        var display=new GameObject("Specimen_Display");display.transform.SetParent(group.transform,false);
        var floor=AssetDatabase.LoadAssetAtPath<Material>(MatPath("Display_Floor"));
        if(floor==null)throw new Exception("Missing v04 Display_Floor material");
        Block("Plant_Display_Pad",new Vector3(19,-.05f,0),new Vector3(6,.1f,9),floor,display.transform);
        if(berry){Place("RockwoolMat",new Vector3(18,.0f,0),display.transform,scene);Place("StrawberryPlant",new Vector3(18,.086f,0),display.transform,scene);}
        else{
            Place("RockwoolMat",new Vector3(18,0,1.8f),display.transform,scene);Place("TomatoPlant",new Vector3(18,.086f,1.8f),display.transform,scene);
            Place("RockwoolMat",new Vector3(20,0,1.8f),display.transform,scene);Place("TomatoPlant_Chlorosis",new Vector3(20,.086f,1.8f),display.transform,scene);
            Place("RockwoolMat",new Vector3(18,0,-1),display.transform,scene);Place("HiveStand",new Vector3(20,0,-1),display.transform,scene);Place("BumblebeeHive",new Vector3(20,1.0875f,-1),display.transform,scene);
        }
        EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Scene save failed.");
        Selection.activeGameObject=rows;if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.FrameSelected();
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
