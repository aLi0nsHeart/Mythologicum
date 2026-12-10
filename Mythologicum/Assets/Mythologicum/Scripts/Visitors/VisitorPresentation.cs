using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Guest identity, intent and satisfaction, with paginated Editor diagnostics.</summary>
    public sealed class VisitorPresentation : IDisposable
    {
        private readonly GameObject panel, normalRoot, developerDetailsRoot;
        private readonly Text details, developerDetails, pageLabel;
        private readonly CreaturePopupPresentation frame;
        private readonly List<string> infoPages = new List<string>(), developerPages = new List<string>();
        private VisitorAgent selected;
        private bool inspecting = true, developerView;
        private string infoSignature, developerSignature;
        public RectTransform PanelRect => (RectTransform)panel.transform;
        public GameObject InfoRoot => normalRoot;
        public Text InfoText => details;
        public GameObject DeveloperDetailsRoot => developerDetailsRoot;
        public Text DeveloperDetailsText => developerDetails;
        public Button DeveloperTabButton { get; }
        public Button PreviousDetailsButton { get; }
        public Button NextDetailsButton { get; }
        public Button PreviousInfoButton => PreviousDetailsButton;
        public Button NextInfoButton => NextDetailsButton;
        public int DetailsPage { get; private set; }
        public int DetailsPageCount => developerPages.Count;
        public int InfoPage { get; private set; }
        public int InfoPageCount => infoPages.Count;
        public int Page => developerView ? DetailsPage : InfoPage;
        public int PageCount => developerView ? DetailsPageCount : InfoPageCount;
        public bool DeveloperView => developerView;

        public VisitorPresentation(Canvas canvas, Font font, VisitorWorld world, ParkEconomy economy)
        {
            panel = new GameObject("Visitor needs", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24, -24);
            frame = CreaturePopupPresentation.Attach(panel, PortraitInspectionSubject.Visitor);
            var content = frame.Content;
            var title = Label(frame.Header, "Visitor name", Vector2.zero, Vector2.one, frame.Definition.titleFontSize);
            Loc.Set(title, "visitor.name");
            title.rectTransform.anchorMin = Vector2.zero; title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(8, 4); title.rectTransform.offsetMax = new Vector2(-8, -4);
            title.alignment = TextAnchor.MiddleCenter;
            title.resizeTextForBestFit = true; title.resizeTextMaxSize = title.fontSize; title.resizeTextMinSize = 18;

            normalRoot = ManagementWidgets.Rect(content, "Visitor information", Vector2.zero, new Vector2(350, 464)).gameObject;
            var infoHeading = Label(normalRoot.transform, "Visitor info heading", Vector2.zero, new Vector2(350, 32), frame.Definition.headingFontSize);
            Loc.Set(infoHeading, "creature.inspection.info_heading"); infoHeading.alignment = TextAnchor.MiddleCenter;
            details = Label(normalRoot.transform, "Selected visitor", new Vector2(10, 42),
                new Vector2(330, Mathf.Max(40, frame.InformationHeight - 58)), frame.Definition.bodyFontSize);
            developerDetailsRoot = ManagementWidgets.Rect(content, "Visitor developer report", Vector2.zero, new Vector2(350, 464)).gameObject;
            developerDetails = Label(developerDetailsRoot.transform, "Visitor diagnostic information", Vector2.zero, new Vector2(350, 462), 18);

            PreviousDetailsButton = ManagementWidgets.Button(content, "Previous visitor report", new Vector2(0, 488), new Vector2(36, 30), () => ChangePage(-1), 18);
            PreviousDetailsButton.GetComponentInChildren<Text>().text = "<";
            NextDetailsButton = ManagementWidgets.Button(content, "Next visitor report", new Vector2(160, 488), new Vector2(36, 30), () => ChangePage(1), 18);
            NextDetailsButton.GetComponentInChildren<Text>().text = ">";
            pageLabel = Label(content, "Visitor report page", new Vector2(44, 488), new Vector2(108, 30), 17);
            pageLabel.alignment = TextAnchor.MiddleCenter;
            DeveloperTabButton = ManagementWidgets.Button(content, "Visitor developer details", new Vector2(214, 488), new Vector2(136, 30),
                () => ShowDeveloperDetails(!developerView), 16);
            frame.StyleButton(PreviousDetailsButton); frame.StyleButton(NextDetailsButton); frame.StyleButton(DeveloperTabButton);
            DeveloperMode.Changed += DeveloperChanged;
            panel.SetActive(false);
        }

        private Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
        {
            var label = ManagementWidgets.Label(parent, name, position, size, fontSize);
            frame.StyleLabel(label, fontSize); label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            return label;
        }

        public void Select(VisitorAgent visitor)
        {
            if (selected != visitor)
            {
                developerView = false; InfoPage = DetailsPage = 0;
                infoSignature = developerSignature = null;
            }
            selected = visitor; Refresh();
        }

        public void SetInspecting(bool value) { inspecting = value; Refresh(); }
        public void ShowDeveloperDetails(bool show) { developerView = show && DeveloperMode.Enabled; Refresh(); }

        private void DeveloperChanged(bool enabled)
        {
            if (!enabled)
            {
                developerView = false;
                developerDetailsRoot.SetActive(false); normalRoot.SetActive(true);
            }
            Refresh();
        }

        public void Refresh()
        {
            if (panel == null) return;
            bool show = inspecting && selected != null && selected.Actor != null && selected.Actor.Alive;
            panel.SetActive(show); if (!show) return;
            frame.RefreshLayout();
            if (!DeveloperMode.Enabled) developerView = false;
            normalRoot.SetActive(!developerView); developerDetailsRoot.SetActive(developerView);
            frame.ShowDeveloperDetails(developerView);
            DeveloperTabButton.gameObject.SetActive(DeveloperMode.Enabled);
            DeveloperTabButton.GetComponentInChildren<Text>().text = Loc.Text(developerView ? "amenity.ui.back" : "amenity.ui.developer");
            if (developerView)
            {
                RefreshPages(developerDetails, DetailedReport(), developerPages, ref developerSignature);
                DetailsPage = Mathf.Clamp(DetailsPage, 0, Math.Max(0, developerPages.Count - 1));
                developerDetails.text = developerPages[DetailsPage];
            }
            else
            {
                var profile = selected.TypeSettings;
                string type = profile != null ? profile.DisplayName : Loc.Text("visitor.info.general_type");
                string interests = profile != null ? profile.Description : Loc.Text("visitor.info.general_interests");
                string report = Loc.Format("visitor.inspection.summary", type, interests,
                    Loc.Enum(selected.Activity), selected.Mood.Satisfaction, selected.Status);
                if (!string.IsNullOrEmpty(selected.PriceComplaint)) report += "\n" + selected.PriceComplaint;
                RefreshPages(details, report, infoPages, ref infoSignature);
                InfoPage = Mathf.Clamp(InfoPage, 0, Math.Max(0, infoPages.Count - 1));
                details.text = infoPages[InfoPage];
            }
            RefreshPager();
            frame.RefreshFonts();
        }

        private static void RefreshPages(Text text, string report, List<string> pages, ref string signature)
        {
            string next = UIReportPages.Signature(text, report);
            if (signature == next) return;
            signature = next; UIReportPages.Split(text, report, pages);
        }

        private void ChangePage(int direction)
        {
            if (developerView) DetailsPage = Mathf.Clamp(DetailsPage + direction, 0, Math.Max(0, DetailsPageCount - 1));
            else InfoPage = Mathf.Clamp(InfoPage + direction, 0, Math.Max(0, InfoPageCount - 1));
            Refresh();
        }

        private void RefreshPager()
        {
            bool paging = PageCount > 1;
            PreviousDetailsButton.gameObject.SetActive(paging); NextDetailsButton.gameObject.SetActive(paging); pageLabel.gameObject.SetActive(paging);
            PreviousDetailsButton.interactable = Page > 0; NextDetailsButton.interactable = Page + 1 < PageCount;
            pageLabel.text = Loc.Format("amenity.ui.page", Page + 1, PageCount);
        }

        private string DetailedReport()
        {
            CreatureAgent actor = selected.Actor;
            int seconds = Mathf.Max(0, Mathf.FloorToInt(selected.TimeInPark));
            var profile = selected.TypeSettings;
            string type = profile != null ? profile.DisplayName : Loc.Text("visitor.info.general_type");
            string interests = profile != null ? profile.Description : Loc.Text("visitor.info.general_interests");
            string report = Loc.Format("visitor.info.type", type, interests)
                + Loc.Format("visitor.info.needs", Loc.Enum(selected.Activity), selected.Mood.Satisfaction,
                    actor.Health.Current, actor.Health.Maximum, actor.Vitals.Hunger, actor.Vitals.Fear,
                    actor.Energy.Energy, seconds / 60, seconds % 60, 100f * (1f - selected.Mood.VisitProgress),
                    100f * selected.Mood.Willingness)
                + selected.Status + (string.IsNullOrEmpty(selected.PriceComplaint) ? "" : "\n" + selected.PriceComplaint);
            if (selected.Activity == VisitorActivity.Watching && selected.Watching != null && selected.Watching.Alive)
                report += Loc.Format("visitor.info.exhibit_interest", selected.Watching.Definition.DisplayName,
                    Mathf.Clamp01(selected.LastExhibitInterest) * 100f);
            if (selected.Type == VisitorType.Adventurers)
                report += Loc.Format("visitor.info.discoveries", selected.ObservedSpecies.Count, selected.ObservedOrigins.Count);
            if (!string.IsNullOrEmpty(selected.AttractionName))
                report += Loc.Format("attraction.visitor.info", selected.AttractionName, selected.AttractionInterest * 100f, selected.AttractionSecondsRemaining);
            return report + "\n" + Loc.Format("weather.visitor.refreshments", actor.Vitals.Thirst) + Loc.Text("visitor.info.deselect");
        }

        public void Dispose()
        {
            DeveloperMode.Changed -= DeveloperChanged;
            if (panel != null) UnityEngine.Object.Destroy(panel);
        }
    }
}
