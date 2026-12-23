using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class WeatherVisualPlayerBuild
{
    public static void Build()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        try
        {
            PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "WeatherVisualPlayer";
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "WeatherPlayer"); Directory.CreateDirectory(folder);
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Mythologicum/Scenes/MainMenuScene.unity", "Assets/Mythologicum/Scenes/GameScene.unity" },
                locationPathName = Path.Combine(folder, "WeatherPlayer.exe"), target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            File.WriteAllText("WeatherPlayerBuildResults.txt", result.summary.result + ": " + result.summary.totalErrors + " build errors.");
            EditorApplication.Exit(result.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (Exception error) { File.WriteAllText("WeatherPlayerBuildResults.txt", error.ToString()); EditorApplication.Exit(1); }
    }
}
