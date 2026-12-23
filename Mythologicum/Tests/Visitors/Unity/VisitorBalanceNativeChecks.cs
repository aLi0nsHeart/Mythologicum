using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>Production rules/accounting, native arrival regression, then actual scene save/load.</summary>
public static class VisitorBalanceNativeChecks
{
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        try
        {
            EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
            VisitorModelChecks.Main();
            VisitorTypeChecks.Main();
            EconomyChecks.Main();
            BalanceChecks.Main();
            int arrivals = VisitorArrivalNativeChecks.RunChecks();
            File.WriteAllText("VisitorBalanceResults.txt", "PASS: visitor mood, type, economy and startup balance suites; " + arrivals + " native arrival regression assertions. Save/load checks follow.");
            VisitorTypeSaveValidation.Start();
        }
        catch (Exception e)
        { File.WriteAllText("VisitorBalanceResults.txt", "FAIL: " + e); EditorApplication.Exit(1); }
    }
}
