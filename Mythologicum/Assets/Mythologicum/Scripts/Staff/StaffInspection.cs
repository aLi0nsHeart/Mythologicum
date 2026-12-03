using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Selected employee identity, actual work and workplace navigation.</summary>
    public sealed class StaffInspection : IDisposable
    {
        private readonly GameObject panel, normalRoot, developerDetailsRoot;
        private readonly CreaturePopupPresentation frame;
        private readonly Text title, information, diagnostic, pageLabel;
        private readonly List<string> infoPages = new List<string>(), detailsPages = new List<string>();
        private StaffAgent selected;
        private Action<ParkBuildingRecord> openWorkplace;
        private Func<ParkBuildingRecord, bool> workplaceExists;
        private bool inspecting = true, developerView;
        private string infoSignature, detailsSignature;

        public RectTransform PanelRect => (RectTransform)panel.transform;
        public StaffAgent Selected => selected;
        public GameObject InfoRoot => normalRoot;
        public Text InfoText => information;
        public Button WorkplaceButton { get; }
        public GameObject DeveloperDetailsRoot => developerDetailsRoot;
        public Text DeveloperDetailsText => diagnostic;
        public Button DeveloperTabButton { get; }
        public Button PreviousDetailsButton { get; }
        public Button NextDetailsButton { get; }
        public int InfoPage { get; private set; }
        public int InfoPageCount => infoPages.Count;
        public int DetailsPage { get; private set; }
        public int DetailsPageCount => detailsPages.Count;
        public int Page => developerView ? DetailsPage : InfoPage;
        public int PageCount => developerView ? DetailsPageCount : InfoPageCount;
        public bool DeveloperView => developerView;

        public StaffInspection(Canvas canvas, Font font)
        {
            panel = new GameObject("Staff information", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24, -24);
            frame = CreaturePopupPresentation.Attach(panel, PortraitInspectionSubject.Staff);
            var content = frame.Content;

            title = Label(frame.Header, "Staff heading", Vector2.zero, Vector2.one, frame.Definition.titleFontSize);
            title.rectTransform.anchorMin = Vector2.zero; title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(8, 4); title.rectTransform.offsetMax = new Vector2(-8, -4);
            title.alignment = TextAnchor.MiddleCenter;
            title.resizeTextForBestFit = true; title.resizeTextMaxSize = title.fontSize; title.resizeTextMinSize = 18;

            normalRoot = ManagementWidgets.Rect(content, "Staff information and actions", Vector2.zero, new Vector2(350, 440)).gameObject;
            var infoHeading = Label(normalRoot.transform, "Staff info heading", Vector2.zero, new Vector2(350, 32), frame.Definition.headingFontSize);
            Loc.Set(infoHeading, "creature.inspection.info_heading"); infoHeading.alignment = TextAnchor.MiddleCenter;
            information = Label(normalRoot.transform, "Staff basic information", new Vector2(10, 42),
                new Vector2(330, Mathf.Max(40, frame.InformationHeight - 58)), frame.Definition.bodyFontSize);
            var actionsHeading = Label(normalRoot.transform, "Staff actions heading", new Vector2(0, frame.ActionsStart), new Vector2(350, 32), frame.Definition.headingFontSize);
            Loc.Set(actionsHeading, "creature.inspection.actions_heading"); actionsHeading.alignment = TextAnchor.MiddleCenter;
            WorkplaceButton = ManagementWidgets.Button(normalRoot.transform, "Go to workplace", new Vector2(0, frame.ActionsStart + 44),
                new Vector2(350, 44), () =>
                {
                    Refresh();
                    if (!Living || !WorkplaceButton.interactable) return;
                    openWorkplace?.Invoke(selected.Home);
                    Refresh();
                }, frame.Definition.actionFontSize);
            frame.StyleButton(WorkplaceButton);

            developerDetailsRoot = ManagementWidgets.Rect(content, "Staff developer report", Vector2.zero, new Vector2(350, 440)).gameObject;
            diagnostic = Label(developerDetailsRoot.transform, "Staff diagnostic information", Vector2.zero, new Vector2(350, 466), 18);

            PreviousDetailsButton = ManagementWidgets.Button(content, "Previous staff report", new Vector2(0, 488), new Vector2(36, 30), () => ChangePage(-1), 18);
            PreviousDetailsButton.GetComponentInChildren<Text>().text = "<";
            NextDetailsButton = ManagementWidgets.Button(content, "Next staff report", new Vector2(160, 488), new Vector2(36, 30), () => ChangePage(1), 18);
            NextDetailsButton.GetComponentInChildren<Text>().text = ">";
            pageLabel = Label(content, "Staff report page", new Vector2(44, 488), new Vector2(108, 30), 17);
            pageLabel.alignment = TextAnchor.MiddleCenter;
            DeveloperTabButton = ManagementWidgets.Button(content, "Staff developer details", new Vector2(214, 488),
                new Vector2(136, 30), () => ShowDeveloperDetails(!developerView), 16);
            frame.StyleButton(PreviousDetailsButton); frame.StyleButton(NextDetailsButton); frame.StyleButton(DeveloperTabButton);
            DeveloperMode.Changed += DeveloperChanged;
            panel.SetActive(false);
        }

        private bool Living => selected != null && selected.Actor != null && selected.Actor.Alive
            && selected.Actor.Health != null && selected.Actor.Health.Alive;
        private bool HasWorkplace => Living && selected.Home != null && (workplaceExists?.Invoke(selected.Home) ?? true);

        private Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
        {
            var label = ManagementWidgets.Label(parent, name, position, size, fontSize);
            frame.StyleLabel(label, fontSize); label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            return label;
        }

        public void ConfigureWorkplace(Action<ParkBuildingRecord> open, Func<ParkBuildingRecord, bool> exists)
        { openWorkplace = open; workplaceExists = exists; infoSignature = null; Refresh(); }

        public void Select(StaffAgent employee)
        {
            if (selected != employee)
            {
                developerView = false; InfoPage = DetailsPage = 0;
                infoSignature = detailsSignature = null;
            }
            selected = employee;
            Refresh();
        }

        public void SetInspecting(bool value) { inspecting = value; Refresh(); }
        public void ShowDeveloperDetails(bool show) { developerView = show && DeveloperMode.Enabled; Refresh(); }
        private void DeveloperChanged(bool enabled) { if (!enabled) developerView = false; Refresh(); }

        public void Refresh()
        {
            if (panel == null) return;
            bool show = inspecting && Living;
            panel.SetActive(show);
            if (!show) return;
            frame.RefreshLayout();
            if (!DeveloperMode.Enabled) developerView = false;
            Loc.Set(title, "staff.inspection.title");
            normalRoot.SetActive(!developerView); developerDetailsRoot.SetActive(developerView);
            frame.ShowDeveloperDetails(developerView);
            DeveloperTabButton.gameObject.SetActive(DeveloperMode.Enabled);
            DeveloperTabButton.GetComponentInChildren<Text>().text = Loc.Text(developerView ? "amenity.ui.back" : "amenity.ui.developer");
            WorkplaceButton.interactable = HasWorkplace && openWorkplace != null;
            Loc.Set(WorkplaceButton.GetComponentInChildren<Text>(), "staff.inspection.workplace");
            UIHoverTooltip.Attach(WorkplaceButton, Loc.Text(WorkplaceButton.interactable
                ? "staff.inspection.workplace" : "staff.inspection.no_workplace_hint"));
            if (developerView) RefreshDetails(); else RefreshInformation();
            ShowPage();
            frame.RefreshFonts();
        }

        private string WorkplaceName => HasWorkplace ? selected.Home.Footprint.Definition.DisplayName : Loc.Text("staff.inspection.no_workplace");

        private void RefreshInformation()
        {
            string report = Loc.Format("staff.inspection.info", Loc.Enum(selected.Role), Loc.Enum(selected.Task), selected.Status, WorkplaceName);
            string signature = UIReportPages.Signature(information, report);
            if (signature == infoSignature) return;
            infoSignature = signature;
            UIReportPages.Split(information, report, infoPages);
            InfoPage = Mathf.Clamp(InfoPage, 0, infoPages.Count - 1);
        }

        private void RefreshDetails()
        {
            var actor = selected.Actor;
            string target = selected.Target != null && selected.Target.Alive ? selected.Target.Definition.DisplayName : Loc.Text("staff.inspection.none");
            string destination = selected.Destination.HasValue
                ? Loc.Format("staff.inspection.cell", selected.Destination.Value.x, selected.Destination.Value.y)
                : actor.Goal.HasValue ? Loc.Format("staff.inspection.cell", actor.Goal.Value.x, actor.Goal.Value.y) : Loc.Text("staff.inspection.none");
            string report = Loc.Format("staff.inspection.diagnostics", Loc.Enum(selected.Role), Loc.Enum(selected.Task), selected.Status,
                WorkplaceName, target, actor.Health.Current, actor.Health.Maximum, actor.Vitals.Hunger, actor.Vitals.Fear,
                actor.Energy.Energy, actor.Energy.Exhaustion, actor.Cell.x, actor.Cell.y, destination,
                selected.DecisionTimer, selected.ActionTimer, selected.ShotTimer);
            string signature = UIReportPages.Signature(diagnostic, report);
            if (signature == detailsSignature) return;
            detailsSignature = signature;
            UIReportPages.Split(diagnostic, report, detailsPages);
            DetailsPage = Mathf.Clamp(DetailsPage, 0, detailsPages.Count - 1);
        }

        private void ChangePage(int direction)
        {
            if (developerView) DetailsPage = Mathf.Clamp(DetailsPage + direction, 0, Math.Max(0, detailsPages.Count - 1));
            else InfoPage = Mathf.Clamp(InfoPage + direction, 0, Math.Max(0, infoPages.Count - 1));
            ShowPage();
        }

        private void ShowPage()
        {
            if (developerView)
            { if (detailsPages.Count > 0) diagnostic.text = detailsPages[DetailsPage]; }
            else if (infoPages.Count > 0) information.text = infoPages[InfoPage];
            bool paging = PageCount > 1;
            PreviousDetailsButton.gameObject.SetActive(paging); NextDetailsButton.gameObject.SetActive(paging); pageLabel.gameObject.SetActive(paging);
            PreviousDetailsButton.interactable = Page > 0; NextDetailsButton.interactable = Page + 1 < PageCount;
            pageLabel.text = Loc.Format("amenity.ui.page", Page + 1, Math.Max(1, PageCount));
        }

        public void Dispose()
        {
            DeveloperMode.Changed -= DeveloperChanged;
            if (panel != null) UnityEngine.Object.Destroy(panel);
        }
    }
}
