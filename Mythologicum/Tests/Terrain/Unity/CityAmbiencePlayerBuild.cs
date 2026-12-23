using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
public static class CityAmbiencePlayerBuild
{
    public static void Build()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable project required");
        try {
            PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="CityAmbiencePlayer";PlayerSettings.runInBackground=true;
            EditorUserBuildSettings.standaloneBuildSubtarget=StandaloneBuildSubtarget.Player;
            string directory=Path.Combine(Directory.GetCurrentDirectory(),"CityPlayer");Directory.CreateDirectory(directory);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{"Assets/Mythologicum/Scenes/MainMenuScene.unity","Assets/Mythologicum/Scenes/GameScene.unity"},
                locationPathName=Path.Combine(directory,"CityPlayer.exe"),target=BuildTarget.StandaloneWindows64,options=BuildOptions.None
            });
            File.WriteAllText("CityPlayerBuildResults.txt",report.summary.result+": "+report.summary.totalErrors+" build errors.");
            EditorApplication.Exit(report.summary.result==BuildResult.Succeeded?0:1);
        }
        catch(Exception error){File.WriteAllText("CityPlayerBuildResults.txt",error.ToString());EditorApplication.Exit(1);}
    }
}
