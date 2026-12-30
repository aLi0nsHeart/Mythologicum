using System;
using UnityEngine;

namespace Mythologicum
{
    public enum AntiAliasingOption { Off, FXAA, SMAALow, SMAAMedium, SMAAHigh }

    /// <summary>Player preferences, shared by the menu and every gameplay camera.</summary>
    public static class GameSettings
    {
        public const float DefaultMasterVolume = 1f, DefaultSensitivity = 1f, DefaultUIScale = 1f;
        public const int DefaultWindowMode = 1;
        public const bool DefaultCartoonShader = true, DefaultVSync = false;
        public const AntiAliasingOption DefaultAntiAliasing = AntiAliasingOption.SMAAHigh;
        public const GameLanguage DefaultLanguage = GameLanguage.ENGLISH;
        public static int DefaultQuality => Math.Max(0, QualitySettings.names.Length - 1);
        private const string Prefix = "Mythologicum.Settings.";
        private static bool loaded, dirty;
        private static float masterVolume = DefaultMasterVolume, moveSensitivity = DefaultSensitivity,
            rotationSensitivity = DefaultSensitivity, zoomSensitivity = DefaultSensitivity, uiScale = DefaultUIScale;
        private static int windowMode, quality;
        private static bool cartoonShader, vSync;
        private static AntiAliasingOption antiAliasing;
        public static bool CartoonShader { get { EnsureLoaded(); return cartoonShader; } }
        public static bool VSync { get { EnsureLoaded(); return vSync; } }
        public static AntiAliasingOption AntiAliasing { get { EnsureLoaded(); return antiAliasing; } }
        public static event Action AntiAliasingChanged;
        public static float MasterVolume { get { EnsureLoaded(); return masterVolume; } }
        public static float MoveSensitivity { get { EnsureLoaded(); return moveSensitivity; } }
        public static float RotationSensitivity { get { EnsureLoaded(); return rotationSensitivity; } }
        public static float ZoomSensitivity { get { EnsureLoaded(); return zoomSensitivity; } }
        public static float UIScale { get { EnsureLoaded(); return uiScale; } }
        public static GameLanguage Language => Loc.Language;
        public static void SetLanguage(GameLanguage value) => Loc.SetLanguage(value);
        /// <summary>0 windowed, 1 borderless fullscreen, 2 exclusive fullscreen.</summary>
        public static int WindowMode { get { EnsureLoaded(); return windowMode; } }
        public static int Quality { get { EnsureLoaded(); return quality; } }
        public static bool HasUnsavedChanges => dirty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            loaded = false; dirty = false; EnsureLoaded();
            Application.quitting -= Save; Application.quitting += Save;
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            cartoonShader = PlayerPrefs.GetInt(Prefix + "CartoonShader", DefaultCartoonShader ? 1 : 0) != 0;
            vSync = PlayerPrefs.GetInt(Prefix + "VSync", DefaultVSync ? 1 : 0) != 0;
            antiAliasing = (AntiAliasingOption)PlayerPrefs.GetInt(Prefix + "AntiAliasing", (int)DefaultAntiAliasing);
            if (!Enum.IsDefined(typeof(AntiAliasingOption), antiAliasing)) antiAliasing = DefaultAntiAliasing;
            masterVolume = SanitizeVolume(PlayerPrefs.GetFloat(Prefix + "Volume", DefaultMasterVolume));
            moveSensitivity = SanitizeSensitivity(PlayerPrefs.GetFloat(Prefix + "CameraMove", DefaultSensitivity));
            rotationSensitivity = SanitizeSensitivity(PlayerPrefs.GetFloat(Prefix + "CameraRotation", DefaultSensitivity));
            zoomSensitivity = SanitizeSensitivity(PlayerPrefs.GetFloat(Prefix + "CameraZoom", DefaultSensitivity));
            uiScale = SanitizeUIScale(PlayerPrefs.GetFloat(Prefix + "UIScale", DefaultUIScale));
            int currentMode = Screen.fullScreenMode == FullScreenMode.Windowed ? 0
                : Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? 2 : 1;
            windowMode = Math.Max(0, Math.Min(2, PlayerPrefs.GetInt(Prefix + "WindowMode", currentMode)));
            var qualityNames=QualitySettings.names;
            quality = Math.Max(0, Math.Min(Math.Max(0, qualityNames.Length - 1),
                PlayerPrefs.GetInt(Prefix + "Quality", QualitySettings.GetQualityLevel())));
            string savedQualityName=PlayerPrefs.GetString(Prefix+"QualityName",string.Empty);
            int namedQuality=Array.IndexOf(qualityNames,savedQualityName);
            if(namedQuality>=0)quality=namedQuality;
            else if(savedQualityName.Length==0&&quality==0&&(Application.isEditor||SystemInfo.deviceType==DeviceType.Desktop)
                &&qualityNames.Length==2&&qualityNames[0]=="Mobile"&&qualityNames[1]=="PC")
                // Older desktop players included only PC, remapped to index zero.
                // Including the lower preset must not silently downgrade their preference.
                quality=1;
            if(qualityNames.Length>0&&savedQualityName!=qualityNames[quality]) {
                PlayerPrefs.SetString(Prefix+"QualityName",qualityNames[quality]);PlayerPrefs.SetInt(Prefix+"Quality",quality);dirty=true;
            }
            AudioListener.volume = masterVolume;
            ApplyDisplay();
            if (QualitySettings.GetQualityLevel() != quality) QualitySettings.SetQualityLevel(quality, true);
            QualitySettings.vSyncCount = vSync ? 1 : 0;
        }

        public static float SanitizeVolume(float value) => Finite(value) ? Math.Max(0f, Math.Min(1f, value)) : DefaultMasterVolume;
        public static float SanitizeSensitivity(float value) => Finite(value) ? Math.Max(.25f, Math.Min(3f, value)) : DefaultSensitivity;
        public static float SanitizeUIScale(float value) => SanitizeUIScale(value, PlayControlsDefinition.Current.minimumUIScale,
            PlayControlsDefinition.Current.maximumUIScale);
        public static float SanitizeUIScale(float value, float minimum, float maximum)
            => Finite(value) ? Math.Max(minimum, Math.Min(maximum, value)) : DefaultUIScale;
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public static void SetMasterVolume(float value)
        { EnsureLoaded(); masterVolume = SanitizeVolume(value); AudioListener.volume = masterVolume; Record(); }
        public static void SetMoveSensitivity(float value)
        { EnsureLoaded(); moveSensitivity = SanitizeSensitivity(value); Record(); }
        public static void SetRotationSensitivity(float value)
        { EnsureLoaded(); rotationSensitivity = SanitizeSensitivity(value); Record(); }
        public static void SetZoomSensitivity(float value)
        { EnsureLoaded(); zoomSensitivity = SanitizeSensitivity(value); Record(); }
        public static void SetUIScale(float value)
        { EnsureLoaded(); uiScale = SanitizeUIScale(value); Record(); PlayerUIScale.RefreshAll(); }
        public static void SetWindowMode(int value)
        { EnsureLoaded(); windowMode = Math.Max(0, Math.Min(2, value)); ApplyDisplay(); Record(); }
        public static void SetGraphics(bool cartoon, AntiAliasingOption aa, bool sync)
        {
            EnsureLoaded();
            cartoonShader = cartoon;
            vSync = sync;
            QualitySettings.vSyncCount = sync ? 1 : 0;
            antiAliasing = Enum.IsDefined(typeof(AntiAliasingOption), aa) ? aa : DefaultAntiAliasing;
            AntiAliasingChanged?.Invoke();
            Record();
        }
        public static void SetQuality(int value)
        {
            EnsureLoaded(); quality = Math.Max(0, Math.Min(Math.Max(0, QualitySettings.names.Length - 1), value));
            QualitySettings.SetQualityLevel(quality, true);
            QualitySettings.vSyncCount = vSync ? 1 : 0;
            Record();
        }

        private static void ApplyDisplay()
        {
            // The Editor owns its windows; the selected mode is applied to standalone builds.
            if (Application.isEditor) return;
            Screen.fullScreenMode = windowMode == 0 ? FullScreenMode.Windowed
                : windowMode == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;
        }

        public static void ResetDefaults()
        {
            EnsureLoaded(); masterVolume = DefaultMasterVolume;
            moveSensitivity = rotationSensitivity = zoomSensitivity = DefaultSensitivity;
            uiScale = DefaultUIScale; GameInput.ResetDefaults(); PlayerUIScale.RefreshAll();
            Loc.SetLanguage(DefaultLanguage);
            quality = DefaultQuality; windowMode = DefaultWindowMode;
            AudioListener.volume = masterVolume; ApplyDisplay(); QualitySettings.SetQualityLevel(quality, true);
            SetGraphics(DefaultCartoonShader, DefaultAntiAliasing, DefaultVSync);
            Save();
        }
        private static void Record()
        {
            PlayerPrefs.SetFloat(Prefix + "Volume", masterVolume);
            PlayerPrefs.SetFloat(Prefix + "CameraMove", moveSensitivity);
            PlayerPrefs.SetFloat(Prefix + "CameraRotation", rotationSensitivity);
            PlayerPrefs.SetFloat(Prefix + "CameraZoom", zoomSensitivity);
            PlayerPrefs.SetFloat(Prefix + "UIScale", uiScale);
            PlayerPrefs.SetInt(Prefix + "CartoonShader", cartoonShader ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "AntiAliasing", (int)antiAliasing);
            PlayerPrefs.SetInt(Prefix + "VSync", vSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "WindowMode", windowMode); PlayerPrefs.SetInt(Prefix + "Quality", quality);
            var names=QualitySettings.names;
            if(quality>=0&&quality<names.Length)PlayerPrefs.SetString(Prefix+"QualityName",names[quality]);
            dirty = true;
        }
        public static void Save() { if (!loaded || !dirty) return; PlayerPrefs.Save(); dirty = false; }
    }
}
