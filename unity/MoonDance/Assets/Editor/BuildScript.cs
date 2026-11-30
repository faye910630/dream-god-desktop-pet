using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 月下舞步一鍵建置：建立只有 MoonDance 物件的場景，輸出到 unity/Build/MoonDance/MoonDance.exe。
/// 批次模式：Unity.exe -batchmode -quit -projectPath unity/MoonDance -executeMethod BuildScript.Build
/// </summary>
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("MoonDance/Build Windows")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("MoonDance").AddComponent<MoonDance>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.companyName = "DreamGod";
        PlayerSettings.productName = "月下舞步";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = MoonDance.W * MoonDance.Zoom;
        PlayerSettings.defaultScreenHeight = MoonDance.H * MoonDance.Zoom;
        PlayerSettings.resizableWindow = false;
        PlayerSettings.runInBackground = true;
        PlayerSettings.SplashScreen.show = false;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Pixel/icon.png");
        if (icon != null)
        {
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
            var icons = new Texture2D[sizes.Length];
            for (int i = 0; i < icons.Length; i++) icons[i] = icon;
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Any);
        }
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.GetFullPath("../Build/MoonDance/MoonDance.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("MOONDANCE BUILD RESULT: " + report.summary.result + " -> " + opts.locationPathName);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
