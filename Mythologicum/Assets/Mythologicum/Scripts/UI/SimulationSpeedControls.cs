using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mythologicum
{
    public static class SimulationSpeed
    {
        public static float SelectedSpeed { get; private set; } = 1f;
        public static float Sanitize(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1f : Math.Max(.1f, Math.Min(6f, value));
        public static void Select(float speed)
        {
            SelectedSpeed = Sanitize(speed);
            if (!GameSaveMenu.IsOpen && !SettingsPresentation.IsOpen && !SceneTransition.IsLoading) Time.timeScale = SelectedSpeed;
        }
        public static void TogglePause()
        {
            if (GameSaveMenu.IsOpen || SettingsPresentation.IsOpen || SceneTransition.IsLoading) return;
            Time.timeScale = Time.timeScale > 0 ? 0 : SelectedSpeed;
        }
        public static void StartPark()
        {
            SelectedSpeed = Sanitize(PlayControlsDefinition.Current.normalSpeed);
            if (!SceneTransition.IsLoading) Time.timeScale = SelectedSpeed;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => SelectedSpeed = 1f;
    }

    /// <summary>Compact play controls. Pausing the simulation does not open the game's pause menu.</summary>
    public sealed class SimulationSpeedControls : MonoBehaviour
    {
        private bool pausePending;
        private double pressedAt;
        public bool OverviewHeld { get; private set; }
        private readonly Button[] buttons = new Button[4];
        private readonly Text[] captions = new Text[4];
        private int bindingRevision = -1;
        private float shownScale = float.NaN;
        private Vector3 shownSpeeds;
        private bool shownBlocked;
        private int localizationRevision = -1;
        public static SimulationSpeedControls Attach(Canvas canvas, bool showButtons = true)
        {
            var rect = new GameObject("Simulation speed controls", typeof(RectTransform));
            rect.transform.SetParent(canvas.transform, false);
            var component = rect.AddComponent<SimulationSpeedControls>(); component.Build(canvas, showButtons); return component;
        }
        private void Build(Canvas canvas, bool showButtons)
        {
            SimulationSpeed.StartPark();
            // A custom HUD owns the visuals; this component still handles the keyboard bindings.
            if (!showButtons) return;
            var settings = PlayControlsDefinition.Current;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = settings.speedAnchor;
            rect.anchoredPosition = settings.speedPosition;
            float width = settings.speedButtonSize.x * 4 + settings.speedButtonGap * 3;
            rect.sizeDelta = new Vector2(width, settings.speedButtonSize.y);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                buttons[i] = ManagementWidgets.Button(transform, i == 0 ? "Simulation hold" : "Simulation speed " + i,
                    new Vector2(i * (settings.speedButtonSize.x + settings.speedButtonGap), 0), settings.speedButtonSize,
                    () => { if (index == 0) SimulationSpeed.TogglePause(); else SimulationSpeed.Select(Speed(index)); }, 16);
                captions[i] = buttons[i].GetComponentInChildren<Text>();
            }
            UILayoutElement.Attach(rect);
            UIThemeApplicator.ApplyAll(canvas); Refresh();
        }
        private static float Speed(int index) => index == 1 ? PlayControlsDefinition.Current.normalSpeed
            : index == 2 ? PlayControlsDefinition.Current.doubleSpeed : PlayControlsDefinition.Current.tripleSpeed;
        private void Update()
        {
            bool textEntry = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.TryGetComponent<InputField>(out var input) && input.isFocused;
            if (textEntry || GameSaveMenu.IsOpen || SettingsPresentation.IsOpen || GameInput.BlocksGameplayInput
                || GameInput.CommandModifierHeld || Keyboard.current == null)
                CancelGesture();
            else
            {
                UpdatePauseGesture();
                if (GameInput.Pressed(GameplayAction.NormalSpeed)) SimulationSpeed.Select(Speed(1));
                if (GameInput.Pressed(GameplayAction.DoubleSpeed)) SimulationSpeed.Select(Speed(2));
                if (GameInput.Pressed(GameplayAction.TripleSpeed)) SimulationSpeed.Select(Speed(3));
            }
            Refresh();
        }
        // A tap only commits on release. A hold never changes the current speed, even at 0x.
        private void UpdatePauseGesture()
        {
            const GameplayAction action = GameplayAction.ToggleSimulationPause;
            if (!pausePending && GameInput.Pressed(action))
            {
                pausePending = true;
                pressedAt = Time.unscaledTimeAsDouble;
            }
            if (!pausePending) return;
            bool heldLongEnough = Time.unscaledTimeAsDouble - pressedAt >= PlayControlsDefinition.Current.overviewHoldSeconds;
            if (GameInput.Held(action))
            {
                OverviewHeld = heldLongEnough;
                return;
            }
            if (!heldLongEnough && !OverviewHeld && Keyboard.current[GameInput.GetKey(action)].wasReleasedThisFrame)
                SimulationSpeed.TogglePause();
            CancelGesture();
        }
        private void CancelGesture() => pausePending = OverviewHeld = false;
        private void OnDisable() => CancelGesture();
        private void OnApplicationFocus(bool focused) { if (!focused) CancelGesture(); }
        private void Refresh()
        {
            bool blocked = GameSaveMenu.IsOpen || SettingsPresentation.IsOpen || GameInput.BlocksGameplayInput;
            bool bindingsChanged = bindingRevision != GameInput.Revision || localizationRevision != Loc.Revision;
            var speeds = new Vector3(Speed(1), Speed(2), Speed(3));
            if (!bindingsChanged && shownScale == Time.timeScale && shownBlocked == blocked && shownSpeeds == speeds) return;
            shownScale = Time.timeScale; shownBlocked = blocked; shownSpeeds = speeds;
            bindingRevision = GameInput.Revision; localizationRevision = Loc.Revision;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                buttons[i].interactable = !blocked;
                if (i == 0) Loc.Set(captions[i], "ui.speed.hold_symbol", Time.timeScale <= 0 ? ">" : "II");
                else Loc.Set(captions[i], "ui.speed.speed_caption", Time.timeScale > 0 && Mathf.Approximately(Time.timeScale, Speed(i)) ? "> " : "", Speed(i));
                if (bindingsChanged) UIHoverTooltip.Attach(buttons[i], i == 0
                    ? Loc.Format("ui.speed.hold_tooltip", GameInput.KeyCaption(GameplayAction.ToggleSimulationPause))
                    : Loc.Format("ui.speed.speed_tooltip", Speed(i), GameInput.KeyCaption(i == 1 ? GameplayAction.NormalSpeed : i == 2 ? GameplayAction.DoubleSpeed : GameplayAction.TripleSpeed)));
            }
        }
    }
}
