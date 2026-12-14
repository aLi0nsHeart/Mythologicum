using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Compatibility adapter: research and map setup retain their Button API and use the shared exhibition skin.</summary>
    public sealed class ArtDecoPatternButton : Button
    {
        [SerializeField] private ExhibitionButtonSkin skin;
        public static ArtDecoPatternButton Create(Transform parent, string name, Rect area, System.Action action,
            DatabaseScreenDefinition style, System.Action<Text> styleLabel, float? cornerRadius = null)
        {
            var rect = ManagementWidgets.Rect(parent, name, area.position, area.size);
            rect.gameObject.AddComponent<Image>();
            var label = ManagementWidgets.Label(rect, "Action caption", new Vector2(8, 2), area.size - new Vector2(16, 4), style.smallSize);
            styleLabel(label); label.alignment = TextAnchor.MiddleCenter;
            var button = rect.gameObject.AddComponent<ArtDecoPatternButton>(); button.targetGraphic = label;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            UIIcon.Attach(button, UIIconKind.None); button.UseExhibitionSkin();
            button.onClick.AddListener(() => { if (button.interactable) action?.Invoke(); }); return button;
        }
        public void UseExhibitionSkin()
        {
            skin = ExhibitionButtonSkin.Apply(this, ExhibitionSkinDefinition.Current, targetGraphic);
        }
        public void SetChosen(bool value) { SynchronizeForeground(); skin.SetChosen(value); }
        public void SetNormalTextColor(Color value) { SynchronizeForeground(); skin.SetNormalForeground(value); }
        private void SynchronizeForeground()
        {
            if (skin == null) UseExhibitionSkin();
            skin.SetPrimaryForeground(targetGraphic);
        }
        private void LateUpdate() { if (skin != null) SynchronizeForeground(); }
    }
}