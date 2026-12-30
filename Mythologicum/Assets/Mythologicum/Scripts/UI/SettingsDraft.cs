using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mythologicum
{
    /// <summary>Pending options. Editing or resetting a draft never changes live preferences.</summary>
    public sealed class SettingsDraft
    {
        private Key[] bindings;
        public float MasterVolume { get; set; }
        public float MoveSensitivity { get; set; }
        public float RotationSensitivity { get; set; }
        public float ZoomSensitivity { get; set; }
        public float UIScale { get; set; }
        public int WindowMode { get; set; }
        public int Quality { get; set; }
        public bool CartoonShader { get; set; }
        public AntiAliasingOption AntiAliasing { get; set; }
        public bool VSync { get; set; }
        public GameLanguage Language { get; set; }

        private SettingsDraft() { }

        public static SettingsDraft Capture()
        {
            var actions = (GameplayAction[])Enum.GetValues(typeof(GameplayAction));
            var draft = new SettingsDraft
            {
                MasterVolume = GameSettings.MasterVolume, MoveSensitivity = GameSettings.MoveSensitivity,
                RotationSensitivity = GameSettings.RotationSensitivity, ZoomSensitivity = GameSettings.ZoomSensitivity,
                UIScale = GameSettings.UIScale, WindowMode = GameSettings.WindowMode,
                Quality = GameSettings.Quality, Language = GameSettings.Language,
                CartoonShader = GameSettings.CartoonShader, AntiAliasing = GameSettings.AntiAliasing, VSync = GameSettings.VSync,
                bindings = new Key[actions.Length]
            };
            foreach (var action in actions) draft.bindings[(int)action] = GameInput.GetKey(action);
            return draft;
        }

        public Key GetKey(GameplayAction action) => bindings[(int)action];
        public string KeyCaption(GameplayAction action) => GameInput.Caption(GetKey(action));

        public void ResetDefaults()
        {
            MasterVolume = GameSettings.DefaultMasterVolume;
            MoveSensitivity = RotationSensitivity = ZoomSensitivity = GameSettings.DefaultSensitivity;
            UIScale = GameSettings.DefaultUIScale; WindowMode = GameSettings.DefaultWindowMode;
            Quality = GameSettings.DefaultQuality; Language = GameSettings.DefaultLanguage;
            CartoonShader = GameSettings.DefaultCartoonShader;
            AntiAliasing = GameSettings.DefaultAntiAliasing;
            VSync = GameSettings.DefaultVSync;
            ResetBindings();
        }

        public void ResetBindings()
        {
            var actions = (GameplayAction[])Enum.GetValues(typeof(GameplayAction));
            bindings = new Key[actions.Length];
            foreach (var action in actions) bindings[(int)action] = GameInput.DefaultKey(action);
        }

        public bool TrySetKey(GameplayAction action, Key key, out string error)
        {
            if (!Enum.IsDefined(typeof(GameplayAction), action) || !GameInput.AllowedKey(key, action))
            { error = Loc.Text("ui.input.invalid_key"); return false; }
            for (int i = 0; i < bindings.Length; i++)
                if (i != (int)action && bindings[i] == key)
                { error = Loc.Format("ui.input.key_conflict", GameInput.Caption(key), GameInput.Name((GameplayAction)i)); return false; }
            bindings[(int)action] = key;
            error = ""; return true;
        }

        public bool Apply(out string error)
        {
            // Validate every pending value before committing even the first setting.
            if (MasterVolume != GameSettings.SanitizeVolume(MasterVolume)
                || MoveSensitivity != GameSettings.SanitizeSensitivity(MoveSensitivity)
                || RotationSensitivity != GameSettings.SanitizeSensitivity(RotationSensitivity)
                || ZoomSensitivity != GameSettings.SanitizeSensitivity(ZoomSensitivity)
                || UIScale != GameSettings.SanitizeUIScale(UIScale)
                || WindowMode < 0 || WindowMode > 2 || Quality < 0 || Quality >= Math.Max(1, QualitySettings.names.Length)
                || !Enum.IsDefined(typeof(AntiAliasingOption), AntiAliasing) || !Enum.IsDefined(typeof(GameLanguage), Language))
            { error = Loc.Text("ui.options.invalid_settings"); return false; }
            if (!GameInput.ValidateBindings(bindings, out error)) return false;
            if (!GameInput.TrySetBindings(bindings, out error)) return false;
            GameSettings.SetMasterVolume(MasterVolume);
            GameSettings.SetMoveSensitivity(MoveSensitivity);
            GameSettings.SetRotationSensitivity(RotationSensitivity);
            GameSettings.SetZoomSensitivity(ZoomSensitivity);
            GameSettings.SetWindowMode(WindowMode);
            GameSettings.SetQuality(Quality);
            GameSettings.SetGraphics(CartoonShader, AntiAliasing, VSync);
            GameSettings.SetUIScale(UIScale);
            GameSettings.SetLanguage(Language);
            GameSettings.Save();
            error = ""; return true;
        }
    }
}
