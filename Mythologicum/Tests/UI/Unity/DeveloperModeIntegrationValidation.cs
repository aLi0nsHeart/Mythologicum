using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Run in the disposable validation project only. Exercises production pause, money and disk/scene restoration.</summary>
[InitializeOnLoad]
public static class DeveloperModeIntegrationValidation
{
    private const string Running = "DeveloperModeIntegrationValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double started;
    private static int checks;
    private static string slot;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "DeveloperModeIntegrationValidationResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static void Check(bool value, string why)
    { if (!value) throw new Exception(why); checks++; Debug.Log("DEVELOPER MODE PASS: " + why); }
    private static bool Near(float first, float second) => Mathf.Abs(first - second) < .001f;
    private static Button ModeButton(BuildModeController park)
    {
        var pause = park.GetComponent<GameSaveMenu>();
        return Field<GameObject>(pause, "overlay").GetComponentsInChildren<Button>(true).Single(button => button.name == "Developer Mode");
    }
    private static void OpenPause()
    { if (!GameSaveMenu.IsOpen) GameSaveMenu.TogglePause(); }

    static DeveloperModeIntegrationValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); started = EditorApplication.timeSinceStartup; checks = 0; steps = Run();
        };
        EditorApplication.update += Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "DeveloperModeIntegrationValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - started > 240)
                throw new Exception("Developer-mode validation failed scene preparation or timed out.");
            if (steps.MoveNext()) return;
            steps = null; Cleanup();
            File.WriteAllText(Result, "PASS: " + checks + " Editor pause toggle, no-scroll layout, money, hidden player controls and production disk/scene continuity checks.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null;
            try { Cleanup(); } catch (Exception cleanup) { Debug.LogException(cleanup); }
            File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error);
            Debug.LogException(error); EditorApplication.Exit(1);
        }
    }

    private static void ValidatePause(BuildModeController park)
    {
        OpenPause();
        Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "the developer control uses the real paused game menu");
        var overlay = Field<GameObject>(park.GetComponent<GameSaveMenu>(), "overlay");
        Check(overlay.GetComponentsInChildren<ScrollRect>(true).Length == 0, "the pause menu contains no scrolling text or controls");
        var presentation = overlay.GetComponent<PauseMenuPresentation>();
        Check(presentation != null && presentation.Artwork.sprite != null, "pause uses the shared Art Deco artwork");
        var body = presentation.LayoutRoot; var buttons = presentation.MenuButtons.Where(item => item.gameObject.activeInHierarchy).ToArray();
        Check(buttons.Length == 7 && buttons.Any(item => item.name == "Developer Mode"), "the Editor pause menu has its seven visible actions");
        var corners = new Vector3[4];
        foreach (var button in buttons)
        {
            ((RectTransform)button.transform).GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                Vector2 local = body.InverseTransformPoint(corner);
                Check(local.x >= body.rect.xMin - .5f && local.x <= body.rect.xMax + .5f
                    && local.y >= body.rect.yMin - .5f && local.y <= body.rect.yMax + .5f,
                    "the pause action stays within its non-scrolling frame: " + button.name);
            }
        }
        var ordered = buttons.Select(item => (RectTransform)item.transform).OrderByDescending(item => item.anchoredPosition.y).ToArray();
        for (int i = 1; i < ordered.Length; i++)
            Check(ordered[i - 1].anchoredPosition.y - ordered[i - 1].rect.height * .5f
                >= ordered[i].anchoredPosition.y + ordered[i].rect.height * .5f - .5f,
                "adjacent pause actions do not overlap");
        var management = Field<ParkManagementPresentation>(park, "parkManagement");
        var managementRoot = Field<GameObject>(management, "root");
        Check(managementRoot.GetComponentsInChildren<Button>(true).All(item => item.name != "Park funds mode"),
            "the player-facing management pages no longer offer an infinite-funds button");
    }

    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Check(DeveloperMode.Available && !DeveloperMode.Enabled, "Editor Play mode begins with developer mode available but disabled");
        Check(SceneTransition.GameplayCanvas.GetComponentsInChildren<Button>(true).All(item => item.name != "Developer Mode"),
            "the developer control is absent from the main menu");
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 50, depth = 50, seed = 113355, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        Check(Application.companyName == "MythologicumValidation" && Application.productName == "DeveloperModeIntegrationValidation"
            && ParkSaveStore.SavePath.Contains("DeveloperModeIntegrationValidation"), "the fixture owns isolated settings and save files");
        Check(!park.Economy.UnlimitedFunds, "a normal park starts with ordinary funds while developer mode is off");
        ValidatePause(park);
        var button = ModeButton(park); string disabledCaption = button.GetComponentInChildren<Text>().text;
        float balance = park.Economy.Balance;
        button.onClick.Invoke();
        Check(DeveloperMode.Enabled && park.Economy.UnlimitedFunds, "the real pause button enables developer mode and infinite money together");
        Check(GameSaveMenu.IsOpen && Time.timeScale == 0 && Near(balance, park.Economy.Balance), "enabling mode keeps the park paused and does not replace its bank balance");
        string enabledCaption = button.GetComponentInChildren<Text>().text;
        Check(!string.IsNullOrWhiteSpace(enabledCaption) && enabledCaption != disabledCaption
            && !enabledCaption.Contains("{0}") && !enabledCaption.StartsWith("ui.", StringComparison.Ordinal),
            "the button displays a localized state change rather than an ID or placeholder");
        Check(park.Economy.TrySpend(42) && Near(balance, park.Economy.Balance), "infinite money covers purchases without draining the real bank balance");
        button.onClick.Invoke();
        Check(!DeveloperMode.Enabled && !park.Economy.UnlimitedFunds && Near(balance, park.Economy.Balance), "turning developer mode off restores ordinary spending without resetting funds");
        Check(!park.Economy.CanAfford(balance + 1) && park.Economy.TrySpend(5) && Near(balance - 5, park.Economy.Balance),
            "ordinary affordability and charges resume after developer mode is disabled");
        button.onClick.Invoke();
        var saved = park.CapturePark(); park.ValidateSave(saved); float savedBalance = saved.balance;
        slot = ParkSaveStore.NewManualSlotId(); ParkSaveStore.WriteSlot(saved, slot, "Developer mode validation");
        ParkSaveStore.Pending = ParkSaveStore.ReadSlot(slot);
        Check(SceneTransition.Load("GameScene"), "the real disk slot can be loaded through production scene navigation"); yield return null;
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; OpenPause();
        Check(DeveloperMode.Enabled && park.Economy.UnlimitedFunds && Near(savedBalance, park.Economy.Balance),
            "the active Editor session keeps developer mode across a real scene load without changing saved funds");
        ValidatePause(park); ModeButton(park).onClick.Invoke();
        Check(!DeveloperMode.Enabled && !park.Economy.UnlimitedFunds, "the newly loaded park subscribes to the same live mode switch");
        var legacy = park.CapturePark(); legacy.unlimited = true; park.ValidateSave(legacy);
        ParkSaveStore.WriteSlot(legacy, slot, "Developer legacy funds validation");
        ParkSaveStore.Pending = ParkSaveStore.ReadSlot(slot);
        Check(SceneTransition.Load("GameScene"), "an older saved infinite-funds flag is loaded through the real save path"); yield return null;
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; OpenPause();
        Check(!DeveloperMode.Enabled && !park.Economy.UnlimitedFunds && Near(savedBalance, park.Economy.Balance),
            "a saved unlimited flag cannot silently enable developer mode or infinite money");
        ModeButton(park).onClick.Invoke();
        Check(DeveloperMode.Enabled && park.Economy.UnlimitedFunds, "the real control remains functional after loading a legacy funds flag");
        ModeButton(park).onClick.Invoke();
        Check(!DeveloperMode.Enabled && !park.Economy.UnlimitedFunds && GameSaveMenu.IsOpen && Time.timeScale == 0,
            "the fixture finishes with a paused, ordinary-funded park");
    }

    private static void Cleanup()
    {
        if (slot == null) return;
        string directory = Path.GetFullPath(Path.GetDirectoryName(ParkSaveStore.SavePath));
        string path = Path.GetFullPath(SaveSlotPaths.Resolve(directory, slot));
        if (!SaveSlotPaths.IsManual(slot) || !path.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Developer-mode validation cleanup escaped its owned manual slot.");
        foreach (string suffix in new[] { "", ".bak", ".tmp" }) if (File.Exists(path + suffix)) File.Delete(path + suffix);
        slot = null;
    }
}
