using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// One-click setup for the 3D version.
// Menu: Final Project > Set Up 3D Game
//   1. Switches the project from the 2D renderer to a 3D (Universal) renderer, so 3D lighting and shadows work
//   2. Creates two base materials in Resources (so the shaders are included in builds)
//   3. Creates Assets/Scenes/Campus3D.unity with the Campus3DGame object, adds it to Build Settings and opens it
// The first time the project opens with this script, it offers to do this automatically.
[InitializeOnLoad]
public static class Campus3DSetup
{
    const string ScenePath = "Assets/Scenes/Campus3D.unity";
    const string RendererPath = "Assets/Settings/Campus3D_Renderer.asset";
    const string PipelinePath = "Assets/Settings/Campus3D_URP.asset";
    const string MatFolder = "Assets/Resources/Campus3D";

    static Campus3DSetup()
    {
        EditorApplication.delayCall += OfferSetup;
    }

    static void OfferSetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (File.Exists(ScenePath)) return;
        if (SessionState.GetBool("Campus3D_Offered", false)) return;
        SessionState.SetBool("Campus3D_Offered", true);

        if (EditorUtility.DisplayDialog("3D Campus",
                "Set up the 3D version of the game now?\n\nThis switches the project to the 3D renderer and creates the scene Assets/Scenes/Campus3D.unity.\n\n(You can also do this later from the menu: Final Project > Set Up 3D Game)",
                "Set up now", "Later"))
            Setup();
    }

    [MenuItem("Final Project/Set Up 3D Game")]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        SetupPipeline();
        CreateMaterials();
        CreateScene();

        EditorUtility.DisplayDialog("3D Campus", "Done! The Campus3D scene is open. Press Play to start.", "OK");
    }

    [MenuItem("Final Project/Open 3D Scene")]
    public static void OpenScene()
    {
        if (!File.Exists(ScenePath)) { Setup(); return; }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(ScenePath);
    }

    static void SetupPipeline()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, RendererPath);

            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            pipeline.shadowDistance = 80f;
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
            AssetDatabase.SaveAssets();
        }

        GraphicsSettings.defaultRenderPipeline = pipeline;

        int current = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = pipeline;
        }
        QualitySettings.SetQualityLevel(current, false);
        AssetDatabase.SaveAssets();
    }

    static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Resources", "Campus3D");

        MakeMaterial(MatFolder + "/BaseLit.mat", "Universal Render Pipeline/Lit");
        MakeMaterial(MatFolder + "/BaseUnlit.mat", "Universal Render Pipeline/Unlit");
        AssetDatabase.SaveAssets();
    }

    static void MakeMaterial(string path, string shaderName)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogWarning("Shader not found: " + shaderName);
            return;
        }
        AssetDatabase.CreateAsset(new Material(shader), path);
    }

    static void CreateScene()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");

        if (!File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Campus3DGame").AddComponent<Campus3DGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        else
        {
            EditorSceneManager.OpenScene(ScenePath);
        }

        // put the 3D scene first in Build Settings
        var list = new List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(ScenePath, true));
        foreach (var s in EditorBuildSettings.scenes)
            if (s.path != ScenePath) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();
    }
}
