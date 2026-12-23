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
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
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
    private static void CheckTilt(IsometricCameraController camera, Keyboard keyboard)
    {
        const float initial = 35.264f;
        bool At(float angle) => Mathf.Abs(camera.SavedTilt - angle) < .001f;
        void Press(Key key) { Frame(keyboard, key); UpdateCamera(camera); }
        camera.RestorePose(Vector3.zero, 90, 12, 72);
        Check(At(72) && Mathf.Abs(camera.transform.eulerAngles.x - 72) < .001f, "Restored tilt reaches the actual camera");
        camera.RestorePose(Vector3.zero, 90, 12, 10); Check(At(15), "Shallow saved tilt clamps to 15 degrees");
        camera.RestorePose(Vector3.zero, 90, 12, 90); Check(At(80), "Steep saved tilt clamps to 80 degrees");
        var legacy = JsonUtility.FromJson<ParkSaveData>("{\"yaw\":90,\"zoom\":12}");
        foreach (float missing in new[] { legacy.tilt, float.NaN }) {
            camera.RestorePose(Vector3.zero, 90, 12, 60);
            camera.RestorePose(Vector3.zero, 90, 12, missing);
            Check(At(initial), "Missing or invalid tilt restores the default (" + missing + ")");
        }
        camera.RestorePose(Vector3.zero, 90, 12, 60); camera.RestorePose(Vector3.zero, 90, 12);
        Check(At(initial), "Legacy pose restoration resets a previously changed tilt");
        Press(Key.PageUp); float steep = camera.SavedTilt;
        Press(Key.PageDown);
        Check(steep > initial && camera.SavedTilt < steep, "Page Up steepens the view and Page Down flattens it");
        camera.RestorePose(Vector3.zero, 90, 12, 60); Press(Key.Home);
        Check(At(initial) && camera.SavedYaw == 90 && camera.SavedZoom == 12, "Home resets tilt without changing heading or zoom");
        Check(GameInput.TrySetKey(GameplayAction.TiltSteeper, Key.F8, out _)
            && GameInput.TrySetKey(GameplayAction.TiltFlatter, Key.F9, out _)
            && GameInput.TrySetKey(GameplayAction.ResetTilt, Key.F10, out _), "All tilt shortcuts can be reassigned");
        ReloadBindings(); Press(Key.PageUp); Check(At(initial), "Rebinding frees the old tilt shortcut");
        Press(Key.F8); steep = camera.SavedTilt; Press(Key.F9);
        Check(steep > initial && camera.SavedTilt < steep, "Reloaded tilt shortcuts drive the camera");
        camera.RestorePose(Vector3.zero, 90, 12, 60); Press(Key.F10);
        Check(At(initial), "Reloaded reset shortcut works"); GameInput.ResetDefaults();
    }
    private static void MouseFrame(IsometricCameraController camera, Keyboard keyboard, Mouse mouse,
        Vector2 position, MouseButton? button, Key[] keys, float wheel = 0)
    {
        var state = new MouseState { position = position, delta = position - mouse.position.ReadValue(), scroll = Vector2.up * wheel };
        if (button.HasValue) state = state.WithButton(button.Value);
        InputSystem.QueueStateEvent(mouse, state);
        Frame(keyboard, keys); mouse.MakeCurrent();
        EventSystem.current.currentInputModule.Process();
        UpdateCamera(camera);
    }
    private static void CheckDrags(IsometricCameraController camera, Keyboard keyboard, Mouse mouse)
    {
        var view = camera.GetComponent<Camera>();
        Vector2 start = view.pixelRect.center, end = start + new Vector2(32, 16);
        void Pointer(Vector2 position, MouseButton? button = null, params Key[] keys)
            => MouseFrame(camera, keyboard, mouse, position, button, keys);
        void Reset() => camera.RestorePose(Vector3.zero, 45, 18, 45);
        bool AtStart() => camera.SavedFocus == Vector3.zero && camera.SavedYaw == 45 && camera.SavedTilt == 45 && camera.SavedZoom == 18;
        Reset(); Pointer(end); Pointer(start, MouseButton.Middle);
        Check(AtStart(), "Pointer travel before a middle press does not move the camera");
        Pointer(end, MouseButton.Middle);
        float yaw = camera.SavedYaw, tilt = camera.SavedTilt;
        Check(yaw != 45 && tilt > 45 && camera.SavedFocus == Vector3.zero && camera.SavedZoom == 18,
            "Diagonal middle drag orbits and steepens the camera around its focus");
        Pointer(end); Pointer(start);
        Check(camera.SavedYaw == yaw && camera.SavedTilt == tilt, "Orbit stops on release without drift");
        GameSettings.SetRotationSensitivity(.5f); Reset(); Pointer(start, MouseButton.Middle); Pointer(end, MouseButton.Middle);
        Check(Mathf.Abs(Mathf.DeltaAngle(45, camera.SavedYaw) * 2 - Mathf.DeltaAngle(45, yaw)) < .001f
            && Mathf.Abs((camera.SavedTilt - 45) * 2 - (tilt - 45)) < .001f, "Rotation sensitivity scales both mouse axes");
        Pointer(end); GameSettings.SetRotationSensitivity(1);

        Reset(); Pointer(start, MouseButton.Right);
        Check(AtStart(), "A right press alone does not move the camera");
        Pointer(start + Vector2.one, MouseButton.Right);
        Check(AtStart(), "A slight hand movement on a right click does not pan");
        Pointer(end, MouseButton.Right);
        Vector3 panned = camera.SavedFocus;
        Check(panned != Vector3.zero && Vector2.Distance(view.WorldToScreenPoint(Vector3.zero), end) < .5f
            && camera.SavedYaw == 45 && camera.SavedTilt == 45, "Right drag keeps the grabbed ground point under the cursor");
        Pointer(end); Pointer(start);
        Check(camera.SavedFocus == panned, "Pan stops on release without drift");
        camera.RestorePose(Vector3.zero, 45, 18, 15);
        Vector2 horizon = new Vector2(start.x, view.pixelHeight * .74f);
        Pointer(horizon, MouseButton.Right); Pointer(horizon + Vector2.up * 10, MouseButton.Right);
        Check(camera.SavedFocus.magnitude > 0 && camera.SavedFocus.magnitude <= 10 * 36f / view.pixelHeight * 5,
            "Dragging towards the horizon at minimum tilt keeps the pan bounded");
        Pointer(start);
        var subject = new GameObject("Camera follow target");
        try {
            Reset(); camera.Follow(subject.transform, new Bounds(Vector3.zero, Vector3.one));
            Pointer(start, MouseButton.Middle); Pointer(end, MouseButton.Middle); Pointer(end);
            Check(camera.IsFollowing && camera.SavedYaw != 45 && camera.SavedTilt > 45, "Orbit and tilt retain the followed subject");
            yaw = camera.SavedYaw; tilt = camera.SavedTilt;
            Pointer(start, MouseButton.Middle, Key.LeftShift); Pointer(end, MouseButton.Middle, Key.LeftShift); Pointer(end);
            Check(!camera.IsFollowing && camera.SavedFocus != Vector3.zero && camera.SavedYaw == yaw && camera.SavedTilt == tilt,
                "Shift and middle drag pan away from the followed subject without rotating");
        } finally { Object.Destroy(subject); }

        Vector2 panelStart = new Vector2(start.x * .25f, start.y), panelEnd = panelStart + Vector2.up * 16;
        Reset(); Pointer(panelStart);
        Check(EventSystem.current.IsPointerOverGameObject(), "The synthetic mouse is over a real UI panel");
        MouseFrame(camera, keyboard, mouse, panelStart, null, Array.Empty<Key>(), 1);
        Check(AtStart(), "Scrolling over a panel leaves the camera still");
        Pointer(panelStart, MouseButton.Middle); Pointer(panelEnd, MouseButton.Middle); Pointer(start, MouseButton.Middle); Pointer(start);
        Pointer(panelStart, MouseButton.Right); Pointer(panelEnd, MouseButton.Right); Pointer(panelEnd);
        Check(AtStart(), "Mouse drags over UI leave the camera still");
        Pointer(start);
        Check(!EventSystem.current.IsPointerOverGameObject(), "The pointer is back over the scene for the blocked-input test");
        GameInput.BeginCapture(GameplayAction.Buildings, (_, __) => { });
        Pointer(start, MouseButton.Middle); Pointer(end, MouseButton.Middle, Key.PageUp); Pointer(end);
        Pointer(start, MouseButton.Right); Pointer(end, MouseButton.Right); Pointer(end);
        Check(AtStart(), "Shortcut capture blocks orbit, tilt and pan");
        Frame(keyboard, Key.Q);
        Check(!GameInput.Held(GameplayAction.RotateLeft), "Key capture continues to block camera controls"); GameInput.CancelCapture();
    }
    private static void CheckConstruction(BuildModeController park, Keyboard keyboard, Mouse mouse)
    {
        var camera = park.GetComponent<IsometricCameraController>();
        var lateUpdate = typeof(BuildModeController).GetMethod("LateUpdate", Hidden);
        var tool = typeof(BuildModeController).GetField("tool", Hidden);
        Vector2 start = camera.GetComponent<Camera>().pixelRect.center, end = start + new Vector2(42, 20);
        void Pointer(Vector2 position, MouseButton? button = null, params Key[] keys)
        {
            MouseFrame(camera, keyboard, mouse, position, button, keys);
            lateUpdate.Invoke(park, null);
        }
        Time.timeScale = 0;
        Pointer(start);
        Check(tool.GetValue(park).ToString() == "Building", "A new park starts with the entrance tool active");
        var focus = camera.SavedFocus; float yaw = camera.SavedYaw, tilt = camera.SavedTilt;
        Pointer(start, MouseButton.Middle, Key.LeftShift); Pointer(end, MouseButton.Middle); Pointer(end);
        Check(camera.SavedFocus != focus && camera.SavedYaw == yaw && camera.SavedTilt == tilt
            && tool.GetValue(park).ToString() == "Building", "Shift-pan keeps the tool and stays a pan after Shift is released");
        Pointer(start, MouseButton.Middle); Pointer(end, MouseButton.Middle); Pointer(end);
        Check(camera.SavedYaw != yaw && camera.SavedTilt != tilt && tool.GetValue(park).ToString() == "Building",
            "Turning and tilting work during construction with simulation time paused");
        focus = camera.SavedFocus;
        Pointer(start, MouseButton.Right);
        Check(camera.SavedFocus == focus && tool.GetValue(park).ToString() == "None", "Right press cancels placement immediately without moving");
        Pointer(end, MouseButton.Right); Pointer(end);
        Check(camera.SavedFocus != focus && park.UndoCount == 0, "Continuing the right drag pans without building anything");

        void Wheel(float delta, params Key[] keys)
        {
            MouseFrame(camera, keyboard, mouse, start, null, keys, delta);
            lateUpdate.Invoke(park, null);
        }
        var selectBrush = typeof(BuildModeController).GetMethod("SelectTerrainBrush", Hidden);
        var brush = (TerrainEditingPresentation)typeof(BuildModeController).GetField("terrainEditing", Hidden).GetValue(park);
        selectBrush.Invoke(park, new object[] { TerrainBrushMode.Raise });
        float zoom = camera.SavedZoom;
        Wheel(1);
        Check(brush.Radius == 3 && camera.SavedZoom == zoom, "The wheel resizes a paused terrain brush without zooming");
        var cursor = (LineRenderer)typeof(BuildModeController).GetField("terrainCursor", Hidden).GetValue(park);
        var diameter = cursor.GetPosition(0) - cursor.GetPosition(cursor.positionCount / 2);
        Check(cursor.gameObject.activeInHierarchy && Mathf.Abs(new Vector2(diameter.x, diameter.z).magnitude - 6) < .01f,
            "The terrain preview reflects the new world-space radius on the same frame");
        selectBrush.Invoke(park, new object[] { TerrainBrushMode.Dirt });
        Wheel(-1);
        Check(brush.Radius == 2 && camera.SavedZoom == zoom, "Painting and sculpting share the same radius");
        Wheel(-1); Wheel(-1);
        Check(brush.Radius == 1 && camera.SavedZoom == zoom, "Scrolling at the lower brush limit never spills into zoom");
        Wheel(1, Key.LeftShift);
        Check(brush.Radius == 1 && camera.SavedZoom < zoom && park.UndoCount == 0,
            "Shift and wheel zoom without resizing or adding an undo action");
        Pointer(start, MouseButton.Right); Pointer(start);
        zoom = camera.SavedZoom;
        Wheel(-1);
        Check(brush.Radius == 1 && camera.SavedZoom > zoom, "Ordinary zoom returns when the brush is cancelled");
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
        var oldSettings = InputSystem.settings; var oldKeyboard = Keyboard.current; var oldMouse = Mouse.current; bool background = Application.runInBackground;
        var settings = Object.Instantiate(oldSettings);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings; Application.runInBackground = true;
        var keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
        var mouse = InputSystem.AddDevice<Mouse>(); mouse.MakeCurrent();
        var events = EventSystem.current == null ? new GameObject("Camera input", typeof(EventSystem), typeof(InputSystemUIInputModule)) : null;
        var overlay = new GameObject("Camera pointer guard", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        overlay.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var panel = (RectTransform)new GameObject("Panel", typeof(RectTransform), typeof(Image)).transform;
        panel.SetParent(overlay.transform, false); panel.anchorMin = Vector2.zero; panel.anchorMax = new Vector2(.25f, 1);
        panel.offsetMin = panel.offsetMax = Vector2.zero; Canvas.ForceUpdateCanvases();
        var camera = new GameObject("Camera regression", typeof(Camera), typeof(IsometricCameraController)).GetComponent<IsometricCameraController>(); camera.enabled = false;
        var actions = (GameplayAction[])Enum.GetValues(typeof(GameplayAction));
        var original = actions.ToDictionary(a => a, a => PlayerPrefs.HasKey("Mythologicum.Controls." + a) ? (int?)PlayerPrefs.GetInt("Mythologicum.Controls." + a) : null);
        float sensitivity = GameSettings.RotationSensitivity, moveSensitivity = GameSettings.MoveSensitivity;
        try {
            GameInput.ResetDefaults(); GameSettings.SetRotationSensitivity(1); GameSettings.SetMoveSensitivity(1); yield return null;
            while (EventSystem.current?.currentInputModule == null) yield return null;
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
            CheckTilt(camera, keyboard);
            CheckDrags(camera, keyboard, mouse);
            Frame(keyboard);
            NewGameSetup.Pending = new MapGenerationOptions { width = 50, depth = 50, seed = 120326, relief = 0, forestDensity = 0, featureSize = 28 };
            UnityEngine.SceneManagement.SceneManager.LoadScene("GameScene");
            while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
            CheckConstruction(Object.FindFirstObjectByType<BuildModeController>(), keyboard, mouse);
        } finally {
            GameInput.CancelCapture();
            foreach (var item in original) {
                string key = "Mythologicum.Controls." + item.Key;
                if (item.Value.HasValue) PlayerPrefs.SetInt(key, item.Value.Value); else PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save(); ReloadBindings(); GameSettings.SetRotationSensitivity(sensitivity); GameSettings.SetMoveSensitivity(moveSensitivity); GameSettings.Save();
            Object.Destroy(overlay);
            if (events != null) Object.Destroy(events);
            InputSystem.RemoveDevice(mouse); if (oldMouse != null && oldMouse.added) oldMouse.MakeCurrent();
            InputSystem.RemoveDevice(keyboard); if (oldKeyboard != null && oldKeyboard.added) oldKeyboard.MakeCurrent();
            InputSystem.settings = oldSettings; Application.runInBackground = background;
            if (camera != null) Object.Destroy(camera.gameObject);
            Object.Destroy(settings);
        }
    }
}
