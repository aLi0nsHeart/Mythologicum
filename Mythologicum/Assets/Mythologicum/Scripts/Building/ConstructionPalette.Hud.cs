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
        private sealed class HudChoice
        {
            public string IconId;
            public Sprite Artwork;
            public Func<string> Title, Technology;
            public bool BeforeEntrance, IsEntrance;
            public BuildingDefinition Building;
            public DecorationItemDefinition Decoration;
        }
        private readonly Dictionary<Button, HudChoice> hudChoices = new Dictionary<Button, HudChoice>();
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
            hud.AdoptPlacementStatus(Status);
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
                foreach (var button in buttons) if (hudStyled.Add(button))
                {
                    var choice = DescribeChoice(category, button); hudChoices[button] = choice;
                    hud.StyleConstructionButton(button, choice.Artwork ?? ConstructionIconDefinition.Current.IconFor(choice.IconId, choice.Technology?.Invoke()),
                        fullColor: category == ConstructionCategory.Creatures && choice.Artwork != null);
                    hud.RefreshConstructionTile(button, choice.Title());
                }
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
            float side = Mathf.Min(settings.categorySide, bounds.width, bounds.height);
            int columns = Mathf.Max(1, Mathf.FloorToInt((bounds.width + gap) / (side + gap)));
            int capacity = columns;
            var buttons = CacheHudButtons(category);
            hudAvailable.Clear();
            int signature = unchecked((int)category * 397 ^ columns ^ Mathf.RoundToInt(side) * 71 ^ Mathf.RoundToInt(bounds.width) * 991 ^ Mathf.RoundToInt(bounds.height));
            foreach (var button in buttons)
                if (button != null && button.gameObject.activeSelf)
                { hudAvailable.Add(button); signature = unchecked(signature * 397 ^ button.GetInstanceID()); }
            if (pagedCategory != category || hudSignature != signature || hudPages.Count == 0)
            {
                ClearHudPages(); pagedCategory = category; pagedButtons = buttons; hudSignature = signature;
                var group = (RectTransform)groups[category].transform;
                group.localScale = Vector3.one;
                group.anchorMin = group.anchorMax = group.pivot = new Vector2(0, 1); group.anchoredPosition = Vector2.zero; group.sizeDelta = bounds.size;
                int count = Mathf.Max(1, Mathf.CeilToInt(hudAvailable.Count / (float)capacity));
                for (int page = 0; page < count; page++)
                    hudPages.Add(ManagementWidgets.Rect(group, "Construction choices page " + page, Vector2.zero, bounds.size).gameObject);
                var cell = Vector2.one * side;
                var origin = new Vector2(0, (bounds.height - side) * .5f);
                for (int i = 0; i < hudAvailable.Count; i++)
                {
                    var rect = (RectTransform)hudAvailable[i].transform;
                    rect.localScale = Vector3.one;
                    rect.SetParent(hudPages[i / capacity].transform, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                    int slot = i % capacity; rect.anchoredPosition = new Vector2(origin.x + slot % columns * (cell.x + gap), -origin.y - slot / columns * (cell.y + gap));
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

        private string ResearchFor(BuildingKind? building = null, FenceKind? fence = null)
        {
            if (building.HasValue) return ConstructionIconDefinition.ResearchForBuilding(building.Value, progression?.Rules);
            foreach (var technology in progression?.Rules.technologies ?? Array.Empty<TechnologyDefinition>())
                if (technology != null && (building.HasValue && Array.IndexOf(technology.buildings ?? Array.Empty<BuildingKind>(), building.Value) >= 0
                    || fence.HasValue && Array.IndexOf(technology.fences ?? Array.Empty<FenceKind>(), fence.Value) >= 0)) return technology.id;
            return null;
        }
        private HudChoice DescribeChoice(ConstructionCategory category, Button button)
        {
            if(button==tunnelChoice)return new HudChoice {IconId="path.underwater",Title=()=>Loc.Text("aquarium.tunnel.name"),Technology=()=>"underwater-tunnels"};
            if(button==highwalkChoice)return new HudChoice{IconId="path.highwalk",Title=()=>Loc.Text("paths.highwalk"),Technology=()=>"highwalks"};
            foreach(var path in pathTypeButtons)if(button==path.Value)return new HudChoice{IconId="path."+path.Key.kind,Title=()=>path.Key.DisplayName,Technology=()=>path.Key.technology};
            foreach (var pair in buildingButtons) if (pair.Value == button)
            {
                var definition = pair.Key;
                return new HudChoice { IconId = "building." + definition.kind, Title = () => definition.DisplayName,
                    Technology = () => ResearchFor(definition.kind), IsEntrance = definition.kind == BuildingKind.ParkEntrance,
                    BeforeEntrance = definition.kind == BuildingKind.ParkEntrance, Building = definition };
            }
            if (speciesButtons.TryGetValue(button, out var species))
                return new HudChoice { Artwork = species.icon, IconId = "enclosure.trees", Title = () => Loc.Resolve(species.title) };
            foreach (var pair in decorationButtons) if (pair.Value == button)
            { var definition = pair.Key; return new HudChoice { Artwork = definition.icon, IconId = "decoration." + definition.id, Title = () => definition.DisplayName, Decoration = definition }; }
            foreach (var pair in creatureButtons) if (pair.Value == button)
            {
                var definition = pair.Key;
                CreaturePreviewCache.TryGet(definition, out var preview);
                return new HudChoice { Artwork = preview?.PortraitIcon, IconId = "category.Creatures", Title = () => definition.DisplayName };
            }
            if (terrainButtons.TryGetValue(button, out var mode))
                return new HudChoice { IconId = "terrain." + mode, Title = () => Loc.Text("enum.TerrainBrushMode." + mode), BeforeEntrance = true };
            if (button == windowChoice || button == windowAttractionChoice)
                return new HudChoice { IconId = "building.ViewingWindow", Title = () => Loc.Text("attraction.window.name"), Technology = () => ResearchFor(BuildingKind.ViewingWindow) };
            FenceKind? kind = button == fenceChoice ? FenceKind.Wooden : button == spikedFenceChoice ? FenceKind.Spiked
                : button == heavyFenceChoice ? FenceKind.Heavy : button == sanctifiedFenceChoice ? FenceKind.Sanctified
                : button == deepFenceChoice ? FenceKind.Deep : button == aviaryChoice ? FenceKind.Aviary
                : button == aquariumChoice ? FenceKind.Aquarium : (FenceKind?)null;
            if (kind.HasValue)
                return new HudChoice { IconId = "fence." + kind.Value, Title = () => FenceTitle(kind.Value), Technology = () => ResearchFor(fence: kind) };
            string key = button == pathChoice ? "path.basic" : button == gateChoice ? "fence.gate"
                : button == rockChoice ? "terrain.Stone"
                : button == treeChoice ? "enclosure.trees" : button == gravestoneChoice ? "enclosure.gravestones"
                : button == scarecrowChoice ? "enclosure.scarecrow" : button == troughChoice ? "enclosure.trough"
                : button == caveChoice ? "enclosure.cave" : "category." + category;
            string titleId = button == pathChoice ? "park.construction_palette.basic_path" : button == gateChoice ? "park.construction_palette.staff_gate"
                : button == rockChoice ? "scenery.rocks"
                : button == treeChoice ? "construction.item.trees" : button == gravestoneChoice ? "construction.item.gravestones"
                : button == scarecrowChoice ? "construction.item.scarecrow" : button == troughChoice ? "habitat.trough.name" : button == caveChoice ? "habitat.cave.name" : null;
            Sprite artwork = button == rockChoice ? rockIcon
                : button == gravestoneChoice ? ParkSceneryDefinition.Load()?.gravestoneIcon
                : button == scarecrowChoice ? ParkSceneryDefinition.Load()?.scarecrowIcon : null;
            return new HudChoice { Artwork = artwork, IconId = key, Title = () => titleId == null ? button.GetComponentInChildren<Text>().text : Loc.Text(titleId) };
        }
        private static string FenceTitle(FenceKind kind)
        {
            string key = kind == FenceKind.Wooden ? "park.construction_palette.wooden_fence" : kind == FenceKind.Spiked ? "park.construction_palette.spiked_fence"
                : kind == FenceKind.Heavy ? "park.construction_palette.reinforced_fence" : kind == FenceKind.Sanctified ? "park.construction_palette.sanctified_fence"
                : kind == FenceKind.Deep ? "park.construction_palette.deep_fence" : kind == FenceKind.Aviary ? "construction.aviary_fence" : "construction.aquarium_wall";
            return Loc.Text(key);
        }
        private void RefreshHudTiles()
        {
            foreach (var button in hudCategories)
            {
                string text = button.GetComponentInChildren<Text>().text;
                if (!button.interactable && !hasEntrance) text += "\n" + Loc.Text("park.construction_palette.place_the_park_entrance_first");
                UIHoverTooltip.Attach(button, text); hud.RefreshConstructionTile(button, null);
            }
            UIHoverTooltip.Attach(creaturesCategory, creaturesCategory.GetComponentInChildren<Text>().text);
            hud.RefreshConstructionTile(creaturesCategory, null);
            foreach (var pair in hudChoices)
            {
                var button = pair.Key; if (button == null) continue;
                var choice = pair.Value;
                hud.RefreshConstructionTile(button, choice.Title(), choice.Artwork ?? ConstructionIconDefinition.Current.IconFor(choice.IconId, choice.Technology?.Invoke()));
                string details = button.GetComponentInChildren<Text>().text;
                if (choice.Building != null)
                {
                    var definition = choice.Building;
                    string purchase = Loc.Format("park.construction_palette.x_tiles_cost", definition.DisplayName, definition.width, definition.depth, definition.constructionCost);
                    details = details == purchase ? purchase : purchase + "\n" + details;
                }
                if (!hasEntrance && !choice.BeforeEntrance) details += "\n" + Loc.Text("park.construction_palette.place_the_park_entrance_first");
                else if (choice.IsEntrance && !CanChooseEntrance) details += "\n" + Loc.Text("urban.entrance.limit");
                if (choice.Decoration != null) details += "\n" + Loc.Format("decoration.controls", choice.Decoration.DisplayName,
                    GameInput.KeyCaption(GameplayAction.RotateBuilding), choice.Decoration.constructionCost);
                UIHoverTooltip.Attach(button, details);
            }
        }
    }
}
