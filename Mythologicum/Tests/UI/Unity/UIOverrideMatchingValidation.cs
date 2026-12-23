using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Legacy matching equivalence and live designer editing; disposable Unity project only.</summary>
[InitializeOnLoad]
public static class UIOverrideMatchingValidation
{
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "UIOverrideMatchingResults.txt");
    static UIOverrideMatchingValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("UIOverrideMatching.running", false)) return;
            SessionState.SetBool("UIOverrideMatching.running", false);
            try { Run(); File.WriteAllText(Result, "PASS: " + checks + " legacy matching, precedence and live UI-edit checks."); EditorApplication.Exit(0); }
            catch (Exception error) { File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "UIOverrideMatchingValidation";
        checks = 0; if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("UIOverrideMatching.running", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool yes, string why) { checks++; if (!yes) throw new Exception(why); }
    private static string PathOf(Transform target)
    {
        var names = new List<string>(); for (var part = target; part != null; part = part.parent) names.Add(part.name);
        names.Reverse(); return string.Join("/", names);
    }
    private static bool Legacy(Transform target, string source, string screen, bool layout)
    {
        if (target == null || string.IsNullOrWhiteSpace(source)) return false;
        string wanted = layout ? source.Trim().Replace('\\', '/').Trim('/') : source.Trim().Trim('/');
        bool matches = wanted.IndexOf('/') < 0 ? string.Equals(target.name, wanted, layout ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
            : string.Equals(PathOf(target), wanted, layout ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
                || PathOf(target).EndsWith("/" + wanted, layout ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        if (!matches || string.IsNullOrWhiteSpace(screen)) return matches;
        string scope = layout ? screen : screen.Trim(); var comparison = layout ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(target.gameObject.scene.name, scope, comparison)) return true;
        for (var part = target; part != null; part = part.parent) if (string.Equals(part.name, scope, comparison)) return true;
        return false;
    }
    private static void Run()
    {
        var roots = new List<GameObject>(); var targets = new List<Transform>();
        var keys = new HashSet<string> { "", " ", "/", "Value", "value", "Panel/Value", "Panel//Value", "anel/Value", "Not a match" };
        foreach (var names in new[] {
            new[] { "Canvas", "Save browser", "Art Deco save browser layout", "Selected park panel", "Selected park statistics" },
            new[] { "Prefix", "Screen A", "Panel", "Value" }, new[] { "Prefix", "Screen B", "Panel", "Value" },
            new[] { "Prefix", "A/B", "Value" }, new[] { "Prefix", "A", "B/Value" },
            new[] { "Prefix", "A//B", "Value" }, new[] { "Prefix", "Äpfel", "漢字" }, new[] { "Prefix", "Panel ", "/Value" } })
        {
            Transform parent = null;
            foreach (var name in names)
            {
                var go = new GameObject(name); go.transform.SetParent(parent); if (parent == null) roots.Add(go);
                parent = go.transform; targets.Add(parent);
                var path = PathOf(parent); var pieces = path.Split('/'); keys.Add(name);
                for (int i = 0; i < pieces.Length; i++) keys.Add(string.Join("/", pieces.Skip(i)));
                keys.Add(" /" + path + "/ "); keys.Add(path.ToLowerInvariant()); keys.Add(path.Replace('/', '\\'));
            }
        }
        try
        {
            foreach (var target in targets)
                foreach (string key in keys)
                    foreach (string scope in new[] { "", "Screen A", "screen a", " Screen A ", target.gameObject.scene.name, "Missing" })
                    {
                        var rule = new UIElementLayoutOverride { elementNameOrPath = key, screenName = scope };
                        var text = new UITextOverride { elementNameOrPath = key, screenName = scope };
                        Check(rule.Matches(target) == Legacy(target, key, scope, true), "Layout mismatch: " + PathOf(target) + " / " + key + " / " + scope);
                        Check(text.Matches(target) == Legacy(target, key, scope, false), "Text mismatch: " + PathOf(target) + " / " + key + " / " + scope);
                    }
            LiveEdits();
        }
        finally { foreach (var root in roots) Object.Destroy(root); }
    }
    private static void LiveEdits()
    {
        var settings = UILayoutSettings.Current; var savedRules = settings.elementOverrides; var savedTheme = settings.activeTheme;
        var theme = Object.Instantiate(UITheme.Current);
        var root = new GameObject("Override probe", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        var target = new GameObject("Probe text", typeof(RectTransform), typeof(Text)); target.transform.SetParent(root.transform, false);
        var label = target.GetComponent<Text>(); label.font = UITheme.BodyFont; label.fontSize = 20; label.text = "Live edit";
        UIThemeElement.Mark(target, UIThemeRole.Text);
        var first = new UIElementLayoutOverride { elementNameOrPath = "Probe text", overridePosition = true, position = new Vector2(30, 40) };
        var last = new UIElementLayoutOverride { elementNameOrPath = "Override probe/Probe text", overridePosition = true, position = new Vector2(70, 80) };
        var text = new UITextOverride { elementNameOrPath = last.elementNameOrPath,
            appearance = new UITextAppearance { fontSize = 33, overrideColor = true, color = Color.cyan } };
        try
        {
            settings.activeTheme = theme; theme.textOverrides = new[] { text }; settings.elementOverrides = new[] { first, last };
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            UIThemeApplicator.ApplyAll(canvas);
            Check(settings.Element(target.transform) == last && ((RectTransform)target.transform).anchoredPosition == last.position,
                "The last matching layout exception applies through the real UI maintainer");
            Check(label.fontSize == 33, "The matching text exception applies through the real UI maintainer");
            last.enabled = false;
            Check(settings.Element(target.transform) == first, "Disabling a rule immediately reveals an earlier match");
            last.enabled = true; last.elementNameOrPath = "Missing";
            Check(settings.Element(target.transform) == first, "Changing a cached path invalidates it immediately");
            last.elementNameOrPath = "Override probe/Probe text"; last.position = new Vector2(90, 100);
            UIThemeApplicator.ApplyAll(canvas);
            Check(((RectTransform)target.transform).anchoredPosition == last.position, "Live edits to a matching rule retain their current geometry");
            text.elementNameOrPath = "Missing"; Check(theme.TextOverride(target.transform) == null, "Text path edits invalidate their normalization immediately");
            target.name = "Renamed"; Check(settings.Element(target.transform) == null, "Renaming a control invalidates matching without stale target caches");
            last.elementNameOrPath = text.elementNameOrPath = "Override probe/Renamed";
            Check(settings.Element(target.transform) == last && theme.TextOverride(target.transform) == text.appearance,
                "New names can be targeted immediately by both layout and typography");
            target.transform.SetParent(null); Check(settings.Element(target.transform) == null, "Reparenting cannot retain a stale hierarchy match");
            target.transform.SetParent(root.transform, false);
            text.appearance.fontSize = 27; UIThemeApplicator.ApplyAll(canvas);
            Check(label.fontSize == 27, "Changes inside an existing appearance remain live");
        }
        finally { settings.elementOverrides = savedRules; settings.activeTheme = savedTheme; Object.Destroy(target); Object.Destroy(root); Object.Destroy(theme); }
    }
}
