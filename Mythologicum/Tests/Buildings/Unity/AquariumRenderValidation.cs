using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
public static class AquariumRenderValidation
{
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "AquariumRenderValidation";
        SessionState.SetBool("AquariumRenderSmoke", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void Build()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        try {
            PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "AquariumRenderValidation";
            var folder = Path.Combine(Directory.GetCurrentDirectory(), "AquariumPlayer"); Directory.CreateDirectory(folder);
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Mythologicum/Scenes/MainMenuScene.unity", "Assets/Mythologicum/Scenes/GameScene.unity" },
                locationPathName = Path.Combine(folder, "AquariumPlayer.exe"), target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
            File.WriteAllText("AquariumPlayerBuildResults.txt", result.summary.result + ": " + result.summary.totalErrors + " build errors.");
            EditorApplication.Exit(result.summary.result == BuildResult.Succeeded ? 0 : 1);
        } catch (Exception error) { File.WriteAllText("AquariumPlayerBuildResults.txt", error.ToString()); EditorApplication.Exit(1); }
    }
}
