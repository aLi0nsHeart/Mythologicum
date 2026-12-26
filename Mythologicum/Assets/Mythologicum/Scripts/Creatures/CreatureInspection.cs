using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Creature identity and actions, with paginated Editor diagnostics.</summary>
    public sealed partial class CreatureInspection : IDisposable
    {
        private readonly GameObject panel, normalRoot, developerDetailsRoot;
        private readonly Text title, text, pageLabel, retireLabel, sedateLabel, moveLabel;
        private readonly CreaturePopupPresentation frame;
        private readonly Button retireButton, sedateButton, moveButton, encyclopediaButton;
        private readonly List<string> detailsPages = new List<string>();
        private Action<CreatureAgent> retire, sedate, move;
        private Action<CreatureDefinition> encyclopedia;
        private Func<CreatureDefinition, bool> encyclopediaAvailable;
        private Func<bool> mercenariesAvailable, zookeepersAvailable;
        private Func<CreatureDefinition, string> researchNotes;
        private CreatureAgent selected;
        private bool inspecting = true, developerView;
        private string detailsSignature;
        public RectTransform PanelRect => (RectTransform)panel.transform;
        public GameObject InfoRoot => normalRoot;
        public PortraitInformation Information { get; }
        public GameObject DeveloperDetailsRoot => developerDetailsRoot;
        public Text DeveloperDetailsText => text;
        public Button RetireButton => retireButton;
        public CreatureAgent Selected => selected;
        public Button SedateButton => sedateButton;
        public Button MoveButton => moveButton;
        public Button EncyclopediaButton => encyclopediaButton;
        public Button DeveloperTabButton { get; }
        public Button PreviousDetailsButton { get; }
        public Button NextDetailsButton { get; }
        public int DetailsPage { get; private set; }
        public int DetailsPageCount => detailsPages.Count;
        public bool DeveloperView => developerView;
        public CreatureInspection(Canvas canvas, Font font)
        {
            panel = new GameObject("Creature needs", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24, -24);
            frame = CreaturePopupPresentation.Attach(panel);
            var content = frame.Content;
            title = Label(frame.Header, "Creature name", Vector2.zero, Vector2.one, frame.Definition.titleFontSize);
            title.rectTransform.anchorMin = Vector2.zero; title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(8, 4); title.rectTransform.offsetMax = new Vector2(-8, -4);
            title.alignment = TextAnchor.MiddleCenter;
            title.resizeTextForBestFit = true; title.resizeTextMaxSize = title.fontSize; title.resizeTextMinSize = 18;
            normalRoot = ManagementWidgets.Rect(content, "Creature information and actions", Vector2.zero, new Vector2(350, frame.FooterControlsY)).gameObject;
            Information = new PortraitInformation(frame, 2);
            Information.Add("territory", "portrait.fact.territory", 0);
            Information.Add("origin", "portrait.fact.origin", 0, 1);
            Information.Add("diet", "portrait.fact.diet", 1);
            Information.Add("habitat", "portrait.fact.habitat", 1, 1);
            Information.Add("activity", "portrait.fact.activity", 2);
            Information.Add("personality", "portrait.fact.personality", 2, 1);
            var actionsHeading = Label(normalRoot.transform, "Creature actions heading", new Vector2(0, frame.ActionsStart), new Vector2(350, 32), frame.Definition.headingFontSize);
            Loc.Set(actionsHeading, "creature.inspection.actions_heading"); actionsHeading.alignment = TextAnchor.MiddleCenter;
            encyclopediaButton = ActionButton(normalRoot.transform, "Creature encyclopedia", frame.ActionsStart + 44, () => encyclopedia?.Invoke(selected.Definition));
            retireButton = ActionButton(normalRoot.transform, "Retire", frame.ActionsStart + 100, () => retire?.Invoke(selected));
            sedateButton = ActionButton(normalRoot.transform, "Sedate", frame.ActionsStart + 156, () => sedate?.Invoke(selected));
            moveButton = ActionButton(normalRoot.transform, "Move", frame.ActionsStart + 212, () => move?.Invoke(selected));
            retireLabel = retireButton.GetComponentInChildren<Text>(); sedateLabel = sedateButton.GetComponentInChildren<Text>(); moveLabel = moveButton.GetComponentInChildren<Text>();
            developerDetailsRoot = ManagementWidgets.Rect(content, "Creature developer report", Vector2.zero, frame.Content.sizeDelta).gameObject;
            text = Label(developerDetailsRoot.transform, "Creature diagnostic information", Vector2.zero, new Vector2(350, frame.FooterControlsY - 18), 18);
            PreviousDetailsButton = ManagementWidgets.Button(developerDetailsRoot.transform, "Previous creature report", new Vector2(0, frame.FooterControlsY), new Vector2(36, 30), () => ChangeDetails(-1), 18);
            PreviousDetailsButton.GetComponentInChildren<Text>().text = "<";
            NextDetailsButton = ManagementWidgets.Button(developerDetailsRoot.transform, "Next creature report", new Vector2(160, frame.FooterControlsY), new Vector2(36, 30), () => ChangeDetails(1), 18);
            NextDetailsButton.GetComponentInChildren<Text>().text = ">";
            pageLabel = Label(developerDetailsRoot.transform, "Creature report page", new Vector2(44, frame.FooterControlsY), new Vector2(108, 30), 17); pageLabel.alignment = TextAnchor.MiddleCenter;
            DeveloperTabButton = ManagementWidgets.Button(content, "Creature developer details", new Vector2(214, frame.FooterControlsY), new Vector2(136, 30), () => ShowDeveloperDetails(!developerView), 16);
            frame.StyleButton(PreviousDetailsButton); frame.StyleButton(NextDetailsButton); frame.StyleButton(DeveloperTabButton);
            DeveloperMode.Changed += DeveloperChanged; panel.SetActive(false);
        }
        private Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
        {
            var label = ManagementWidgets.Label(parent, name, position, size, fontSize);
            frame.StyleLabel(label, fontSize); label.alignment = TextAnchor.UpperLeft; return label;
        }
        private Button ActionButton(Transform parent, string name, float y, Action clicked)
        {
            Button button = null;
            button = ManagementWidgets.Button(parent, name, new Vector2(0, y), new Vector2(350, 44), () =>
            {
                Refresh(); if (!button.interactable || selected == null || !selected.Alive) return;
                clicked(); Refresh();
            }, frame.Definition.actionFontSize);
            frame.StyleButton(button);
            return button;
        }
        public void ConfigureStaffActions(Action<CreatureAgent> retire, Action<CreatureAgent> sedate, Action<CreatureAgent> move)
        { this.retire = retire; this.sedate = sedate; this.move = move; Refresh(); }
        public void ConfigureStaffAvailability(Func<bool> mercenaries, Func<bool> zookeepers)
        { mercenariesAvailable = mercenaries; zookeepersAvailable = zookeepers; Refresh(); }
        public void ConfigureEncyclopedia(Action<CreatureDefinition> open, Func<CreatureDefinition, bool> available = null)
        { encyclopedia = open; encyclopediaAvailable = available; Refresh(); }
        public void ConfigureResearch(Func<CreatureDefinition, string> notes) { researchNotes = notes; detailsSignature = null; Refresh(); }
        public void Select(CreatureAgent agent)
        {
            if (selected != agent) { developerView = false; DetailsPage = 0; detailsSignature = null; }
            selected = agent; Refresh();
        }
        public void SetInspecting(bool value) { inspecting = value; if (panel != null) Refresh(); }
        public void ShowDeveloperDetails(bool show) { developerView = show && DeveloperMode.Enabled; Refresh(); }
        private void DeveloperChanged(bool enabled) { if (!enabled) developerView = false; Refresh(); }
        public void Refresh()
        {
            if (panel == null) return;
            bool show = inspecting && selected != null && selected.Alive; panel.SetActive(show); if (!show) return;
            frame.RefreshLayout(); if (!DeveloperMode.Enabled) developerView = false;
            title.text = selected.Definition.DisplayName;
            frame.ShowPortrait(selected.Definition, selected.VisualVariant);
            Information.Set("territory", selected.Territory);
            Information.Set("origin", selected.Definition.Origin);
            Information.Set("diet", Loc.Enum(selected.Definition.DietCategory));
            Information.Set("habitat", Loc.Enum(selected.Definition.HabitatCategory));
            Information.Set("activity", Loc.Enum(selected.Activity));
            Information.Set("personality", selected.Personality.Name);
            Information.RefreshLayout();
            DeveloperTabButton.gameObject.SetActive(DeveloperMode.Enabled);
            DeveloperTabButton.GetComponentInChildren<Text>().text = Loc.Text(developerView ? "amenity.ui.back" : "amenity.ui.developer");
            normalRoot.SetActive(!developerView); developerDetailsRoot.SetActive(developerView);
            frame.ShowDeveloperDetails(developerView);
            RefreshActions(); if (developerView) RefreshDetails(); frame.RefreshFonts();
        }
        private void RefreshActions()
        {
            bool controllable = !selected.ExternallyControlled && selected.CarriedBy == null && !selected.RetirementRequested;
            bool mercenaries = mercenariesAvailable?.Invoke() ?? false, keepers = zookeepersAvailable?.Invoke() ?? false;
            encyclopediaButton.interactable = encyclopedia != null && (encyclopediaAvailable?.Invoke(selected.Definition) ?? true);
            retireButton.interactable = controllable && retire != null && mercenaries;
            sedateButton.interactable = controllable && !selected.IsSedated && !selected.SedationRequested && sedate != null && keepers;
            moveButton.interactable = controllable && selected.IsSedated && move != null;
            Loc.Set(encyclopediaButton.GetComponentInChildren<Text>(), "creature.inspection.encyclopedia");
            Loc.Set(retireLabel, selected.RetirementRequested ? "creature.action.retire_queued" : "creature.action.retire");
            Loc.Set(sedateLabel, selected.IsSedated ? "creature.action.sedated" : selected.SedationRequested ? "creature.action.sedate_queued" : "creature.action.sedate");
            Loc.Set(moveLabel, selected.CarriedBy != null ? "creature.action.being_moved" : selected.MoveRequestedDestination.HasValue ? "creature.action.move_queued" : "creature.action.move");
            UIHoverTooltip.Attach(encyclopediaButton, Loc.Text(encyclopediaButton.interactable
                ? "creature.inspection.encyclopedia" : "creature.inspection.unavailable"));
            UIHoverTooltip.Attach(retireButton, !mercenaries ? Loc.Text("creature.inspection.no_mercenaries") : !retireButton.interactable ? Loc.Text("creature.inspection.unavailable") : Loc.Text("creature.action.retire"));
            UIHoverTooltip.Attach(sedateButton, !keepers ? Loc.Text("creature.inspection.no_zookeepers") : !sedateButton.interactable ? Loc.Text("creature.inspection.unavailable") : Loc.Text("creature.action.sedate"));
            UIHoverTooltip.Attach(moveButton, !selected.IsSedated ? Loc.Text("creature.inspection.must_sedate") : !moveButton.interactable ? Loc.Text("creature.inspection.unavailable") : Loc.Text("creature.action.move"));
        }
        private void RefreshDetails()
        {
            string report = DetailedReport(), signature = UIReportPages.Signature(text, report);
            if (signature != detailsSignature)
            { detailsSignature = signature; UIReportPages.Split(text, report, detailsPages); DetailsPage = Mathf.Clamp(DetailsPage, 0, Math.Max(0, detailsPages.Count - 1)); }
            ShowDetailsPage();
        }
        private void ChangeDetails(int direction)
        { DetailsPage = Mathf.Clamp(DetailsPage + direction, 0, Math.Max(0, detailsPages.Count - 1)); ShowDetailsPage(); }
        private void ShowDetailsPage()
        {
            if (detailsPages.Count == 0) return; text.text = detailsPages[DetailsPage]; bool paging = detailsPages.Count > 1;
            PreviousDetailsButton.gameObject.SetActive(paging); NextDetailsButton.gameObject.SetActive(paging); pageLabel.gameObject.SetActive(paging);
            PreviousDetailsButton.interactable = DetailsPage > 0; NextDetailsButton.interactable = DetailsPage + 1 < detailsPages.Count;
            pageLabel.text = Loc.Format("amenity.ui.page", DetailsPage + 1, detailsPages.Count);
        }
        public void Dispose() { DeveloperMode.Changed -= DeveloperChanged; if (panel != null) UnityEngine.Object.Destroy(panel); }
    }
}
