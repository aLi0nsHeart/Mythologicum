using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mythologicum
{
    public enum GameplayAction
    {
        MoveForward, MoveBack, MoveLeft, MoveRight, RotateLeft, RotateRight,
        Buildings, Paths, Fences, Creatures, Enclosures, Terrain, Demolish, Gate, RotateBuilding,
        Pause, ToggleSimulationPause, NormalSpeed, DoubleSpeed, TripleSpeed,
        Attractions, Decorations,
        TiltSteeper, TiltFlatter, ResetTilt
    }

    /// <summary>Keyboard preferences shared by camera, construction and play controls.</summary>
    public static class GameInput
    {
        public delegate bool KeyCaptureHandler(GameplayAction action, Key key, out string error);

        private const string Prefix = "Mythologicum.Controls.";
        private static readonly Key[] defaults = { Key.W, Key.S, Key.A, Key.D, Key.Q, Key.E,
            Key.B, Key.P, Key.F, Key.C, Key.H, Key.T, Key.X, Key.G, Key.R,
            Key.Escape, Key.Space, Key.Digit1, Key.Digit2, Key.Digit3, Key.I, Key.O,
            Key.PageUp, Key.PageDown, Key.Home };
        private static readonly string[] names = { "ui.input.action.MoveForward", "ui.input.action.MoveBack", "ui.input.action.MoveLeft", "ui.input.action.MoveRight", "ui.input.action.RotateLeft", "ui.input.action.RotateRight",
            "ui.input.action.Buildings", "ui.input.action.Paths", "ui.input.action.Fences", "ui.input.action.Creatures", "ui.input.action.Enclosures", "ui.input.action.Terrain", "ui.input.action.Demolish", "ui.input.action.Gate", "ui.input.action.RotateBuilding",
            "ui.input.action.Pause", "ui.input.action.ToggleSimulationPause", "ui.input.action.NormalSpeed", "ui.input.action.DoubleSpeed", "ui.input.action.TripleSpeed",
            "ui.input.action.Attractions", "ui.input.action.Decorations",
            "ui.input.action.TiltSteeper", "ui.input.action.TiltFlatter", "ui.input.action.ResetTilt" };
        private static Key[] bindings;
        private static GameplayAction capturing;
        private static Action<bool, string> completion;
        private static KeyCaptureHandler captureHandler;
        private static int captureRevision;
        private static int suppressedFrame = -1;
        public static bool IsCapturing => completion != null;
        public static bool BlocksGameplayInput => SceneTransition.IsLoading || IsCapturing || suppressedFrame == Time.frameCount;
        public static bool CommandModifierHeld => Keyboard.current != null && (Keyboard.current.ctrlKey.isPressed
            || Keyboard.current.altKey.isPressed || Keyboard.current.leftMetaKey.isPressed || Keyboard.current.rightMetaKey.isPressed);
        public static int Revision { get; private set; }

        public static string NameId(GameplayAction action) => names[(int)action];
        public static string Name(GameplayAction action) => Loc.Text(NameId(action));
        public static Key DefaultKey(GameplayAction action) => defaults[(int)action];
        public static Key GetKey(GameplayAction action) { EnsureLoaded(); return bindings[(int)action]; }
        public static string KeyCaption(GameplayAction action) => Caption(GetKey(action));
        public static string Caption(Key key) => key >= Key.Digit1 && key <= Key.Digit0 ? key.ToString().Replace("Digit", "")
            : key == Key.Space ? Loc.Text("ui.input.key.space") : key == Key.Escape ? Loc.Text("ui.input.key.escape") : Loc.Enum(key);

        public static bool Pressed(GameplayAction action)
            => !BlocksGameplayInput && !CommandModifierHeld && Keyboard.current != null && Keyboard.current[GetKey(action)].wasPressedThisFrame;

        public static bool Held(GameplayAction action)
        {
            if (BlocksGameplayInput || CommandModifierHeld || Keyboard.current == null) return false;
            if (Keyboard.current[GetKey(action)].isPressed) return true;
            // Arrow keys remain alternate camera controls, independent of the configurable primary keys.
            return action == GameplayAction.MoveForward ? Keyboard.current.upArrowKey.isPressed
                : action == GameplayAction.MoveBack ? Keyboard.current.downArrowKey.isPressed
                : action == GameplayAction.MoveLeft ? Keyboard.current.leftArrowKey.isPressed
                : action == GameplayAction.MoveRight && Keyboard.current.rightArrowKey.isPressed;
        }

        public static bool TrySetKey(GameplayAction action, Key key, out string error)
        {
            EnsureLoaded();
            if (!Enum.IsDefined(typeof(GameplayAction), action) || !AllowedKey(key, action)) { error = Loc.Text("ui.input.invalid_key"); return false; }
            for (int i = 0; i < bindings.Length; i++)
                if (i != (int)action && bindings[i] == key)
                { error = Loc.Format("ui.input.key_conflict", Caption(key), Name((GameplayAction)i)); return false; }
            bindings[(int)action] = key;
            PlayerPrefs.SetInt(Prefix + action, (int)key); PlayerPrefs.Save(); Revision++;
            error = ""; return true;
        }

        /// <summary>Validate the complete map before any preference is written; swaps are valid.</summary>
        public static bool ValidateBindings(Key[] values, out string error)
        {
            if (values == null || values.Length != defaults.Length)
            { error = Loc.Text("ui.input.invalid_bindings"); return false; }
            for (int i = 0; i < values.Length; i++)
            {
                if (!AllowedKey(values[i], (GameplayAction)i))
                { error = Loc.Text("ui.input.invalid_key"); return false; }
                for (int previous = 0; previous < i; previous++)
                    if (values[previous] == values[i])
                    { error = Loc.Format("ui.input.key_conflict", Caption(values[i]), Name((GameplayAction)previous)); return false; }
            }
            error = ""; return true;
        }

        /// <summary>Commit one complete binding map with one preference save and one revision.</summary>
        public static bool TrySetBindings(Key[] values, out string error)
        {
            if (!ValidateBindings(values, out error)) return false;
            var next = (Key[])values.Clone();
            for (int i = 0; i < next.Length; i++) PlayerPrefs.SetInt(Prefix + (GameplayAction)i, (int)next[i]);
            PlayerPrefs.Save(); bindings = next; Revision++;
            return true;
        }

        public static bool AllowedKey(Key key, GameplayAction action)
        {
            if (!Enum.IsDefined(typeof(Key), key) || key == Key.None || key.ToString() == "IMESelected") return false;
            if (key == Key.Escape) return action == GameplayAction.Pause;
            // Modifiers are reserved for combinations such as construction undo/redo.
            return key != Key.LeftCtrl && key != Key.RightCtrl && key != Key.LeftAlt && key != Key.RightAlt
                && key != Key.LeftShift && key != Key.RightShift && key != Key.LeftMeta && key != Key.RightMeta
                && key != Key.UpArrow && key != Key.DownArrow && key != Key.LeftArrow && key != Key.RightArrow;
        }

        public static void BeginCapture(GameplayAction action, Action<bool, string> completed)
            => BeginCapture(action, completed, TrySetKey);

        public static void BeginCapture(GameplayAction action, Action<bool, string> completed, KeyCaptureHandler handler)
        {
            CancelCapture(); capturing = action; completion = completed; captureHandler = handler ?? TrySetKey;
            captureRevision++; suppressedFrame = Time.frameCount;
        }
        public static void CancelCapture()
        {
            var callback = completion; completion = null; captureHandler = null; captureRevision++;
            if (callback == null) return;
            suppressedFrame = Time.frameCount;
            callback(false, Loc.Text("ui.input.capture_cancelled"));
        }
        public static void UpdateCapture()
        {
            if (!IsCapturing || Keyboard.current == null) return;
            if (Keyboard.current.escapeKey.wasPressedThisFrame) { CancelCapture(); return; }
            if (CommandModifierHeld) return;
            foreach (var key in Keyboard.current.allKeys)
            {
                if (!key.wasPressedThisFrame) continue;
                suppressedFrame = Time.frameCount;
                var action = capturing; var callback = completion; int revision = captureRevision;
                var handler = captureHandler ?? TrySetKey;
                bool accepted = handler(action, key.keyCode, out string error);
                // Custom handlers may replace/cancel the capture. Never finish their newer request.
                if (revision != captureRevision) return;
                if (!accepted) { callback(false, Loc.Format("ui.input.retry_capture", error)); return; }
                completion = null; captureHandler = null; captureRevision++;
                callback(true, Loc.Format("ui.input.capture_success", Name(action), Caption(key.keyCode))); return;
            }
        }

        public static void ResetDefaults()
        {
            CancelCapture(); bindings = (Key[])defaults.Clone();
            for (int i = 0; i < bindings.Length; i++) PlayerPrefs.DeleteKey(Prefix + (GameplayAction)i);
            PlayerPrefs.Save(); Revision++;
        }
        private static void EnsureLoaded()
        {
            if (bindings != null) return;
            bindings = new Key[defaults.Length];
            var used = new HashSet<Key>();
            // Reserve valid explicit choices first. A default belonging to a
            // different action must not steal an existing customized shortcut.
            for (int i = 0; i < bindings.Length; i++)
            {
                if (!PlayerPrefs.HasKey(Prefix + (GameplayAction)i)) continue;
                var key = (Key)PlayerPrefs.GetInt(Prefix + (GameplayAction)i);
                if (AllowedKey(key, (GameplayAction)i) && used.Add(key)) bindings[i] = key;
            }
            // Restore unconfigured/invalid/duplicate entries to defaults where
            // possible. In particular Q/Q rotation bindings cancel each other.
            // Reserve every free default before assigning fallback keys.
            for (int i = 0; i < bindings.Length; i++)
                if (bindings[i] == Key.None && used.Add(defaults[i])) bindings[i] = defaults[i];
            bool repaired = false;
            for (int i = 0; i < bindings.Length; i++)
            {
                if (bindings[i] == Key.None)
                {
                    foreach (Key candidate in Enum.GetValues(typeof(Key)))
                        if (candidate >= Key.A && candidate <= Key.Z && AllowedKey(candidate, (GameplayAction)i) && used.Add(candidate))
                        { bindings[i] = candidate; break; }
                }
                string preference = Prefix + (GameplayAction)i;
                if (!PlayerPrefs.HasKey(preference) || PlayerPrefs.GetInt(preference) == (int)bindings[i]) continue;
                PlayerPrefs.SetInt(preference, (int)bindings[i]); repaired = true;
            }
            if (repaired) { PlayerPrefs.Save(); Debug.Log("[GameInput] Repaired invalid or conflicting saved keyboard shortcuts; valid custom bindings were preserved."); }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { bindings = null; completion = null; captureHandler = null; captureRevision = 0; suppressedFrame = -1; Revision = 0; }
    }
}
