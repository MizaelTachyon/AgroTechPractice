using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class AgroPackNPCBuilder
{
    const string Root = "Assets/All/NPC";
    [Serializable] class Manifest { public Character[] characters; }
    [Serializable] class Character { public string role; public bool humanoid; public float height; public int triangles; public MatSpec[] materials; }
    [Serializable] class MatSpec { public string name, albedo, normal, metalSmooth; public bool cutout; }
    static Manifest Read() { return JsonUtility.FromJson<Manifest>(File.ReadAllText(Root + "/NPCManifest.json")); }
    static void Folder(string path) { if (!AssetDatabase.IsValidFolder(path)) { var parent = Path.GetDirectoryName(path).Replace('\\','/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); } }
    static Texture2D TextureAt(string dir, string name, bool normal=false, bool linear=false) {
        if (string.IsNullOrEmpty(name)) return null;
        string path = dir + "/Textures/" + name;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) throw new Exception("Missing texture: " + path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        bool srgb = !normal && !linear;
        if (imp.textureType != type || imp.maxTextureSize != 1024 || imp.sRGBTexture != srgb || !imp.mipmapEnabled || imp.isReadable || imp.textureCompression != TextureImporterCompression.Compressed) {
            imp.textureType=type; imp.sRGBTexture=srgb; imp.maxTextureSize=1024; imp.mipmapEnabled=true; imp.isReadable=false;
            imp.textureCompression=TextureImporterCompression.Compressed; imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static Material MakeMat(string dir, MatSpec s, Shader shader) {
        var path = dir + "/Materials/" + s.name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat,path); }
        mat.shader=shader; mat.SetColor("_BaseColor",Color.white); mat.SetTexture("_BaseMap",TextureAt(dir,s.albedo));
        var normal=TextureAt(dir,s.normal,true); mat.SetTexture("_BumpMap",normal); mat.SetFloat("_BumpScale",1f);
        if(normal!=null) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
        var metal=TextureAt(dir,s.metalSmooth,false,true); mat.SetTexture("_MetallicGlossMap",metal);
        mat.SetFloat("_Metallic",0f); mat.SetFloat("_Smoothness",metal != null ? 1f : .25f); mat.SetFloat("_SmoothnessTextureChannel",0);
        if(metal!=null) mat.EnableKeyword("_METALLICSPECGLOSSMAP"); else mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_Surface",0); mat.SetFloat("_AlphaClip",s.cutout?1:0); mat.SetFloat("_Cutoff",.35f);
        if(s.cutout) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue=s.cutout?(int)RenderQueue.AlphaTest:(int)RenderQueue.Geometry;
        mat.SetOverrideTag("RenderType",s.cutout?"TransparentCutout":"Opaque");
        EditorUtility.SetDirty(mat); return mat;
    }
    [MenuItem("Tools/AgroPack/NPC/1. Build NPC Prefabs")]
    public static void Build() {
        if(!EditorUtility.DisplayDialog("AgroPack NPC", "Create/update materials and prefabs in Assets/All/NPC only? Existing NPC prefabs and materials of these five roles will be updated.","Build","Cancel"))return;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader==null){Debug.LogError("AgroPack NPC: URP/Lit not found.");return;}
        var manifest=Read(); int success=0;
        foreach(var c in manifest.characters) {
            try{BuildOne(c,shader);success++;}catch(Exception e){Debug.LogError("AgroPack NPC: "+c.role+" FAILED\n"+e);}
        }
        AssetDatabase.SaveAssets(); Debug.Log($"AgroPack NPC: built {success}/{manifest.characters.Length} prefabs. Inspect warnings and Avatar validity before using.");
    }
    static void BuildOne(Character c, Shader shader) {
        string dir=Root+"/"+c.role; string modelPath=dir+"/Models/"+c.role+".fbx";
        Folder(dir+"/Materials"); Folder(dir+"/Prefabs");
        var importer=AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if(importer==null)throw new Exception("Model importer not found: "+modelPath);
        importer.animationType=c.humanoid?ModelImporterAnimationType.Human:ModelImporterAnimationType.None;
        if(c.humanoid) importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation=false; importer.importBlendShapes=false; importer.importCameras=false; importer.importLights=false;
        importer.optimizeGameObjects=false; importer.isReadable=false; importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation=ModelImporterMaterialLocation.InPrefab;
        var lookup=new Dictionary<string,Material>();
        foreach(var s in c.materials){var mat=MakeMat(dir,s,shader); lookup.Add(s.name,mat); importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),s.name),mat);}
        importer.SaveAndReimport();
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if(model==null)throw new Exception("Failed to load FBX");
        var root=new GameObject("NPC_"+c.role);
        try {
            var visual=(GameObject)PrefabUtility.InstantiatePrefab(model);
            if(visual==null)throw new Exception("Failed to instantiate model");
            visual.transform.SetParent(root.transform,false);
            visual.name="Visual";
            var renderers=visual.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0)throw new Exception("No renderers");
            foreach(var r in renderers){
                // Fallback remapping in case an importer does not retain the external material remap.
                var arr=r.sharedMaterials;
                for(int i=0;i<arr.Length;i++){
                    if(arr[i]!=null && lookup.TryGetValue(arr[i].name,out var mapped))arr[i]=mapped;
                    if(arr[i]==null || arr[i].shader!=shader)Debug.LogWarning($"{c.role}: inspect material slot {r.name}/{i}");
                }
                r.sharedMaterials=arr;
                r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=true;
                if(r is SkinnedMeshRenderer sk){sk.updateWhenOffscreen=false;sk.quality=SkinQuality.Bone4;}
            }
            var b=BoundsOf(renderers); float h=b.size.y;
            if(h>.0001f){visual.transform.localScale*=c.height/h; b=BoundsOf(renderers);visual.transform.localPosition-=new Vector3(b.center.x,b.min.y,b.center.z);}
            else Debug.LogWarning(c.role+": invalid height, verify manually.");
            var animator=visual.GetComponentInChildren<Animator>(true);
            if(c.humanoid){
                if(animator==null || animator.avatar==null || !animator.avatar.isValid || !animator.avatar.isHuman)Debug.LogWarning(c.role+": Humanoid Avatar invalid; open FBX > Rig > Configure.");
                else {animator.applyRootMotion=false; animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;}
            }
            string prefab=dir+"/Prefabs/NPC_"+c.role+".prefab";
            if(PrefabUtility.SaveAsPrefabAsset(root,prefab)==null)throw new Exception("Save prefab failed");
            Debug.Log($"AgroPack NPC: {c.role}, source tris {c.triangles}, renderers {renderers.Length}, Humanoid={(animator!=null && animator.avatar!=null && animator.avatar.isValid && animator.avatar.isHuman)}");
        }finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    static Bounds BoundsOf(Renderer[] r){var b=r[0].bounds;foreach(var x in r)b.Encapsulate(x.bounds);return b;}
    [MenuItem("Tools/AgroPack/NPC/2. Build NPC Demo Scene")]
    public static void Demo(){
        var chars=Read().characters; var path=Root+"/DemoScene.unity";
        if(File.Exists(path)&&!EditorUtility.DisplayDialog("AgroPack NPC","Replace only the NPC DemoScene?","Replace","Cancel"))return;
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        for(int i=0;i<chars.Length;i++){
            var c=chars[i]; var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/"+c.role+"/Prefabs/NPC_"+c.role+".prefab");
            if(prefab==null){Debug.LogWarning("Build prefab first: "+c.role);continue;}
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene); go.transform.position=new Vector3((i-(chars.Length-1)*.5f)*1.5f,0,0);
        }
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Demo floor";floor.transform.localScale=new Vector3(9,.1f,5);floor.transform.position=new Vector3(0,-.05f,0);
        var shader=Shader.Find("Universal Render Pipeline/Lit");var floorPath=Root+"/DemoFloor.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(floorPath);
        if(mat==null&&shader!=null){mat=new Material(shader);mat.SetColor("_BaseColor",new Color(.25f,.28f,.31f));AssetDatabase.CreateAsset(mat,floorPath);} if(mat!=null)floor.GetComponent<Renderer>().sharedMaterial=mat;
        var light=new GameObject("Key light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;light.transform.rotation=Quaternion.Euler(40,-35,0);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.55f,.55f,.55f);
        var cam=new GameObject("Main Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.transform.position=new Vector3(0,2.1f,8.5f);cam.transform.LookAt(new Vector3(0,.95f,0));cam.orthographic=true;cam.orthographicSize=3.0f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.22f,.26f,.3f);
        EditorSceneManager.SaveScene(scene,path);AssetDatabase.SaveAssets();Debug.Log("AgroPack NPC demo saved: "+path+". No animation clips included yet.");
    }
    [MenuItem("Tools/AgroPack/NPC/3. Audit NPC Prefabs")]
    public static void Audit(){
        foreach(var c in Read().characters){var p=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/"+c.role+"/Prefabs/NPC_"+c.role+".prefab");if(p==null){Debug.LogWarning(c.role+": missing prefab");continue;}
            var a=p.GetComponentInChildren<Animator>(true); var r=p.GetComponentsInChildren<Renderer>(true); bool valid=a!=null&&a.avatar!=null&&a.avatar.isValid&&a.avatar.isHuman;
            Debug.Log($"{c.role}: renderers={r.Length}, material slots={r.Sum(x=>x.sharedMaterials.Length)}, Humanoid={valid}, source tris={c.triangles}, missing material slots={r.Sum(x=>x.sharedMaterials.Count(m=>m==null))}");
        }
    }
}
