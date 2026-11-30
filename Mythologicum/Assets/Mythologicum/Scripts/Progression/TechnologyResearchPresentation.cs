using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Category / icon / description research browser. Browsing never purchases a project.</summary>
    public sealed class TechnologyResearchPresentation : IDisposable
    {
        private readonly ParkProgression progression;
        private readonly StaffWorld staff;
        private readonly ParkEconomy economy;
        private readonly Canvas canvas;
        private readonly RectTransform categoryArea, itemArea;
        private readonly List<ParkBuildingRecord> centres = new List<ParkBuildingRecord>();
        private readonly List<Button> categoryButtons = new List<Button>();
        private readonly List<string> categoryIds = new List<string>();
        private readonly List<TechnologyDefinition> categoryItems = new List<TechnologyDefinition>();
        private readonly List<KeyValuePair<TechnologyDefinition, Button>> itemButtons = new List<KeyValuePair<TechnologyDefinition, Button>>();
        private readonly List<Image> itemIcons = new List<Image>();
        private readonly List<GameObject> completionBadges = new List<GameObject>();
        private readonly Text fundsText, priceText, workText, centreText, pageText, progressText, projectStateText, descriptionPageText;
        private readonly Image projectIcon;
        private readonly Button previousDescription, nextDescription;
        private readonly List<string> descriptionPages = new List<string>();
        private int catalogSignature = int.MinValue, renderedPage = -1, descriptionPage;
        private string renderedCategory, descriptionSignature;

        public GameObject Root { get; }
        public bool IsOpen => Root.activeSelf;
        public ParkBuildingRecord Home { get; private set; }
        public string SelectedTechnologyId { get; private set; }
        public string SelectedCategoryId { get; private set; }
        public ResearchPresentationDefinition Catalog { get; }
        public IReadOnlyList<Button> CategoryButtons => categoryButtons;
        public IReadOnlyList<string> CategoryIds => categoryIds;
        public IReadOnlyList<KeyValuePair<TechnologyDefinition, Button>> ItemButtons => itemButtons;
        public Button StartButton { get; }
        public Button PreviousCentreButton { get; }
        public Button NextCentreButton { get; }
        public Button PreviousItemsButton { get; }
        public Button NextItemsButton { get; }
        public Text DescriptionText { get; }
        public Text StateText { get; }
        public Text SelectionTitleText { get; }
        public Text CurrentProjectText { get; }
        public Image ProgressFill { get; }
        public int ItemPage { get; private set; }
        public int ItemPageCount { get; private set; }

        public TechnologyResearchPresentation(Canvas canvas, ParkProgression progression, StaffWorld staff,
            ParkEconomy economy, ResearchPresentationDefinition catalog = null)
        {
            this.canvas = canvas; this.progression = progression; this.staff = staff; this.economy = economy;
            Catalog = catalog != null ? catalog : ResearchPresentationDefinition.Current;
            Root = ManagementWidgets.Modal(canvas, "Technology research");
            var card = ManagementWidgets.Card(Root, canvas);
            ManagementWidgets.Label(card, "research.view.title", new Vector2(12, 8), new Vector2(1000, 45), 26);
            ManagementWidgets.Button(card, "park.progression_presentation.close", new Vector2(1048, 5), new Vector2(100, 38), Close);
            // A fixed logical canvas keeps the three columns in proportion at every supported resolution.
            var body = ManagementWidgets.Rect(card, "Research browser", Vector2.zero, new Vector2(1160, 500));
            centreText = Label(body, "Research centre status", 12, 0, 648, 36, 18);
            PreviousCentreButton = Arrow(body, "Previous research centre", 680, 0, () => ChangeCentre(-1), "progression.management.previous_centre", "<");
            NextCentreButton = Arrow(body, "Next research centre", 724, 0, () => ChangeCentre(1), "progression.management.next_centre", ">");
            fundsText = Label(body, "Research funds", 822, 0, 322, 36, 23); fundsText.alignment = TextAnchor.UpperRight;

            Surface(body, "Selected research heading", 260, 48, 884, 46, .24f);
            SelectionTitleText = Label(body, "Selected technology", 276, 54, 660, 38, 25);
            priceText = Label(body, "Research price", 958, 56, 174, 34, 22); priceText.alignment = TextAnchor.UpperRight;
            categoryArea = ManagementWidgets.Rect(body, "Research categories", new Vector2(12, 104), new Vector2(230, 282));
            itemArea = ManagementWidgets.Rect(body, "Research icon grid", new Vector2(260, 104), new Vector2(236, 296));
            Surface(itemArea, "Icon grid backing", 0, 0, 236, 296, .12f);
            PreviousItemsButton = Arrow(body, "Previous research items", 274, 362, () => ChangePage(-1), "progression.management.previous_page", "<");
            NextItemsButton = Arrow(body, "Next research items", 444, 362, () => ChangePage(1), "progression.management.next_page", ">");
            pageText = Label(body, "Research icon page", 320, 364, 116, 28, 17); pageText.alignment = TextAnchor.MiddleCenter;

            DescriptionText = Label(body, "Research description", 520, 110, 612, 146, 21);
            previousDescription = Arrow(body, "Previous research description", 520, 256, () => ChangeDescription(-1), "progression.management.previous_page", "<");
            nextDescription = Arrow(body, "Next research description", 1098, 256, () => ChangeDescription(1), "progression.management.next_page", ">");
            descriptionPageText = Label(body, "Research description page", 562, 258, 524, 28, 16);
            descriptionPageText.alignment = TextAnchor.MiddleCenter;
            StateText = Label(body, "Research requirements", 520, 290, 612, 48, 17);
            workText = Label(body, "Research work", 520, 350, 404, 38, 18);
            StartButton = ManagementWidgets.Button(body, "park.progression_presentation.start_research", new Vector2(940, 342), new Vector2(192, 42), StartResearch, 18);

            Surface(body, "Current research strip", 12, 402, 1132, 96, .30f);
            Label(body, "research.view.now_researching", 24, 408, 650, 30, 21);
            projectIcon = Icon(body, "Current research icon", 24, 440, 50, 50);
            CurrentProjectText = Label(body, "Current research project", 88, 440, 606, 32, 23);
            projectStateText = Label(body, "Current research state", 88, 474, 606, 24, 16);
            progressText = Label(body, "Current research progress", 720, 408, 400, 30, 21);
            var track = Icon(body, "Research progress track", 720, 448, 400, 28);
            track.preserveAspect = false; track.sprite = UITheme.Current.sliderTrack; track.type = Image.Type.Sliced;
            track.color = new Color(.42f, .35f, .25f, 1f);
            ProgressFill = Icon(track.transform, "Research progress fill", 3, 3, 394, 22);
            ProgressFill.preserveAspect = false; ProgressFill.sprite = UITheme.Current.sliderFill;
            ProgressFill.color = UITheme.Current.accentColor; ProgressFill.type = Image.Type.Filled;
            ProgressFill.fillMethod = Image.FillMethod.Horizontal; ProgressFill.fillOrigin = 0; ProgressFill.fillAmount = 0;
        }

        private static Text Label(Transform parent, string name, float x, float y, float width, float height, int size)
        {
            var text = ManagementWidgets.Label(parent, name, new Vector2(x, y), new Vector2(width, height), size);
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
        private static Image Icon(Transform parent, string name, float x, float y, float width, float height)
        {
            var image = ManagementWidgets.Rect(parent, name, new Vector2(x, y), new Vector2(width, height)).gameObject.AddComponent<Image>();
            image.preserveAspect = true; image.raycastTarget = false;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); return image;
        }
        private static void Surface(Transform parent, string name, float x, float y, float width, float height, float alpha)
        {
            var image = Icon(parent, name, x, y, width, height); image.color = new Color(.09f, .06f, .035f, alpha);
        }
        private static Button Arrow(Transform parent, string name, float x, float y, Action action, string tooltip, string caption)
        {
            var button = ManagementWidgets.Button(parent, name, new Vector2(x, y), new Vector2(34, 30), action, 17);
            button.GetComponentInChildren<Text>().text = caption; UIHoverTooltip.Attach(button, tooltip); return button;
        }
        public void Open(ParkBuildingRecord building = null)
        {
            if (building != null) Home = building;
            Root.SetActive(true); Root.transform.SetAsLastSibling();
            Refresh(); UIThemeApplicator.ApplyAll(canvas); Refresh();
        }
        public void Close() => Root.SetActive(false);
        private void ResolveCentre()
        {
            centres.Clear(); staff.Buildings.Refresh();
            foreach (var building in staff.Buildings.Records)
                if (building.Footprint.Definition.kind == BuildingKind.ResearchCentre) centres.Add(building);
            if (!centres.Contains(Home))
            {
                Home = null; int best = -1;
                foreach (var building in centres)
                {
                    int score = (building.IsOpen ? 100 : 0) + (building.HiredCount > 0 ? 20 : 0)
                        + (progression.ActiveProject(building) == null ? 1 : 0);
                    if (score > best) { Home = building; best = score; }
                }
            }
        }
        private void ChangeCentre(int direction)
        {
            ResolveCentre();
            if (centres.Count > 0) Home = centres[(centres.IndexOf(Home) + direction + centres.Count) % centres.Count];
            Refresh();
        }
        private int CatalogSignature()
        {
            unchecked
            {
                int hash = Loc.Revision;
                foreach (var technology in progression.Rules.technologies)
                    hash = hash * 397 ^ technology.id.GetHashCode() ^ Catalog.CategoryFor(technology.id).id.GetHashCode();
                if (Catalog.categories != null) foreach (var category in Catalog.categories)
                    if (category != null) hash = hash * 397 ^ (category.id ?? "").GetHashCode() ^ (category.name ?? "").GetHashCode();
                return hash ^ Catalog.gridColumns ^ Catalog.gridRows * 31 ^ Catalog.iconPadding.GetHashCode();
            }
        }
        private void RebuildCategories()
        {
            ManagementWidgets.Clear(categoryArea); categoryButtons.Clear(); categoryIds.Clear();
            var populated = new List<ResearchCategoryDefinition>();
            if (Catalog.categories != null) foreach (var category in Catalog.categories)
                if (category != null && HasItems(category.id) && !ContainsCategory(populated, category.id)) populated.Add(category);
            foreach (var technology in progression.Rules.technologies)
            {
                var category = Catalog.CategoryFor(technology.id);
                if (!ContainsCategory(populated, category.id)) populated.Add(category);
            }
            float height = Mathf.Min(48, categoryArea.rect.height / Mathf.Max(1, populated.Count));
            foreach (var category in populated)
            {
                string id = category.id;
                var image = Icon(categoryArea, "Research category " + id, 0, categoryButtons.Count * height, 230, height - 4);
                image.raycastTarget = true; image.sprite = UITheme.Current.buttonNormal; image.type = Image.Type.Sliced;
                image.preserveAspect = false; image.pixelsPerUnitMultiplier = Mathf.Max(.1f, UITheme.Current.buttonArtworkScale);
                var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
                button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SelectCategory(id));
                var label = Label(button.transform, category.name, 8, 0, 214, height - 4, 22);
                label.alignment = TextAnchor.MiddleCenter;
                categoryButtons.Add(button); categoryIds.Add(id);
            }
            if (!categoryIds.Contains(SelectedCategoryId)) SelectedCategoryId = categoryIds.Count > 0 ? categoryIds[0] : null;
            int index = 0;
            foreach (var technology in progression.Rules.technologies)
            {
                if (Catalog.CategoryFor(technology.id).id != SelectedCategoryId) continue;
                if (technology.id == SelectedTechnologyId)
                    ItemPage = index / (Math.Max(1, Catalog.gridColumns) * Math.Max(1, Catalog.gridRows));
                index++;
            }
            renderedCategory = null; renderedPage = -1;
        }
        private static bool ContainsCategory(List<ResearchCategoryDefinition> categories, string id)
        { foreach (var category in categories) if (category.id == id) return true; return false; }
        private bool HasItems(string category)
        { foreach (var technology in progression.Rules.technologies) if (Catalog.CategoryFor(technology.id).id == category) return true; return false; }
        private void SelectCategory(string id)
        {
            if (SelectedCategoryId == id) return;
            SelectedCategoryId = id; SelectedTechnologyId = null; ItemPage = 0; Refresh();
        }
        private void ChangePage(int direction)
        {
            int next = Mathf.Clamp(ItemPage + direction, 0, Math.Max(0, ItemPageCount - 1));
            if (next != ItemPage) { ItemPage = next; SelectedTechnologyId = null; Refresh(); }
        }
        private void RebuildItems()
        {
            // The grid's decorative backing is independent of its replaceable page of tiles.
            for (int i = itemArea.childCount - 1; i >= 0; i--)
                if (itemArea.GetChild(i).name != "Icon grid backing")
                { var child = itemArea.GetChild(i).gameObject; child.SetActive(false); UnityEngine.Object.Destroy(child); }
            itemButtons.Clear(); itemIcons.Clear(); completionBadges.Clear();
            int columns = Math.Max(1, Catalog.gridColumns), rows = Math.Max(1, Catalog.gridRows), capacity = columns * rows;
            // Single-page categories use the full height. Reserve a footer only if
            // a designer expands a category beyond the configured grid capacity.
            float availableHeight = itemArea.rect.height - 16 - (ItemPageCount > 1 ? 34 : 0);
            float size = Mathf.Min((itemArea.rect.width - 28 - (columns - 1) * 8) / columns,
                (availableHeight - (rows - 1) * 8) / rows);
            float origin = (itemArea.rect.width - columns * size - (columns - 1) * 8) / 2;
            for (int index = ItemPage * capacity; index < Math.Min(categoryItems.Count, (ItemPage + 1) * capacity); index++)
            {
                var technology = categoryItems[index]; int tileIndex = index - ItemPage * capacity;
                var border = Icon(itemArea, "Research item " + technology.id, origin + (tileIndex % columns) * (size + 8), 8 + (tileIndex / columns) * (size + 8), size, size);
                border.raycastTarget = true;
                var button = border.gameObject.AddComponent<Button>(); button.targetGraphic = border;
                button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => { SelectedTechnologyId = technology.id; Refresh(); });
                Surface(border.transform, "Tile surface", 2, 2, size - 4, size - 4, .96f);
                float padding = Mathf.Clamp(Catalog.iconPadding, 2, Mathf.Max(2, (size - 8) / 2));
                var art = Icon(border.transform, "Item icon", padding, padding, size - padding * 2, size - padding * 2);
                art.sprite = Catalog.IconFor(technology.id);
                var badge = Icon(border.transform, "Completed badge", size - 24, size - 24, 22, 22);
                badge.sprite = UITheme.Current.checkmark; badge.color = Catalog.completedColor;
                UIHoverTooltip.Attach(button, technology.name);
                itemButtons.Add(new KeyValuePair<TechnologyDefinition, Button>(technology, button));
                itemIcons.Add(art); completionBadges.Add(badge.gameObject);
            }
            renderedCategory = SelectedCategoryId; renderedPage = ItemPage;
            UIThemeApplicator.ApplyAll(canvas);
        }
        public void Refresh()
        {
            if (!IsOpen) return;
            ResolveCentre();
            int signature = CatalogSignature();
            if (signature != catalogSignature) { catalogSignature = signature; RebuildCategories(); }
            categoryItems.Clear();
            foreach (var technology in progression.Rules.technologies)
                if (Catalog.CategoryFor(technology.id).id == SelectedCategoryId) categoryItems.Add(technology);
            int capacity = Math.Max(1, Catalog.gridColumns) * Math.Max(1, Catalog.gridRows);
            ItemPageCount = Math.Max(1, (categoryItems.Count + capacity - 1) / capacity);
            ItemPage = Mathf.Clamp(ItemPage, 0, ItemPageCount - 1);
            bool selectionValid = false;
            foreach (var technology in categoryItems) if (technology.id == SelectedTechnologyId) selectionValid = true;
            if (!selectionValid) SelectedTechnologyId = categoryItems.Count > 0 ? categoryItems[ItemPage * capacity].id : null;
            if (renderedCategory != SelectedCategoryId || renderedPage != ItemPage) RebuildItems();
            for (int i = 0; i < categoryButtons.Count; i++)
            {
                var image = categoryButtons[i].GetComponent<Image>();
                image.sprite = UITheme.Current.buttonNormal; image.pixelsPerUnitMultiplier = Mathf.Max(.1f, UITheme.Current.buttonArtworkScale);
                image.color = categoryIds[i] == SelectedCategoryId ? Color.white : Color.clear;
            }
            for (int i = 0; i < itemButtons.Count; i++)
            {
                var technology = itemButtons[i].Key; bool complete = progression.Completed(technology.id), locked = false;
                foreach (string prerequisite in technology.prerequisites) if (!progression.Completed(prerequisite)) locked = true;
                itemButtons[i].Value.GetComponent<Image>().color = SelectedTechnologyId == technology.id ? Catalog.selectedColor
                    : complete ? Catalog.completedColor : new Color(.48f, .39f, .24f, 1);
                itemIcons[i].sprite = Catalog.IconFor(technology.id);
                itemIcons[i].color = locked && !complete ? Catalog.lockedColor : Color.white;
                completionBadges[i].SetActive(complete);
            }
            PreviousItemsButton.interactable = ItemPage > 0; NextItemsButton.interactable = ItemPage + 1 < ItemPageCount;
            PreviousItemsButton.gameObject.SetActive(ItemPageCount > 1); NextItemsButton.gameObject.SetActive(ItemPageCount > 1);
            pageText.gameObject.SetActive(ItemPageCount > 1); pageText.text = Loc.Format("research.view.items_page", ItemPage + 1, ItemPageCount);
            bool multiple = centres.Count > 1;
            PreviousCentreButton.gameObject.SetActive(multiple); NextCentreButton.gameObject.SetActive(multiple);
            PreviousCentreButton.interactable = NextCentreButton.interactable = multiple;
            centreText.text = Home == null ? Loc.Text("progression.management.no_research_centre")
                : Loc.Format("research.view.centre", centres.IndexOf(Home) + 1, centres.Count, Home.HiredCount, Home.Capacity);
            fundsText.text = Loc.Format("research.view.funds", economy.Balance);
            RefreshSelection(); RefreshProject();
        }
        private void RefreshSelection()
        {
            var technology = progression.Technology(SelectedTechnologyId);
            SelectionTitleText.text = technology?.DisplayName ?? Loc.Text("research.view.title");
            priceText.text = technology == null ? "" : Loc.Format("research.view.price", technology.cost);
            workText.text = technology == null ? "" : Loc.Format("research.view.work", technology.workSeconds);
            string reason = technology == null ? Loc.Text("research.view.empty") : Home == null
                ? Loc.Text("progression.management.build_research") : progression.ResearchBlock(Home, technology.id);
            StateText.text = reason;
            StartButton.interactable = technology != null && reason.Length == 0;
            RefreshDescription(technology?.Description ?? "");
        }
        private void StartResearch()
        {
            if (SelectedTechnologyId != null) staff.StartTechnology(Home, SelectedTechnologyId);
            Refresh();
        }
        private void RefreshProject()
        {
            var project = Home == null ? null : progression.ActiveProject(Home);
            float fraction = project == null ? 0 : Mathf.Clamp01(project.Work / Mathf.Max(.001f, project.Definition.workSeconds));
            ProgressFill.fillAmount = fraction;
            progressText.text = Loc.Format("research.view.progress", fraction * 100);
            CurrentProjectText.text = project == null ? Loc.Text("research.view.none") : project.Definition.DisplayName;
            projectStateText.text = project == null ? "" : Loc.Text(Home.IsOpen && Home.HiredCount > 0 ? "research.view.researching" : "research.view.paused");
            projectIcon.gameObject.SetActive(project != null);
            if (project != null) projectIcon.sprite = Catalog.IconFor(project.Definition.id);
        }
        private void ChangeDescription(int direction)
        { descriptionPage = Mathf.Clamp(descriptionPage + direction, 0, descriptionPages.Count - 1); ShowDescription(); }
        private void RefreshDescription(string description)
        {
            var text = DescriptionText;
            string signature = description + "|" + Loc.Revision + "|" + text.font.GetInstanceID() + "|" + text.fontSize + "|" + text.lineSpacing
                + "|" + text.fontStyle + "|" + text.horizontalOverflow + "|" + text.supportRichText
                + "|" + text.rectTransform.rect.size + "|" + text.pixelsPerUnit;
            if (descriptionSignature != signature)
            {
                descriptionSignature = signature; descriptionPage = 0; descriptionPages.Clear();
                string remaining = description;
                while (remaining.Length > 0)
                {
                    int low = 1, high = remaining.Length, count = 1;
                    while (low <= high)
                    {
                        int middle = (low + high) / 2;
                        if (FitsDescription(remaining.Substring(0, middle))) { count = middle; low = middle + 1; }
                        else high = middle - 1;
                    }
                    if (count < remaining.Length)
                    {
                        int whitespace = remaining.LastIndexOfAny(new[] { ' ', '\n', '\t' }, count - 1, count);
                        if (whitespace > count / 2) count = whitespace;
                        if (count > 1 && char.IsHighSurrogate(remaining[count - 1])) count--;
                    }
                    descriptionPages.Add(remaining.Substring(0, count).TrimEnd()); remaining = remaining.Substring(count).TrimStart();
                }
                if (descriptionPages.Count == 0) descriptionPages.Add("");
            }
            ShowDescription();
        }
        private bool FitsDescription(string value)
        {
            var text = DescriptionText; float ppu = Mathf.Max(.01f, text.pixelsPerUnit);
            var settings = text.GetGenerationSettings(new Vector2(text.rectTransform.rect.width, 0));
            settings.verticalOverflow = VerticalWrapMode.Overflow; settings.textAnchor = TextAnchor.UpperLeft;
            var generator = text.cachedTextGeneratorForLayout; generator.Populate(value, settings);
            float top = 0, bottom = 0;
            foreach (var vertex in generator.verts) { top = Mathf.Max(top, vertex.position.y); bottom = Mathf.Min(bottom, vertex.position.y); }
            return (top - bottom + 1) / ppu <= text.rectTransform.rect.height;
        }
        private void ShowDescription()
        {
            DescriptionText.text = descriptionPages[descriptionPage];
            bool pages = descriptionPages.Count > 1;
            previousDescription.gameObject.SetActive(pages); nextDescription.gameObject.SetActive(pages); descriptionPageText.gameObject.SetActive(pages);
            previousDescription.interactable = descriptionPage > 0; nextDescription.interactable = descriptionPage + 1 < descriptionPages.Count;
            descriptionPageText.text = Loc.Format("research.view.description_page", descriptionPage + 1, descriptionPages.Count);
        }
        public void Dispose() => UnityEngine.Object.Destroy(Root);
    }
}
