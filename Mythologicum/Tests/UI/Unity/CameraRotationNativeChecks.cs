using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

[InitializeOnLoad] public static class CameraRotationNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static readonly List<string> results = new List<string>();
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CameraRotationResults.txt");
    private static void Check(bool yes, string why) { if (!yes) throw new Exception(why); results.Add("PASS: " + why); }
    private static void ReloadBindings() => typeof(GameInput).GetField("bindings", Hidden).SetValue(null, null);
    private static void Frame(Keyboard keyboard, params Key[] keys)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        typeof(InputSystem).GetMethod("Update", Hidden, null, new[] { typeof(InputUpdateType) }, null).Invoke(null, new object[] { InputUpdateType.Dynamic });
        keyboard.MakeCurrent();
    }
    private static void UpdateCamera(IsometricCameraController camera) => typeof(IsometricCameraController).GetMethod("Update", Hidden).Invoke(camera, null);
    private static bool Turn(IsometricCameraController camera, Keyboard keyboard, Key key, int direction)
    {
        Frame(keyboard, key); float before = camera.SavedYaw; UpdateCamera(camera);
        return Mathf.DeltaAngle(before, camera.SavedYaw) * direction > .00001f;
    }
    static CameraRotationNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CameraRotation.running", false)) return;
            SessionState.SetBool("CameraRotation.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 180) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; results.Add("PASS: " + results.Count + " camera input and preference checks.");
                File.WriteAllLines(Result, results); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null; results.Add("FAIL: " + error);
                File.WriteAllLines(Result, results); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "CameraRotationValidation";
        if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("CameraRotation.running", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        var oldSettings = InputSystem.settings; var oldKeyboard = Keyboard.current; bool background = Application.runInBackground;
        var settings = Object.Instantiate(oldSettings);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings; Application.runInBackground = true;
        var keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
        var camera = new GameObject("Camera regression", typeof(Camera), typeof(IsometricCameraController)).GetComponent<IsometricCameraController>(); camera.enabled = false;
        var actions = (GameplayAction[])Enum.GetValues(typeof(GameplayAction));
        var original = actions.ToDictionary(a => a, a => PlayerPrefs.HasKey("Mythologicum.Controls." + a) ? (int?)PlayerPrefs.GetInt("Mythologicum.Controls." + a) : null);
        float sensitivity = GameSettings.RotationSensitivity;
        try {
            GameInput.ResetDefaults(); GameSettings.SetRotationSensitivity(1); yield return null;
            Check(Turn(camera, keyboard, Key.Q, -1) && Turn(camera, keyboard, Key.E, 1), "Fresh preferences rotate correctly in both directions");
            // These are accepted independently by the old loader, which makes both
            // rotation actions fire together and cancel each other on Q; E does nothing.
            PlayerPrefs.SetInt("Mythologicum.Controls.RotateLeft", (int)Key.Q);
            PlayerPrefs.SetInt("Mythologicum.Controls.RotateRight", (int)Key.Q); ReloadBindings();
            Check(Turn(camera, keyboard, Key.Q, -1) && Turn(camera, keyboard, GameInput.GetKey(GameplayAction.RotateRight), 1), "Duplicate persisted rotation bindings are repaired before they can cancel the rotation axis");
            Check(GameInput.GetKey(GameplayAction.RotateLeft) == Key.Q && GameInput.GetKey(GameplayAction.RotateRight) == Key.E,
                "A broken Q/Q pair recovers to Q/E without resetting movement controls");
            ReloadBindings(); Check(GameInput.GetKey(GameplayAction.RotateRight) == Key.E, "The repaired binding survives restarting the control loader");
            GameInput.ResetDefaults();
            PlayerPrefs.SetInt("Mythologicum.Controls.Buildings", (int)Key.E);
            PlayerPrefs.SetInt("Mythologicum.Controls.RotateLeft", (int)Key.F8);
            PlayerPrefs.SetInt("Mythologicum.Controls.RotateRight", (int)Key.F9); ReloadBindings();
            Check(GameInput.GetKey(GameplayAction.Buildings) == Key.E && Turn(camera, keyboard, Key.F8, -1) && Turn(camera, keyboard, Key.F9, 1), "Valid customized shortcuts are preserved and drive actual camera rotation");
            GameInput.ResetDefaults();
            PlayerPrefs.SetInt("Mythologicum.Controls.Buildings", (int)Key.Q); ReloadBindings();
            Check(GameInput.GetKey(GameplayAction.Buildings) == Key.Q && GameInput.GetKey(GameplayAction.RotateLeft) != Key.Q,
                "Explicit custom shortcuts take priority over conflicting unconfigured defaults");
            var bindings = actions.Select(GameInput.GetKey).ToArray();
            Check(GameInput.ValidateBindings(bindings, out _), "The complete migrated shortcut map is unique and valid");
            GameInput.ResetDefaults();
            PlayerPrefs.SetInt("Mythologicum.Controls.RotateLeft", (int)Key.LeftCtrl);
            PlayerPrefs.SetInt("Mythologicum.Controls.RotateRight", int.MaxValue); ReloadBindings();
            Check(Turn(camera, keyboard, Key.Q, -1) && Turn(camera, keyboard, Key.E, 1), "Invalid saved modifier and unknown key values recover to working rotation defaults");
            camera.RestorePose(Vector3.zero, 67108864f, 18);
            Check(camera.SavedYaw >= 0 && camera.SavedYaw < 360 && Turn(camera, keyboard, Key.Q, -1), "Very large saved headings cannot swallow small rotation steps through float precision loss");
            Frame(keyboard, Key.Q, Key.E); float yaw = camera.SavedYaw; UpdateCamera(camera);
            Check(Mathf.Abs(Mathf.DeltaAngle(yaw, camera.SavedYaw)) < .00001f, "Deliberately holding both rotation keys still cancels rotation");
            Frame(keyboard, Key.Q, Key.LeftCtrl); yaw = camera.SavedYaw; UpdateCamera(camera);
            Check(Mathf.Abs(Mathf.DeltaAngle(yaw, camera.SavedYaw)) < .00001f, "Command modifiers continue to suppress gameplay shortcuts");
            GameInput.BeginCapture(GameplayAction.Buildings, (_, __) => { });
            Check(!GameInput.Held(GameplayAction.RotateLeft), "Key capture continues to block camera controls"); GameInput.CancelCapture();
        } finally {
            GameInput.CancelCapture();
            foreach (var item in original) {
                string key = "Mythologicum.Controls." + item.Key;
                if (item.Value.HasValue) PlayerPrefs.SetInt(key, item.Value.Value); else PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save(); ReloadBindings(); GameSettings.SetRotationSensitivity(sensitivity); GameSettings.Save();
            InputSystem.RemoveDevice(keyboard); if (oldKeyboard != null && oldKeyboard.added) oldKeyboard.MakeCurrent();
            InputSystem.settings = oldSettings; Application.runInBackground = background;
            Object.Destroy(camera.gameObject); Object.Destroy(settings);
        }
    }
}
