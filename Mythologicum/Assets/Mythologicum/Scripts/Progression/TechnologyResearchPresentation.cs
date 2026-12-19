using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Fixed categories, icon grid, selected-project details and workplace progress. Browsing never buys research.</summary>
    public sealed class TechnologyResearchPresentation : IDisposable
    {
        private readonly ParkProgression progression;
        private readonly StaffWorld staff;
        private readonly ParkEconomy economy;
        private readonly DatabaseScreen view;
        private readonly List<ParkBuildingRecord> centres = new List<ParkBuildingRecord>();
        private readonly List<ResearchCategoryDefinition> categories = new List<ResearchCategoryDefinition>();
        private readonly List<TechnologyDefinition> categoryItems = new List<TechnologyDefinition>();
        private readonly List<Button> categoryButtons = new List<Button>();
        private readonly List<string> categoryIds = new List<string>();
        private readonly List<KeyValuePair<TechnologyDefinition, Button>> itemButtons = new List<KeyValuePair<TechnologyDefinition, Button>>();
        private readonly List<Image> itemStatus = new List<Image>();
        private readonly RectTransform grid;
        private readonly Text centreText, researchersText, priceText, workText, fundsText, progressText, projectStateText, itemPagesText;
        private readonly Text descriptionPageText, categoryPageText;
        private readonly Image projectIcon;
        private readonly Text[] localizedLabels;
        private readonly Button previousDescription, nextDescription, previousCategories, nextCategories;
        private readonly List<string> descriptionPages = new List<string>();
        private bool navigationDirty = true, itemsDirty = true;
        private int catalogSignature, itemPage, categoryPage, descriptionPage;
        private string displayedTechnology, descriptionSignature;
        public GameObject Root => view != null ? view.gameObject : null;
        public bool IsOpen => Root != null && Root.activeSelf;
        public DatabaseScreen View => view;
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
        public int ItemPage => itemPage;
        public int ItemPageCount => Mathf.Max(1, (categoryItems.Count + PageSize - 1) / PageSize);
        private int PageSize => Mathf.Max(1, Catalog.gridColumns) * Mathf.Max(1, Catalog.gridRows);
        public TechnologyResearchPresentation(Canvas canvas, ParkProgression progression, StaffWorld staff, ParkEconomy economy, ResearchPresentationDefinition catalog = null)
        {
            this.progression = progression; this.staff = staff; this.economy = economy;
            Catalog = catalog != null ? catalog : ResearchPresentationDefinition.Current;
            view = DatabaseScreen.Create(canvas, "Technology research", "research.view.title", Close, Catalog.windowLayout ?? new DatabaseWindowLayout());
            var workplace = view.Card(view.Window, "Research workplace", Catalog.centreRect, view.Definition.background);
            var centreHeading = Label(workplace, "Research centre heading", new Rect(84, 0, 400, 26), view.Definition.smallSize, true);
            var staffHeading = Label(workplace, "Researchers heading", new Rect(620, 0, 360, 26), view.Definition.smallSize, true);
            var fundsHeading = Label(workplace, "Research funds heading", new Rect(1040, 0, 350, 26), view.Definition.smallSize, true);
            Loc.Set(centreHeading, "research.view.workplace_heading"); Loc.Set(staffHeading, "research.view.researchers_heading"); Loc.Set(fundsHeading, "ui.park.metric.funds");
            centreHeading.color = staffHeading.color = fundsHeading.color = view.Definition.gold;
            centreText = Label(workplace, "Research centre status", new Rect(84, 24, 400, 36), view.Definition.bodySize, true);
            PreviousCentreButton = Arrow(workplace, "Previous research centre", new Rect(12, 10, 64, 40), -1, () => ChangeCentre(-1));
            NextCentreButton = Arrow(workplace, "Next research centre", new Rect(496, 10, 64, 40), 1, () => ChangeCentre(1));
            researchersText = Label(workplace, "Researchers count", new Rect(620, 24, 360, 36), view.Definition.bodySize, true);
            fundsText = Label(workplace, "Research funds", new Rect(1040, 24, 350, 36), view.Definition.bodySize, true);
            foreach (float x in new[] { 590f, 1010f })
            {
                var separator = view.Picture(workplace, "Workplace information divider", new Rect(x, 10, 1, 40), null);
                separator.color = view.Definition.gold; separator.preserveAspect = false;
            }
            view.SectionHeading(view.Window, "Research categories heading", new Rect(32, 204, 230, 44), "research.view.categories");
            view.Card(view.Content, "Research icons card", Catalog.iconsCardRect, background: false);
            var details = view.Card(view.Content, "Selected research details card", Catalog.detailsCardRect, background: false);
            SelectionTitleText = view.SectionHeading(details, "Selected technology", new Rect(18, 14, Catalog.detailsCardRect.width - 36, 50));
            view.SectionHeading(details, "Research overview heading", Detail(new Rect(384, 70, 758, 44)), "ui.encyclopedia.creature.overview");
            grid = ManagementWidgets.Rect(view.Content, "Research icon grid", Catalog.gridRect.position, Catalog.gridRect.size);
            DescriptionText = Label(details, "Research description", Detail(Catalog.descriptionRect));
            UILayoutElement.Attach(DescriptionText.rectTransform).RefreshLayout = RefreshDescription;
            var descriptionArea = Detail(Catalog.descriptionRect);
            previousDescription = Arrow(details, "Previous research description", new Rect(descriptionArea.x, descriptionArea.yMax + 6, 60, 32), -1, () => ChangeDescription(-1));
            nextDescription = Arrow(details, "Next research description", new Rect(descriptionArea.xMax - 60, descriptionArea.yMax + 6, 60, 32), 1, () => ChangeDescription(1));
            descriptionPageText = Label(details, "Research description page", new Rect(descriptionArea.x + 70, descriptionArea.yMax + 6, descriptionArea.width - 140, 32), 19, true);
            view.SectionHeading(details, "Research availability heading", Detail(new Rect(384, 372, 758, 44)), "research.view.availability");
            StateText = Label(details, "Research requirements", Detail(new Rect(384, 416, 758, 36)), view.Definition.smallSize, true);
            var facts = view.Card(details, "Research facts card", Detail(new Rect(384, 456, 758, 64)));
            var costCaption = Label(facts, "Research cost heading", new Rect(12, 2, 355, 26), view.Definition.smallSize, true);
            var workCaption = Label(facts, "Research effort heading", new Rect(391, 2, 355, 26), view.Definition.smallSize, true);
            Loc.Set(costCaption, "research.view.cost"); Loc.Set(workCaption, "research.view.effort");
            costCaption.color = workCaption.color = view.Definition.gold;
            priceText = Label(facts, "Research price", new Rect(12, 30, 355, 32), view.Definition.smallSize, true);
            workText = Label(facts, "Research work", new Rect(391, 30, 355, 32), view.Definition.smallSize, true);
            StartButton = view.ActionButton(details, "Start research", Detail(new Rect(384, 532, 758, 46)), StartResearch);
            Loc.Set(StartButton.GetComponentInChildren<Text>(true), "park.progression_presentation.start_research");
            PreviousItemsButton = Arrow(view.Content, "Previous research items", new Rect(Catalog.gridRect.x, Catalog.gridRect.yMax + 12, 60, 32), -1, () => ChangeItems(-1));
            NextItemsButton = Arrow(view.Content, "Next research items", new Rect(Catalog.gridRect.xMax - 60, Catalog.gridRect.yMax + 12, 60, 32), 1, () => ChangeItems(1));
            itemPagesText = Label(view.Content, "Research items page", new Rect(Catalog.gridRect.x + 68, Catalog.gridRect.yMax + 12, Catalog.gridRect.width - 136, 32), 19, true);
            previousCategories = Arrow(view.Window, "Previous research categories", new Rect(32, 754, 60, 32), -1, () => ChangeCategories(-1));
            nextCategories = Arrow(view.Window, "Next research categories", new Rect(202, 754, 60, 32), 1, () => ChangeCategories(1));
            categoryPageText = Label(view.Window, "Research category page", new Rect(98, 754, 98, 32), 19, true);
            var current = view.Card(view.Window, "Current research project card", Catalog.projectRect, view.Definition.background);
            view.SectionHeading(current, "Now researching heading", new Rect(20, 0, 620, 48), "research.view.now_researching");
            projectIcon = view.Picture(current, "Current research icon", new Rect(24, 56, 56, 56), null); projectIcon.color = view.Definition.gold;
            CurrentProjectText = Label(current, "Current research project", new Rect(20, 48, 620, 70), view.Definition.headingSize, true);
            projectStateText = Label(current, "Current research state", new Rect(20, 88, 620, 30), view.Definition.smallSize, true);
            progressText = view.SectionHeading(current, "Current research progress", new Rect(692, 0, 692, 48), "research.view.progress_heading");
            var track = view.Card(current, "Research progress track", new Rect(692, 62, 692, 28));
            ProgressFill = view.Picture(track, "Research progress fill", new Rect(4, 4, 684, 20), view.Definition.progressPattern);
            ProgressFill.preserveAspect = false; ProgressFill.color = new Color(.40f, .90f, .73f);
            ProgressFill.type = Image.Type.Filled; ProgressFill.fillMethod = Image.FillMethod.Horizontal; ProgressFill.fillAmount = 0;
            localizedLabels = new[] { centreText, researchersText, centreHeading, staffHeading, fundsHeading, SelectionTitleText, StateText, priceText, workText, fundsText, CurrentProjectText, projectStateText, costCaption, workCaption, StartButton.GetComponentInChildren<Text>(true) };
        }
        private Rect Detail(Rect area) => new Rect(area.position - Catalog.detailsCardRect.position, area.size);
        private Text Label(Transform parent, string name, Rect area, int size = 0, bool centered = false)
        {
            var text = view.Label(parent, name, area, size);
            if (centered) text.alignment = TextAnchor.MiddleCenter;
            return text;
        }
        private Button Arrow(Transform parent, string name, Rect area, int direction, Action action)
        {
            var button = view.ActionButton(parent, name, area, action);
            button.GetComponentInChildren<Text>(true).text = direction < 0 ? "<" : ">"; return button;
        }
        public void Open(ParkBuildingRecord building = null)
        { if (building != null) Home = building; view.Open(); Refresh(); }
        public void Close() { if (view != null) view.Close(); }
        private void ResolveCentre()
        {
            centres.Clear(); staff.Buildings.Refresh();
            foreach (var building in staff.Buildings.Records) if (building.Footprint.Definition.kind == BuildingKind.ResearchCentre) centres.Add(building);
            if (centres.Contains(Home)) return;
            Home = null; int best = -1;
            foreach (var building in centres)
            {
                int score = (building.IsOpen ? 100 : 0) + (building.HiredCount > 0 ? 20 : 0) + (progression.ActiveProject(building) == null ? 1 : 0);
                if (score > best) { Home = building; best = score; }
            }
        }
        private void ChangeCentre(int direction)
        { ResolveCentre(); if (centres.Count > 0) Home = centres[(centres.IndexOf(Home) + direction + centres.Count) % centres.Count]; Refresh(); }
        private void SelectCategory(string id)
        {
            if (progression.GuidedChoices != null && (string.IsNullOrEmpty(progression.GuidedChoices.Technology) || Catalog.CategoryFor(progression.GuidedChoices.Technology).id != id)) return;
            if (SelectedCategoryId != id) { SelectedCategoryId = id; SelectedTechnologyId = null; itemPage = 0; itemsDirty = true; }
            Refresh();
        }
        private void ChangeCategories(int direction)
        { categoryPage = Mathf.Clamp(categoryPage + direction, 0, Mathf.Max(0, (categories.Count - 1) / Mathf.Max(1, Catalog.categoriesPerPage))); navigationDirty = true; Refresh(); }
        private void ChangeItems(int direction)
        { itemPage = Mathf.Clamp(itemPage + direction, 0, ItemPageCount - 1); itemsDirty = true; Refresh(); }
        private void RebuildNavigation()
        {
            categories.Clear();
            if (Catalog.categories != null) foreach (var category in Catalog.categories)
                if (category != null && HasItems(category.id) && !categories.Exists(c => c.id == category.id)) categories.Add(category);
            foreach (var technology in progression.Rules.technologies)
            { if(technology.legacyOnly) continue; var category = Catalog.CategoryFor(technology.id); if (!categories.Exists(c => c.id == category.id)) categories.Add(category); }
            if (!string.IsNullOrEmpty(progression.GuidedChoices?.Technology))
                categoryPage = Mathf.Max(0, categories.FindIndex(c => c.id == Catalog.CategoryFor(progression.GuidedChoices.Technology).id)) / Mathf.Max(1, Catalog.categoriesPerPage);
            if (!categories.Exists(c => c.id == SelectedCategoryId))
            { SelectedCategoryId = categories.Count > 0 ? categories[0].id : null; SelectedTechnologyId = null; itemPage = 0; }
            ManagementWidgets.Clear(view.Navigation); categoryButtons.Clear(); categoryIds.Clear();
            int capacity = Mathf.Max(1, Catalog.categoriesPerPage), pages = Mathf.Max(1, (categories.Count + capacity - 1) / capacity);
            categoryPage = Mathf.Clamp(categoryPage, 0, pages - 1);
            float row = Mathf.Min(72, view.Navigation.rect.height / capacity);
            for (int i = categoryPage * capacity; i < Mathf.Min(categories.Count, (categoryPage + 1) * capacity); i++)
            {
                var category = categories[i]; string id = category.id;
                var button = view.ActionButton(view.Navigation, "Research category " + id, new Rect(0, (i % capacity) * row, view.Navigation.rect.width, row - 12), () => SelectCategory(id));
                var text = button.GetComponentInChildren<Text>(true); text.text = category.DisplayName;
                text.font = LocalizationFonts.For(view.Definition.font, text.text);
                text.resizeTextForBestFit = true; text.resizeTextMinSize = 16; text.resizeTextMaxSize = view.Definition.navigationSize;
                categoryButtons.Add(button); categoryIds.Add(id);
            }
            PageControls(previousCategories, nextCategories, categoryPageText, categoryPage, pages);
            navigationDirty = false; itemsDirty = true;
        }
        private bool HasItems(string category)
        { foreach (var technology in progression.Rules.technologies) if (!technology.legacyOnly && Catalog.CategoryFor(technology.id).id == category) return true; return false; }
        private void RebuildItems()
        {
            categoryItems.Clear();
            foreach (var technology in progression.Rules.technologies)
                if (!technology.legacyOnly && Catalog.CategoryFor(technology.id).id == SelectedCategoryId) categoryItems.Add(technology);
            if (!string.IsNullOrEmpty(progression.GuidedChoices?.Technology))
                itemPage = Mathf.Max(0, categoryItems.FindIndex(t => t.id == progression.GuidedChoices.Technology)) / PageSize;
            itemPage = Mathf.Clamp(itemPage, 0, ItemPageCount - 1);
            if (!categoryItems.Exists(technology => technology.id == SelectedTechnologyId)) SelectedTechnologyId = categoryItems.Count > 0 ? categoryItems[0].id : null;
            ManagementWidgets.Clear(grid); itemButtons.Clear(); itemStatus.Clear();
            int columns = Mathf.Max(1, Catalog.gridColumns), rows = Mathf.Max(1, Catalog.gridRows);
            float gap = Mathf.Max(0, Catalog.tileGap), side = Mathf.Min((grid.rect.width - gap * (columns - 1)) / columns, (grid.rect.height - gap * (rows - 1)) / rows);
            side = Mathf.Max(16, side); float left = (grid.rect.width - columns * side - gap * (columns - 1)) * .5f;
            for (int i = itemPage * PageSize; i < Mathf.Min(categoryItems.Count, (itemPage + 1) * PageSize); i++)
            {
                var technology = categoryItems[i]; int cell = i % PageSize;
                var button = view.ActionButton(grid, "Research item " + technology.id, new Rect(left + cell % columns * (side + gap), cell / columns * (side + gap), side, side), () => { SelectedTechnologyId = technology.id; Refresh(); }, 8);
                button.GetComponentInChildren<Text>(true).enabled = false;
                float padding = Mathf.Clamp(Catalog.iconPadding, 0, side * .4f);
                var icon = view.Picture(button.transform, "Item icon", new Rect(padding, padding, side - 2 * padding, side - 2 * padding), Catalog.IconFor(technology.id));
                button.targetGraphic = icon;
                var status = view.Picture(button.transform, "Research status marker", new Rect(side - 14, side - 14, 10, 10), null); status.preserveAspect = false;
                UIHoverTooltip.Attach(button, technology.DisplayName);
                itemButtons.Add(new KeyValuePair<TechnologyDefinition, Button>(technology, button)); itemStatus.Add(status);
            }
            PageControls(PreviousItemsButton, NextItemsButton, itemPagesText, itemPage, ItemPageCount); itemsDirty = false;
        }
        private void PageControls(Button previous, Button next, Text caption, int page, int count)
        {
            bool visible = count > 1; previous.gameObject.SetActive(visible); next.gameObject.SetActive(visible); caption.gameObject.SetActive(visible);
            previous.interactable = page > 0; next.interactable = page + 1 < count;
            caption.text = Loc.Format("research.view.items_page", page + 1, count);
        }
        public void Refresh()
        {
            string guidedTechnology = progression.GuidedChoices?.Technology;
            if (!string.IsNullOrEmpty(guidedTechnology) && SelectedTechnologyId != guidedTechnology) {
                SelectedTechnologyId = guidedTechnology; SelectedCategoryId = Catalog.CategoryFor(guidedTechnology).id;
                navigationDirty = itemsDirty = true; itemPage = 0;
            }
            if (!IsOpen) return; ResolveCentre();
            int signature = Loc.Revision ^ Catalog.gridColumns ^ Catalog.gridRows * 31 ^ Catalog.categoriesPerPage * 1291;
            foreach (var technology in progression.Rules.technologies) signature = unchecked(signature * 397 ^ technology.id.GetHashCode() ^ Catalog.CategoryFor(technology.id).id.GetHashCode());
            if (signature != catalogSignature) { catalogSignature = signature; navigationDirty = true; }
            if (navigationDirty) RebuildNavigation();
            if (itemsDirty) RebuildItems();
            for (int i = 0; i < categoryButtons.Count; i++) {
                categoryButtons[i].interactable = progression.GuidedChoices == null || !string.IsNullOrEmpty(guidedTechnology) && categoryIds[i] == Catalog.CategoryFor(guidedTechnology).id;
                ((ArtDecoPatternButton)categoryButtons[i]).SetChosen(categoryIds[i] == SelectedCategoryId);
            }
            for (int i = 0; i < itemButtons.Count; i++)
            {
                var technology = itemButtons[i].Key;
                bool completed = progression.Completed(technology.id), chosen = technology.id == SelectedTechnologyId;
                bool unlocked = progression.ResearchBlock(Home, technology.id).Length == 0;
                var button = (ArtDecoPatternButton)itemButtons[i].Value;
                button.interactable = progression.AllowsResearchChoice(technology.id);
                button.SetNormalTextColor(completed ? Catalog.completedColor : unlocked ? view.Definition.gold : Catalog.lockedColor);
                button.SetChosen(chosen);
                itemStatus[i].gameObject.SetActive(completed); itemStatus[i].color = Catalog.completedColor;
            }
            bool multiple = centres.Count > 1; PreviousCentreButton.gameObject.SetActive(multiple); NextCentreButton.gameObject.SetActive(multiple);
            centreText.text = Home == null ? Loc.Text("progression.management.no_research_centre") : Loc.Format("ui.park.value.capacity", centres.IndexOf(Home) + 1, centres.Count);
            researchersText.text = Home == null ? "-" : Loc.Format("ui.park.value.capacity", Home.HiredCount, Home.Capacity);
            var selected = progression.Technology(SelectedTechnologyId);
            SelectionTitleText.text = selected?.DisplayName ?? Loc.Text("research.view.title");
            priceText.text = selected == null ? "" : Loc.Format("research.view.price", selected.cost);
            workText.text = selected == null ? "" : Loc.Format("research.view.effort_value", selected.workSeconds);
            string reason = selected == null ? Loc.Text("research.view.empty") : Home == null ? Loc.Text("progression.management.build_research") : progression.ResearchBlock(Home, selected.id);
            StateText.text = reason.Length > 0 ? reason : Loc.Text("research.view.ready"); StartButton.interactable = selected != null && reason.Length == 0;
            fundsText.text = Loc.Format("research.view.funds", economy.Balance);
            RefreshDescription();
            var active = Home == null ? null : progression.ActiveProject(Home);
            float fraction = active == null ? 0 : Mathf.Clamp01(active.Work / Mathf.Max(.001f, active.Definition.workSeconds));
            ProgressFill.fillAmount = fraction; Loc.Set(progressText, "research.view.progress_heading");
            CurrentProjectText.text = active == null ? Loc.Text("research.view.none") : active.Definition.DisplayName;
            CurrentProjectText.rectTransform.anchoredPosition = new Vector2(20, -48);
            CurrentProjectText.rectTransform.sizeDelta = new Vector2(620, 70);
            projectStateText.gameObject.SetActive(false);
            projectIcon.gameObject.SetActive(false);
            if(active!=null&&(!Home.IsOpen||Home.HiredCount==0))CurrentProjectText.text+="\n"+Loc.Text("research.view.paused");
            foreach (var text in localizedLabels)
                text.font = LocalizationFonts.For(view.Definition.font, text.text);
        }
        private void RefreshDescription()
        {
            if (DescriptionText == null || !IsOpen) return;
            string report = progression.Technology(SelectedTechnologyId)?.Description ?? "";
            DescriptionText.font = LocalizationFonts.For(view.Definition.font, report);
            string signature = UIReportPages.Signature(DescriptionText, report);
            if (signature == descriptionSignature && displayedTechnology == SelectedTechnologyId) return;
            bool changedSelection = displayedTechnology != SelectedTechnologyId;
            descriptionSignature = signature; displayedTechnology = SelectedTechnologyId;
            UIReportPages.Split(DescriptionText, report, descriptionPages, true);
            descriptionPage = changedSelection ? 0 : Mathf.Clamp(descriptionPage, 0, descriptionPages.Count - 1); ShowDescription();
        }
        private void ChangeDescription(int direction)
        { descriptionPage = Mathf.Clamp(descriptionPage + direction, 0, descriptionPages.Count - 1); ShowDescription(); }
        private void ShowDescription()
        {
            DescriptionText.text = descriptionPages[descriptionPage];
            PageControls(previousDescription, nextDescription, descriptionPageText, descriptionPage, descriptionPages.Count);
        }
        private void StartResearch() { if (SelectedTechnologyId != null) staff.StartTechnology(Home, SelectedTechnologyId); Refresh(); }
        public void Dispose() { if (view != null) UnityEngine.Object.Destroy(view.gameObject); }
    }
}
