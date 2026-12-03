// Unity 6 URP. Updates only the existing combined demo scene, not source zones.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AgroparkPresentationFix
{
    const string All = "Assets/All/";
    const string ScenePath = All + "Agropark_DemoScene.unity";
    const string Folder = All + "AgroparkSceneMaterials";
    const string Menu = "Tools/AgroPack/Polish Complete Agropark v101";

    [MenuItem(Menu)]
    public static void Polish()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Agropark", "Open " + ScenePath + " first.", "OK"); return;
        }
        var roots = scene.GetRootGameObjects();
        var site = roots.SingleOrDefault(r => r.name == "02_Site_Roads_and_Paths");
        var zones = roots.SingleOrDefault(r => r.name == "01_Agropark_Zones");
        var lights = roots.SingleOrDefault(r => r.name == "04_Lighting_and_Camera");
        if (site == null || zones == null || lights == null)
        { Debug.LogError("Agropark v1.0 scene hierarchy not found."); return; }
        var ground = site.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "Ground_Grass" || r.name == "Technical_Ground_Extension").ToArray();
        var grass = AssetDatabase.LoadAssetAtPath<Material>(All + "Exterior/Materials/Grass.mat");
        var veg = zones.transform.Find("VegetableGreenhouse");
        var berry = zones.transform.Find("BerryGreenhouse");
        var vegGlass = AssetDatabase.LoadAssetAtPath<Material>(All + "VegetableGreenhouse/Materials/Glass.mat");
        var berryGlass = AssetDatabase.LoadAssetAtPath<Material>(All + "BerryGreenhouse/Materials/Glass.mat");
        if (ground.Length == 0 || !grass || !veg || !berry || !vegGlass || !berryGlass)
        { Debug.LogError("Missing original grass, greenhouse groups or glass materials; nothing changed."); return; }
        if (!EditorUtility.DisplayDialog("Agropark v1.0.1", "Improve only this scene's terrain texture scale and greenhouse glass. Creates separate material assets. The current scene will be saved. Back up manual changes if needed.", "Apply", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(All.TrimEnd('/'), "AgroparkSceneMaterials");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Polish Agropark demo");
        try
        {
            foreach (var r in ground)
            {
                var m = Clone(grass, "Site_" + r.name);
                Vector3 size = r.bounds.size;
                var tiling = new Vector2(Mathf.Max(1f, size.x / 3f), Mathf.Max(1f, size.z / 3f));
                foreach (var property in new[]{"_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap"})
                    if (m.HasProperty(property)) m.SetTextureScale(property, tiling);
                EditorUtility.SetDirty(m);
                Undo.RecordObject(r, "Set site grass material"); r.sharedMaterial = m;
            }
            int replaced = Glass(veg, vegGlass, "Site_Vegetable_Glass") + Glass(berry, berryGlass, "Site_Berry_Glass");
            // Small adjustment only; keep all indoor sources and camera unchanged.
            var sun = lights.transform.Find("Sun");
            if (sun && sun.TryGetComponent<Light>(out var light)) { Undo.RecordObject(light, "Soften sun"); light.intensity = 1.15f; }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save scene.");
            Debug.Log($"Agropark presentation v1.0.1: {ground.Length} ground surfaces, {replaced} greenhouse glass material slots updated. Original prefabs and DemoScenes unchanged.");
            if (replaced == 0) Debug.LogWarning("No matching greenhouse glass slots found. Inspect glass manually.");
        }
        catch (Exception e) { Debug.LogException(e); }
        finally { Undo.CollapseUndoOperations(group); }
    }

    static Material Clone(Material original, string name)
    {
        string path = Folder + "/" + name + ".mat";
        var result = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!result)
        {
            result = new Material(original) { name = name };
            AssetDatabase.CreateAsset(result, path);
        }
        else
        {
            Undo.RecordObject(result, "Update site material");
            result.shader = original.shader;
            result.CopyPropertiesFromMaterial(original);
        }
        return result;
    }

    static int Glass(Transform root, Material original, string name)
    {
        var m = Clone(original, name);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .40f);
        if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
        // Keep the imported alpha, blend mode, textures and other URP settings.
        EditorUtility.SetDirty(m);
        int count = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] == original || mats[i] == m) { mats[i] = m; changed = true; count++; }
            if (changed) { Undo.RecordObject(r, "Set scene glass"); r.sharedMaterials = mats; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
        }
        return count;
    }
}
