// Unity 6 URP, editor only. Changes only materials assigned in the combined demo.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AgroparkPresentationV102
{
    const string All = "Assets/All/";
    const string Folder = All + "AgroparkSceneMaterials";
    const string ScenePath = All + "Agropark_DemoScene.unity";
    const string Menu = "Tools/AgroPack/Polish Complete Agropark v102";

    [MenuItem(Menu)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded || scene.path != ScenePath)
        { EditorUtility.DisplayDialog("Agropark", "Open " + ScenePath + " first.", "OK"); return; }
        var roots = scene.GetRootGameObjects();
        var site = roots.SingleOrDefault(r => r.name == "02_Site_Roads_and_Paths");
        var zones = roots.SingleOrDefault(r => r.name == "01_Agropark_Zones");
        if (!site || !zones) { Debug.LogError("Combined scene hierarchy not found."); return; }
        var fertilizer = zones.transform.Find("FertilizerRoom");
        var lab = zones.transform.Find("AgroLaboratory");
        var grassOriginal = Original("Exterior", "Grass");
        var fertOriginal = Original("FertilizerRoom", "Sign_Fertilizer");
        var labOriginal = Original("AgroLaboratory", "Lab_Sign");
        var ground = site.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "Ground_Grass" || r.name == "Technical_Ground_Extension").ToArray();
        if (!fertilizer || !lab || !grassOriginal || !fertOriginal || !labOriginal || ground.Length == 0)
        { Debug.LogError("Missing groups or original materials. Nothing changed."); return; }
        string[] names = {"Site_Fertilizer_Sign", "Site_Laboratory_Sign", "Site_Grass_Variation"};
        if (names.Any(n => !AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(n)))) { Debug.LogError("Missing v102 textures. Extract the entire patch."); return; }
        if (!EditorUtility.DisplayDialog("Agropark v1.0.2", "Update only this scene's two signs and main grass. Original materials, prefabs and zone scenes remain unchanged. Back up the combined scene first if needed.", "Apply", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Polish Agropark v102");
        try
        {
            var fertTex = ImportTexture(names[0], true);
            var labTex = ImportTexture(names[1], true);
            var grassTex = ImportTexture(names[2], false);
            foreach(var r in ground)
            {
                var m = Clone(grassOriginal, "Site_v102_" + r.name);
                SetBase(m,grassTex);
                var size = r.bounds.size;
                var scale = new Vector2(Mathf.Max(1f, size.x/10f), Mathf.Max(1f,size.z/10f));
                foreach(var k in new[]{"_BaseMap","_MainTex","_BumpMap","_OcclusionMap","_MetallicGlossMap"})
                    if(m.HasProperty(k)){m.SetTextureScale(k,scale);m.SetTextureOffset(k,Vector2.zero);}
                Matte(m,.12f);
                EditorUtility.SetDirty(m);
                Undo.RecordObject(r,"Grass scene override"); r.sharedMaterial=m;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            int a=ApplySign(fertilizer,fertOriginal,fertTex,names[0]);
            int b=ApplySign(lab,labOriginal,labTex,names[1]);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save combined scene.");
            Debug.Log($"Agropark v102: ground {ground.Length}; fertilizer signs {a}; laboratory signs {b}. Source prefabs and zone scenes unchanged.");
            if(a==0 || b==0) Debug.LogWarning("A sign was not matched by its material. Inspect the Console and sign renderers.");
        }
        catch(Exception ex){Debug.LogException(ex);}
        finally{Undo.CollapseUndoOperations(undo);}
    }
    static Material Original(string zone,string name) => AssetDatabase.LoadAssetAtPath<Material>(All+zone+"/Materials/"+name+".mat");
    static string TexturePath(string name)=>Folder+"/Textures/"+name+".png";
    static Texture2D ImportTexture(string name,bool sign)
    {
        string path=TexturePath(name);
        var ti=AssetImporter.GetAtPath(path) as TextureImporter;
        if(!ti) throw new Exception("Texture importer not found: "+path);
        ti.npotScale=TextureImporterNPOTScale.None;
        ti.maxTextureSize=2048; ti.sRGBTexture=true; ti.mipmapEnabled=true;
        ti.textureCompression=sign?TextureImporterCompression.Uncompressed:TextureImporterCompression.CompressedHQ;
        ti.wrapMode=sign?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
        ti.filterMode=FilterMode.Trilinear;ti.anisoLevel=8;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static Material Clone(Material original,string name)
    {
        var path=Folder+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(original){name=name};AssetDatabase.CreateAsset(m,path);}
        else{Undo.RecordObject(m,"Update scene material");m.shader=original.shader;m.CopyPropertiesFromMaterial(original);}
        return m;
    }
    static void SetBase(Material m,Texture2D t)
    {
        foreach(var k in new[]{"_BaseMap","_MainTex"})if(m.HasProperty(k)){m.SetTexture(k,t);m.SetTextureScale(k,Vector2.one);m.SetTextureOffset(k,Vector2.zero);}
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
    }
    static void Matte(Material m,float smoothness)
    {
        if(m.HasProperty("_MetallicGlossMap"))m.SetTexture("_MetallicGlossMap",null);
        m.DisableKeyword("_METALLICSPECGLOSSMAP");
        if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",0f);
        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",smoothness);
        if(m.HasProperty("_SpecularHighlights"))m.SetFloat("_SpecularHighlights",0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
    }
    static int ApplySign(Transform root, Material original, Texture2D texture,string name)
    {
        var m=Clone(original,name);SetBase(m,texture);Matte(m,.23f);
        if(m.HasProperty("_BumpMap"))m.SetTexture("_BumpMap",null);m.DisableKeyword("_NORMALMAP");
        if(m.HasProperty("_OcclusionMap"))m.SetTexture("_OcclusionMap",null);m.DisableKeyword("_OCCLUSIONMAP");
        EditorUtility.SetDirty(m);int count=0;
        foreach(var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats=r.sharedMaterials;bool changed=false;
            for(int i=0;i<mats.Length;i++)if(mats[i]==original||mats[i]==m){mats[i]=m;changed=true;count++;}
            if(changed){Undo.RecordObject(r,"Scene sign material");r.sharedMaterials=mats;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
        }
        return count;
    }
}
