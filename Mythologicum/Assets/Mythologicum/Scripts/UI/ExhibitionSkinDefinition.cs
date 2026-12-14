using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Exhibition skin", fileName = "ExhibitionSkin")]
    public sealed class ExhibitionSkinDefinition : ScriptableObject
    {
        public static ExhibitionSkinDefinition Current => Resources.Load<ExhibitionSkinDefinition>("ExhibitionSkin");
        [Tooltip("The portrait palette is the game's shared source for teal panels, burgundy artwork and gold trim.")]
        public CreaturePopupDefinition palette;
        [Min(0)] public float panelRadius = 10, buttonRadius = 8, buttonInset = 1;
        [Min(.5f)] public float trim = 2, selectedTrim = 3;
        [Min(0)] public float fadeSeconds = .12f;
        [Header("Inputs")] public Sprite dropdownArrow;
        public Color disabledPattern = new Color(.55f, .52f, .48f, 1);
    }
}
