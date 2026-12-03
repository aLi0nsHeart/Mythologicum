using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    public sealed partial class ConstructionPalette
    {
        private GameHudPresentation hud;
        private Button[] hudCategories;
        private readonly Dictionary<ConstructionCategory, Button[]> hudButtons = new Dictionary<ConstructionCategory, Button[]>();
        private readonly HashSet<Button> hudStyled = new HashSet<Button>();
        private readonly List<Button> hudAvailable = new List<Button>();
        private readonly List<GameObject> hudPages = new List<GameObject>();
        private Button[] pagedButtons;
        private ConstructionCategory? pagedCategory;
        private int hudChoicePage, hudSignature;
        private readonly ConstructionCategory?[] dockCategories = { ConstructionCategory.Buildings, ConstructionCategory.Enclosures,
            ConstructionCategory.Terrain, ConstructionCategory.Paths, ConstructionCategory.Fences, ConstructionCategory.Attractions, ConstructionCategory.Decorations, null };

        public void BindHud(GameHudPresentation view)
        {
            hud = view;
            var originals = buildingMenu.GetComponentsInChildren<Button>(true);
            hudCategories = new Button[8]; Array.Copy(originals, hudCategories, 8);
            hud.AdoptCategories(buildingMenu, hudCategories, creaturesCategory);
            foreach (var pair in groups)
            {
                pair.Value.transform.SetParent(hud.ConstructionChoicesRoot, false);
                var image = pair.Value.GetComponent<Image>(); image.color = Color.clear; image.raycastTarget = false;
                UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
                CacheHudButtons(pair.Key);
            }
            hud.ConfigureConstruction(Close, ChangeHudPage); Refresh(hasEntrance);
        }
        private Button[] CacheHudButtons(ConstructionCategory category)
        {
            if (!hudButtons.TryGetValue(category, out var buttons))
            {
                buttons = groups[category].GetComponentsInChildren<Button>(true); hudButtons[category] = buttons;
                foreach (var button in buttons) if (hudStyled.Add(button)) hud.StyleConstructionButton(button);
            }
            return buttons;
        }
        private void LayoutHud()
        {
            for (int i = 0; i < hudCategories.Length; i++) hud.HighlightCategory(hudCategories[i], expanded.HasValue && dockCategories[i] == expanded);
            if (!expanded.HasValue) { hud.ShowChoices(null); return; }
            var category = expanded.Value;
            var bounds = hud.ConstructionChoicesRoot.rect;
            var settings = hud.Definition; float gap = settings.choiceGap;
            int columns = Mathf.Max(1, Mathf.FloorToInt((bounds.width + gap) / (settings.choiceMinimumSize.x + gap)));
            int rows = Mathf.Max(1, Mathf.FloorToInt((bounds.height + gap) / (settings.choiceMinimumSize.y + gap)));
            int capacity = columns * rows;
            var buttons = CacheHudButtons(category);
            hudAvailable.Clear();
            int signature = unchecked((int)category * 397 ^ columns ^ rows * 71 ^ Mathf.RoundToInt(bounds.width) * 991 ^ Mathf.RoundToInt(bounds.height));
            foreach (var button in buttons)
                if (button != null && button.gameObject.activeSelf)
                { hudAvailable.Add(button); signature = unchecked(signature * 397 ^ button.GetInstanceID()); }
            if (pagedCategory != category || hudSignature != signature || hudPages.Count == 0)
            {
                ClearHudPages(); pagedCategory = category; pagedButtons = buttons; hudSignature = signature;
                var group = (RectTransform)groups[category].transform;
                group.anchorMin = group.anchorMax = group.pivot = new Vector2(0, 1); group.anchoredPosition = Vector2.zero; group.sizeDelta = bounds.size;
                int count = Mathf.Max(1, Mathf.CeilToInt(hudAvailable.Count / (float)capacity));
                for (int page = 0; page < count; page++)
                    hudPages.Add(ManagementWidgets.Rect(group, "Construction choices page " + page, Vector2.zero, bounds.size).gameObject);
                var cell = new Vector2((bounds.width - gap * (columns - 1)) / columns, (bounds.height - gap * (rows - 1)) / rows);
                for (int i = 0; i < hudAvailable.Count; i++)
                {
                    var rect = (RectTransform)hudAvailable[i].transform;
                    rect.SetParent(hudPages[i / capacity].transform, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                    int slot = i % capacity; rect.anchoredPosition = new Vector2(slot % columns * (cell.x + gap), -slot / columns * (cell.y + gap));
                    rect.sizeDelta = cell;
                }
                hudChoicePage = Mathf.Clamp(hudChoicePage, 0, count - 1);
            }
            ShowHudPage();
        }
        private void ClearHudPages()
        {
            if (pagedCategory.HasValue && pagedButtons != null)
                foreach (var button in pagedButtons) if (button != null) button.transform.SetParent(groups[pagedCategory.Value].transform, false);
            foreach (var page in hudPages) { page.SetActive(false); UnityEngine.Object.Destroy(page); }
            hudPages.Clear();
        }
        private void ChangeHudPage(int direction)
        { hudChoicePage = Mathf.Clamp(hudChoicePage + direction, 0, Math.Max(0, hudPages.Count - 1)); ShowHudPage(); }
        private void ShowHudPage()
        {
            if (!expanded.HasValue) return;
            for (int i = 0; i < hudPages.Count; i++) hudPages[i].SetActive(i == hudChoicePage);
            int title = expanded == ConstructionCategory.Creatures ? 8 : Array.IndexOf(dockCategories, (ConstructionCategory?)expanded);
            hud.ShowChoices(categoryNames[Mathf.Max(0, title)], hudChoicePage, hudPages.Count);
        }
    }
}
