using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Focused browser interaction and visual checks; disposable project and isolated saves only.</summary>
[InitializeOnLoad]
public static class SaveBrowserPolishValidation
{
    private const string Running = "SaveBrowserPolish.running";
    private static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    private static bool pending;
    private static double began;
    private static string runtimeError;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "SaveBrowserPolishResults.txt");

    static SaveBrowserPolishValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); pending = true; began = EditorApplication.timeSinceStartup;
            runtimeError = null; steps.Clear(); steps.Push(Run());
        };
        Application.logMessageReceived += (condition, trace, type) =>
        {
            if (pending && runtimeError == null && (type == LogType.Exception || type == LogType.Error))
                runtimeError = condition + "\n" + trace;
        };
        EditorApplication.update += Tick;
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/"))
            throw new InvalidOperationException("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "SceneTransitionValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (SceneTransition.IsLoading || UnityEngine.Object.FindFirstObjectByType<MainMenuPresentation>() == null)
            yield return null;
        GameSettings.ResetDefaults();
        yield return ArtDecoSaveBrowserChecks.Run();
    }
    private static void Tick()
    {
        if (!pending || !Application.isPlaying) return;
        try
        {
            if (runtimeError != null) throw new Exception(runtimeError);
            if (EditorApplication.timeSinceStartup - began > 180) throw new TimeoutException("Save browser checks timed out");
            for (int i = 0; i < 32; i++)
            {
                if (steps.Count == 0)
                {
                    pending = false;
                    File.WriteAllText(Result, "PASS: " + ArtDecoSaveBrowserChecks.Checks + " native save-browser interaction, caret and layout checks.");
                    EditorApplication.Exit(0); return;
                }
                var step = steps.Peek();
                if (!step.MoveNext()) { (steps.Pop() as IDisposable)?.Dispose(); continue; }
                if (step.Current is IEnumerator child) { steps.Push(child); continue; }
                return;
            }
        }
        catch (Exception error)
        {
            pending = false;
            while (steps.Count > 0) { try { (steps.Pop() as IDisposable)?.Dispose(); } catch { } }
            File.WriteAllText(Result, "FAIL after " + ArtDecoSaveBrowserChecks.Checks + ": " + error);
            Debug.LogException(error); EditorApplication.Exit(1);
        }
    }
}
