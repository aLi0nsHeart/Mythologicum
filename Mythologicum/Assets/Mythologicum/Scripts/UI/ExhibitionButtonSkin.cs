using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Skins an existing button without replacing its callbacks, placement metadata or navigation.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class ExhibitionButtonSkin : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        public ExhibitionSkinDefinition Definition { get; private set; }
        public ExhibitionSurface Surface { get; private set; }
        public bool Chosen { get; private set; }
        private Button button;
        private Graphic[] foregrounds;
        private GameObject selectedMark;
        private bool hovered, focused, pressed;
        private float submitUntil;
        private int lastState = -1;
        public static ExhibitionButtonSkin Apply(Button button, ExhibitionSkinDefinition definition, params Graphic[] foregrounds)
        {
            var skin = button.GetComponent<ExhibitionButtonSkin>() ?? button.gameObject.AddComponent<ExhibitionButtonSkin>();
            skin.Definition = definition; skin.button = button; skin.foregrounds = foregrounds;
            var image = button.GetComponent<Image>(); image.sprite = image.overrideSprite = null; image.color = Color.clear;
            image.raycastTarget = true; image.canvasRenderer.cullTransparentMesh = false; UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
            button.transition = Selectable.Transition.None; button.spriteState = default;
            button.targetGraphic = foregrounds.Length > 0 ? foregrounds[0] : image;
            if (skin.Surface == null) {
                skin.Surface = ExhibitionSurface.Fill((RectTransform)button.transform, "Burgundy exhibition button", definition,
                    true, false, definition.buttonRadius, definition.buttonInset);
                var mark = ManagementWidgets.Rect(button.transform, "Selected exhibition marker", new Vector2(0, 0), new Vector2(4, 4));
                mark.anchorMin = mark.anchorMax = mark.pivot = Vector2.one; mark.anchoredPosition = new Vector2(-6, -6);
                var graphic = mark.gameObject.AddComponent<LoadingScreenRoundedGraphic>(); graphic.color = definition.palette.highlight;
                graphic.radius = 1; graphic.raycastTarget = false; UIThemeElement.Mark(mark.gameObject, UIThemeRole.Ignore); skin.selectedMark = mark.gameObject;
            }
            foreach (var graphic in foregrounds) if (graphic != null) {
                graphic.color = Color.white; graphic.canvasRenderer.SetColor(Color.white); UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore);
            }
            skin.RefreshState(true); return skin;
        }
        public void SetChosen(bool value)
        { if (Chosen == value) return; Chosen = value; RefreshState(); }
        public void RefreshState(bool immediate = false)
        {
            if (button == null || Definition == null || Surface == null) return;
            bool enabled = button.IsInteractable();
            int state = !enabled ? 0 : pressed || Time.unscaledTime < submitUntil ? 3 : hovered || focused ? 2 : 1;
            int signature = state + (Chosen ? 8 : 0);
            if (!immediate && signature == lastState) return; lastState = signature;
            var palette = Definition.palette;
            Surface.Pattern.color = enabled ? Color.white : Definition.disabledPattern;
            Surface.Edge.outline = Chosen && enabled ? Definition.selectedTrim : Definition.trim;
            Surface.Edge.color = Chosen && enabled ? palette.highlight : palette.gold;
            selectedMark.SetActive(Chosen && enabled);
            foreach (var graphic in foregrounds) if (graphic != null) {
                Color color = state == 0 ? palette.disabledText : state == 3 ? palette.highlight
                    : state == 2 ? Color.white : graphic is Text ? palette.text : palette.gold;
                graphic.CrossFadeColor(color, immediate ? 0 : Definition.fadeSeconds, true, true);
            }
        }
        public void OnPointerEnter(PointerEventData data) { hovered = true; RefreshState(); }
        public void OnPointerExit(PointerEventData data) { hovered = false; pressed = false; RefreshState(); }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) { pressed = true; RefreshState(); } }
        public void OnPointerUp(PointerEventData data) { pressed = false; RefreshState(); }
        public void OnSelect(BaseEventData data) { focused = true; RefreshState(); }
        public void OnDeselect(BaseEventData data) { focused = false; RefreshState(); }
        public void OnSubmit(BaseEventData data) { submitUntil = Time.unscaledTime + Definition.fadeSeconds; RefreshState(); }
        private void LateUpdate() => RefreshState();
        private void OnEnable() { lastState = -1; focused = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject; RefreshState(true); }
        private void OnDisable() { hovered = focused = pressed = false; submitUntil = 0; lastState = -1; }
    }
}
