using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Expandable research catalogue in the common database frame. Browsing never purchases research.</summary>
    public sealed class TechnologyResearchPresentation : IDisposable
    {
        private readonly ParkProgression progression;
        private readonly StaffWorld staff;
        private readonly ParkEconomy economy;
        private readonly DatabaseScreen view;
        private readonly List<ParkBuildingRecord> centres = new List<ParkBuildingRecord>();
        private readonly List<Button> categoryButtons = new List<Button>();
        private readonly List<string> categoryIds = new List<string>();
        private readonly List<KeyValuePair<TechnologyDefinition, Button>> itemButtons = new List<KeyValuePair<TechnologyDefinition, Button>>();
        private readonly Text centreText, priceText, workText, fundsText, progressText, projectStateText;
        private readonly Image selectionIcon, projectIcon;
        private bool expanded = true, navigationDirty = true;
        private int catalogSignature;
        private string displayedTechnology;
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
        public int ItemPage => 0;
        public int ItemPageCount => 1;
        public TechnologyResearchPresentation(Canvas canvas, ParkProgression progression, StaffWorld staff, ParkEconomy economy, ResearchPresentationDefinition catalog = null)
        {
            this.progression = progression; this.staff = staff; this.economy = economy; Catalog = catalog != null ? catalog : ResearchPresentationDefinition.Current;
            view = DatabaseScreen.Create(canvas, "Technology research", "research.view.title", Close);
            SelectionTitleText = view.Label(view.Content, "Selected technology", new Rect(0, 16, 630, 54), view.Definition.headingSize); SelectionTitleText.alignment = TextAnchor.MiddleCenter;
            view.Banner(view.Content, new Rect(0, 90, 630, 96));
            selectionIcon = view.Picture(view.Content, "Selected research icon", new Rect(251, 74, 128, 128), null); selectionIcon.color = view.Definition.gold;
            DescriptionText = view.Label(view.Content, "Research description", new Rect(12, 234, 606, 260));
            StateText = view.Label(view.Content, "Research requirements", new Rect(12, 516, 606, 76), view.Definition.smallSize);
            priceText = view.Label(view.Content, "Research price", new Rect(12, 608, 280, 40), view.Definition.smallSize);
            workText = view.Label(view.Content, "Research work", new Rect(306, 608, 312, 40), view.Definition.smallSize);
            StartButton = view.Button(view.Content, "Start research", new Rect(12, 654, 606, 46), StartResearch);
            Loc.Set(StartButton.GetComponentInChildren<Text>(true), "park.progression_presentation.start_research");
            fundsText = view.Label(view.Content, "Research funds", new Rect(12, 704, 606, 30), view.Definition.smallSize); fundsText.alignment = TextAnchor.MiddleRight;
            projectIcon = view.Picture(view.Content, "Current research icon", new Rect(12, 752, 42, 42), null); projectIcon.color = view.Definition.gold;
            CurrentProjectText = view.Label(view.Content, "Current research project", new Rect(66, 740, 552, 36), view.Definition.smallSize);
            projectStateText = view.Label(view.Content, "Current research state", new Rect(66, 776, 552, 24), 19);
            progressText = view.Label(view.Content, "Current research progress", new Rect(12, 800, 606, 30), 19);
            var track = view.Picture(view.Content, "Research progress track", new Rect(12, 830, 606, 6), null); track.color = view.Definition.gold; track.preserveAspect = false;
            ProgressFill = view.Picture(track.transform, "Research progress fill", new Rect(0, 0, 606, 6), view.Definition.progressPattern);
            ProgressFill.preserveAspect = false; ProgressFill.color = new Color(.40f, .90f, .73f); ProgressFill.type = Image.Type.Filled; ProgressFill.fillMethod = Image.FillMethod.Horizontal; ProgressFill.fillAmount = 0;
            centreText = view.Label(view.Navigation, "Research centre status", new Rect(0, 0, 248, 76), view.Definition.smallSize);
            PreviousCentreButton = view.Button(view.Navigation, "Previous research centre", new Rect(10, 78, 70, 32), () => ChangeCentre(-1), view.Definition.previous);
            NextCentreButton = view.Button(view.Navigation, "Next research centre", new Rect(168, 78, 70, 32), () => ChangeCentre(1), view.Definition.next);
            // Obsolete grid paging API remains hidden; the navigation catalogue now shows every item.
            PreviousItemsButton = view.Button(view.Window, "Previous research items", new Rect(0, 0, 32, 32), null);
            NextItemsButton = view.Button(view.Window, "Next research items", new Rect(0, 0, 32, 32), null);
            PreviousItemsButton.gameObject.SetActive(false); NextItemsButton.gameObject.SetActive(false);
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
            expanded = SelectedCategoryId == id ? !expanded : true;
            if (SelectedCategoryId != id) { SelectedCategoryId = id; SelectedTechnologyId = null; }
            navigationDirty = true; Refresh();
        }
        private void RebuildNavigation()
        {
            centreText.transform.SetParent(view.Window, false); PreviousCentreButton.transform.SetParent(view.Window, false); NextCentreButton.transform.SetParent(view.Window, false);
            ManagementWidgets.Clear(view.Navigation);
            centreText.transform.SetParent(view.Navigation, false); PreviousCentreButton.transform.SetParent(view.Navigation, false); NextCentreButton.transform.SetParent(view.Navigation, false);
            categoryButtons.Clear(); categoryIds.Clear(); itemButtons.Clear();
            var populated = new List<ResearchCategoryDefinition>();
            if (Catalog.categories != null) foreach (var category in Catalog.categories)
                if (category != null && HasItems(category.id) && !populated.Exists(c => c.id == category.id)) populated.Add(category);
            foreach (var technology in progression.Rules.technologies)
            { var category = Catalog.CategoryFor(technology.id); if (!populated.Exists(c => c.id == category.id)) populated.Add(category); }
            if (!populated.Exists(c => c.id == SelectedCategoryId)) SelectedCategoryId = populated.Count > 0 ? populated[0].id : null;
            float y = 124;
            foreach (var category in populated)
            {
                string id = category.id;
                var button = view.Button(view.Navigation, "Research category " + id, new Rect(0, y, 250, 48), () => SelectCategory(id));
                button.GetComponentInChildren<Text>(true).text = category.DisplayName + (id == SelectedCategoryId && expanded ? "  -" : "  +");
                categoryButtons.Add(button); categoryIds.Add(id); y += 52;
                if (id != SelectedCategoryId || !expanded) continue;
                foreach (var technology in progression.Rules.technologies)
                {
                    if (Catalog.CategoryFor(technology.id).id != id) continue;
                    var project = technology;
                    var item = view.Button(view.Navigation, "Research item " + project.id, new Rect(4, y, 246, 64), () => { SelectedTechnologyId = project.id; Refresh(); });
                    var label = item.GetComponentInChildren<Text>(true); label.text = project.DisplayName;
                    var icon = view.Picture(item.transform, "Item icon", new Rect(26, 15, 32, 32), Catalog.IconFor(project.id)); icon.color = view.Definition.gold;
                    view.SelectRow(item, project.id == SelectedTechnologyId); label.rectTransform.offsetMin = new Vector2(68, 2);
                    itemButtons.Add(new KeyValuePair<TechnologyDefinition, Button>(project, item)); y += 68;
                }
            }
            view.NavigationHeight(y + 8); navigationDirty = false;
        }
        private bool HasItems(string category)
        { foreach (var technology in progression.Rules.technologies) if (Catalog.CategoryFor(technology.id).id == category) return true; return false; }
        public void Refresh()
        {
            if (!IsOpen) return; ResolveCentre();
            int signature = Loc.Revision;
            foreach (var technology in progression.Rules.technologies) signature = unchecked(signature * 397 ^ technology.id.GetHashCode());
            if (signature != catalogSignature) { catalogSignature = signature; navigationDirty = true; }
            if (navigationDirty) RebuildNavigation();
            if (SelectedTechnologyId == null || Catalog.CategoryFor(SelectedTechnologyId).id != SelectedCategoryId)
                foreach (var technology in progression.Rules.technologies) if (Catalog.CategoryFor(technology.id).id == SelectedCategoryId) { SelectedTechnologyId = technology.id; break; }
            foreach (var pair in itemButtons) view.SelectRow(pair.Value, pair.Key.id == SelectedTechnologyId);
            bool multiple = centres.Count > 1; PreviousCentreButton.gameObject.SetActive(multiple); NextCentreButton.gameObject.SetActive(multiple);
            centreText.text = Home == null ? Loc.Text("progression.management.no_research_centre") : Loc.Format("research.view.centre", centres.IndexOf(Home) + 1, centres.Count, Home.HiredCount, Home.Capacity);
            var selected = progression.Technology(SelectedTechnologyId);
            SelectionTitleText.text = selected?.DisplayName ?? Loc.Text("research.view.title"); selectionIcon.sprite = Catalog.IconFor(SelectedTechnologyId); selectionIcon.gameObject.SetActive(selected != null);
            priceText.text = selected == null ? "" : Loc.Format("research.view.price", selected.cost); workText.text = selected == null ? "" : Loc.Format("research.view.work", selected.workSeconds);
            string reason = selected == null ? Loc.Text("research.view.empty") : Home == null ? Loc.Text("progression.management.build_research") : progression.ResearchBlock(Home, selected.id);
            StateText.text = reason; StartButton.interactable = selected != null && reason.Length == 0;
            fundsText.text = Loc.Format("research.view.funds", economy.Balance);
            view.SetReport(DescriptionText, selected?.Description ?? "", displayedTechnology != SelectedTechnologyId); displayedTechnology = SelectedTechnologyId;
            var active = Home == null ? null : progression.ActiveProject(Home);
            float fraction = active == null ? 0 : Mathf.Clamp01(active.Work / Mathf.Max(.001f, active.Definition.workSeconds));
            ProgressFill.fillAmount = fraction; progressText.text = Loc.Format("research.view.progress", fraction * 100);
            CurrentProjectText.text = active == null ? Loc.Text("research.view.none") : active.Definition.DisplayName;
            projectStateText.text = active == null ? "" : Loc.Text(Home.IsOpen && Home.HiredCount > 0 ? "research.view.researching" : "research.view.paused");
            projectIcon.gameObject.SetActive(active != null); if (active != null) projectIcon.sprite = Catalog.IconFor(active.Definition.id);
        }
        private void StartResearch() { if (SelectedTechnologyId != null) staff.StartTechnology(Home, SelectedTechnologyId); Refresh(); }
        public void Dispose() { if (view != null) UnityEngine.Object.Destroy(view.gameObject); }
    }
}
