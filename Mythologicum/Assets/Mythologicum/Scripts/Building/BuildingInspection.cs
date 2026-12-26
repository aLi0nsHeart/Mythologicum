using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    public sealed class AmenityInspectionRow
    {
        public string GroupId { get; internal set; }
        public Button PreviousButton { get; internal set; }
        public Button NextButton { get; internal set; }
        public Text ValueText { get; internal set; }
        public Text CaptionText { get; internal set; }
        public Text CostText { get; internal set; }
        public Image IconImage { get; internal set; }
        internal GameObject Root;
    }

    /// <summary>Immediate amenity choices and prices. Operating reports are paginated Editor developer tools.</summary>
    public sealed partial class BuildingInspection : IDisposable
    {
        private readonly GameObject panel, controls, previews, developerDetailsRoot;
        private readonly BuildingPopupPresentation frame;
        public BuildingPopupPresentation Presentation => frame;
        private readonly Text title, accounts, detailsPageText, optionsPageText, buildingIconCaption;
        private readonly Image buildingIcon;
        private readonly StaffWorld staff;
        private readonly SpeciesResearch research;
        private readonly CreatureDefinition[] species;
        private readonly List<AmenityInspectionRow> choiceRows = new List<AmenityInspectionRow>();
        private readonly List<GameObject> controlRows = new List<GameObject>();
        private readonly List<string> detailsPages = new List<string>();
        private readonly AmenityInspectionRow priceRow, personnelRow, studyRow, mercenaryTypeRow,speakerRow;
        private MercenaryType hiringType;
        private ParkBuildingRecord selected;
        private FenceWindowRecord selectedWindow;
        private FenceLayout windowLayout;
        private WaterTroughRecord selectedTrough;
        private WaterTroughConstruction troughOwner;
        private bool inspecting = true, developerView;
        private int rowsSignature = int.MinValue, optionsPage;
        private string detailsSignature;
        private Func<ParkBuildingRecord, int> attractionOccupancy;
        private Func<ParkBuildingRecord, string> attractionAvailability;
        private const int RowsPerPage = 3;

        public RectTransform PanelRect => (RectTransform)panel.transform;
        public IReadOnlyList<AmenityInspectionRow> ChoiceRows => choiceRows;
        public Button PriceDecreaseButton => priceRow.PreviousButton;
        public Button PriceIncreaseButton => priceRow.NextButton;
        public Text PriceText => priceRow.ValueText;
        public Text ProfitText { get; }
        public Button DeveloperTabButton { get; }
        public GameObject DeveloperDetailsRoot => developerDetailsRoot;
        public Text DeveloperDetailsText => accounts;
        public Button PreviousDetailsButton { get; }
        public Button NextDetailsButton { get; }
        public int DetailsPage { get; private set; }
        public int DetailsPageCount => detailsPages.Count;
        public Button PreviousOptionsButton { get; }
        public Button NextOptionsButton { get; }
        public Button StaffHireButton => personnelRow.NextButton;
        public Button StaffFireButton => personnelRow.PreviousButton;
        public Text StaffCountText => personnelRow.ValueText;
        public Button PreviousSpeciesButton => studyRow.PreviousButton;
        public Button NextSpeciesButton => studyRow.NextButton;
        public Text StudyNameText => studyRow.ValueText;
        public Text StatusText => buildingIconCaption;

        public BuildingInspection(Canvas canvas, Font font, StaffWorld staff, SpeciesResearch research, CreatureDefinition[] species)
        {
            this.staff = staff; this.research = research;
            // Study defaults, search, paging and expedition holding all use the public roster.
            this.species = Array.FindAll(species ?? Array.Empty<CreatureDefinition>(), item => item != null && item.active);
            panel = new GameObject("Building information", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 24);
            frame = BuildingPopupPresentation.Attach(panel, () => { Select(null); Camera.main?.GetComponent<IsometricCameraController>()?.StopFollowing(); });
            var content = ManagementWidgets.Rect(frame.Content, "Building controls", Vector2.zero, frame.Definition.contentRect.size);
            title = Label(frame.Header, "Building name", Vector2.zero, Vector2.one, 24);
            title.rectTransform.anchorMin = Vector2.zero; title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(8, 4); title.rectTransform.offsetMax = new Vector2(-8, -4);
            title.alignment = TextAnchor.MiddleCenter;
            controls = ManagementWidgets.Rect(content, "Amenity options", frame.Definition.optionsRect.position, frame.Definition.optionsRect.size).gameObject;
            previews = ManagementWidgets.Rect(content, "Building identity", frame.Definition.identityRect.position, frame.Definition.identityRect.size).gameObject;
            frame.AddEmblem(previews.transform);
            priceRow = Row(controls.transform, "Charge", () => ChangePrice(-1), () => ChangePrice(1));
            personnelRow = Row(controls.transform, "Personnel", Fire, Hire);
            studyRow = Row(controls.transform, "Study species", () => ChangeSpecies(-1), () => ChangeSpecies(1));
            mercenaryTypeRow = Row(controls.transform,"Mercenary type",ChangeMercenaryType,ChangeMercenaryType);
            speakerRow=Row(controls.transform,"Acoustic deterrent",()=>SetSpeaker(true),()=>SetSpeaker(false));
            priceRow.PreviousButton.name = "Decrease price"; priceRow.NextButton.name = "Increase price";
            personnelRow.PreviousButton.name = "Dismiss employee"; personnelRow.NextButton.name = "Hire employee";
            studyRow.PreviousButton.name = "Previous study species"; studyRow.NextButton.name = "Next study species";
            buildingIcon = MakeImage(previews.transform, "Amenity icon", frame.Definition.emblemRect.position + Vector2.one * 16, frame.Definition.emblemRect.size - Vector2.one * 32);
            buildingIcon.color = frame.Definition.gold;
            buildingIconCaption = Label(frame.StatusBadge, "Building operational status", Vector2.zero, frame.StatusBadge.sizeDelta, 18);
            buildingIconCaption.alignment = TextAnchor.MiddleCenter;
            PreviousOptionsButton = Arrow(content, "Previous building options", Vector2.zero, () => { optionsPage--; Refresh(); }, "<");
            NextOptionsButton = Arrow(content, "Next building options", new Vector2(34, 0), () => { optionsPage++; Refresh(); }, ">");
            optionsPageText = Label(content, "Building options page", new Vector2(76, 0), new Vector2(120, 28), 17);
            DeveloperTabButton = frame.ActionButton(content, "Building developer details", new Rect(568, 0, 136, 28), () => ShowDeveloperDetails(!developerView), 16);
            developerDetailsRoot = ManagementWidgets.Rect(content, "Building developer report", Vector2.zero, frame.Definition.contentRect.size).gameObject;
            accounts = Label(developerDetailsRoot.transform, "Operating accounts", new Vector2(0, 38), new Vector2(704, 190), 18);
            accounts.supportRichText = false;
            accounts.alignment = TextAnchor.UpperLeft;
            PreviousDetailsButton = Arrow(developerDetailsRoot.transform, "Previous building report", new Vector2(0, 236), () => ChangeDetails(-1), "<");
            NextDetailsButton = Arrow(developerDetailsRoot.transform, "Next building report", new Vector2(672, 236), () => ChangeDetails(1), ">");
            detailsPageText = Label(developerDetailsRoot.transform, "Building report page", new Vector2(40, 236), new Vector2(624, 28), 17);
            detailsPageText.alignment = TextAnchor.MiddleCenter;
            DeveloperTabButton.transform.SetAsLastSibling();
            var profitCaption = Label(frame.ProfitContent, "Building profit caption", new Vector2(16, 8), new Vector2(230, 38), 20);
            Loc.Set(profitCaption, "amenity.ui.profit_heading"); profitCaption.color = frame.Definition.gold;
            ProfitText = Label(frame.ProfitContent, "Building profit per minute", new Vector2(254, 5), new Vector2(434, 44), 28);
            ProfitText.alignment = TextAnchor.MiddleRight;
            CreateHoldingUI(content);
            CreateStudyPicker(content);
            DeveloperMode.Changed += DeveloperChanged;
            panel.SetActive(false);
        }

        private Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
        {
            var text = ManagementWidgets.Label(parent, name, position, size, fontSize);
            frame.StyleLabel(text, fontSize); return text;
        }
        private static Image MakeImage(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var image = ManagementWidgets.Rect(parent, name, position, size).gameObject.AddComponent<Image>();
            image.preserveAspect = true; image.raycastTarget = false;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); return image;
        }
        private Button Arrow(Transform parent, string name, Vector2 position, Action click, string caption, float width = 32)
        {
            var button = frame.ActionButton(parent, name, new Rect(position, new Vector2(width, 32)), click, 20);
            button.GetComponentInChildren<Text>().text = caption;
            button.GetComponentInChildren<Text>().verticalOverflow = VerticalWrapMode.Overflow;
            return button;
        }
        private AmenityInspectionRow Row(Transform parent, string name, Action previous, Action next)
        {
            float width = frame.Definition.optionsRect.width;
            var root = ManagementWidgets.Rect(parent, name + " controls", Vector2.zero, new Vector2(width, 76));
            var row = new AmenityInspectionRow { Root = root.gameObject };
            row.CaptionText = Label(root, name + " caption", Vector2.zero, new Vector2(width - 150, 26), 20);
            row.CaptionText.color = frame.Definition.gold;
            row.PreviousButton = frame.ActionButton(root, name + " previous", new Rect(0, 30, 48, 40), previous, 22);
            row.PreviousButton.GetComponentInChildren<Text>().text = "<";
            var backing = frame.Panel(root, name + " value surface", new Rect(56, 30, width - 112, 40), null, frame.Definition.recess);
            row.ValueText = Label(backing, name + " value", new Vector2(8, 2), new Vector2(width - 128, 36), 22);
            row.ValueText.alignment = TextAnchor.MiddleCenter;
            row.IconImage = MakeImage(backing, "Selected option icon", new Vector2(8, 4), new Vector2(32, 32)); row.IconImage.gameObject.SetActive(false);
            row.IconImage.color = frame.Definition.gold;
            row.NextButton = frame.ActionButton(root, name + " next", new Rect(width - 48, 30, 48, 40), next, 22);
            row.NextButton.GetComponentInChildren<Text>().text = ">";
            row.CostText = Label(root, name + " cost", new Vector2(width - 146, 0), new Vector2(146, 26), 17);
            row.CostText.alignment = TextAnchor.MiddleRight; return row;
        }

        public void Select(ParkBuildingRecord building)
        {
            if (selected != building || selectedWindow != null || selectedTrough != null) ResetView();
            selected = building; selectedWindow = null; selectedTrough = null;
            if (selected != null && selected.Footprint.Definition.kind == BuildingKind.ResearchCentre
                && staff.ResearchTarget(selected) == null && species.Length > 0) staff.SetResearchTarget(selected, species[0]);
            Refresh(); BringToFront();
        }
        public void SelectWindow(FenceWindowRecord window, FenceLayout layout)
        { ResetView(); selected = null; selectedTrough = null; selectedWindow = window; windowLayout = layout; Refresh(); BringToFront(); }
        public void SelectTrough(WaterTroughRecord trough, WaterTroughConstruction owner)
        { ResetView(); selected = null; selectedWindow = null; selectedTrough = trough; troughOwner = owner; Refresh(); BringToFront(); }
        private void BringToFront() { if (panel.activeSelf) panel.transform.SetAsLastSibling(); }
        private void ResetView()
        { rowsSignature = int.MinValue; DetailsPage = optionsPage = 0; detailsSignature = null; studyPickerOpen=false; }
        public void SetInspecting(bool value) { inspecting = value; Refresh(); }
        public void ConfigureAttractions(Func<ParkBuildingRecord, int> occupancy, Func<ParkBuildingRecord, string> availability)
        { attractionOccupancy = occupancy; attractionAvailability = availability; }
        private bool ValidSelection => selected != null ? staff.Buildings.Contains(selected)
            : selectedWindow != null ? windowLayout?.WindowAt(selectedWindow.Edge) == selectedWindow
            : selectedTrough != null && troughOwner != null && troughOwner.Contains(selectedTrough);
        private BuildingKind Kind => selected?.Footprint.Definition.kind ?? BuildingKind.ViewingWindow;
        private bool HasPrice => selectedWindow != null || selected != null && selected.Footprint.Definition.CanSetPrice;
        private float CurrentPrice => selectedWindow?.Price ?? selected?.Price ?? 0;
        public void Refresh()
        {
            if (panel == null) return;
            bool show = inspecting && ValidSelection; panel.SetActive(show); if (!show) return;
            frame.RefreshLayout();
            if (!DeveloperMode.Enabled) developerView = false;
            title.text = selectedTrough != null ? Loc.Text("habitat.trough.name") : selectedWindow != null
                ? Loc.Text("attraction.viewing_window.name") : selected.Footprint.Definition.DisplayName;
            DeveloperTabButton.gameObject.SetActive(DeveloperMode.Enabled);
            DeveloperTabButton.GetComponentInChildren<Text>().text = Loc.Text(developerView ? "amenity.ui.back" : "amenity.ui.developer");
            developerDetailsRoot.SetActive(developerView && DeveloperMode.Enabled);
            bool holding = selected != null && Kind == BuildingKind.ExpeditionCentre && holdingProgression != null;
            holdingRoot.SetActive(!developerView && holding);
            controls.SetActive(!developerView && !holding); previews.SetActive(!developerView);
            RefreshIdentity();
            if (!developerView && holding) RefreshHolding();
            else if (!developerView) RefreshControls(); else RefreshDetails();
            bool picking=studyPickerOpen&&!developerView&&Kind==BuildingKind.ResearchCentre;
            StudyPickerRoot.SetActive(picking);if(picking){controls.SetActive(false);RefreshStudyPicker();}
            float profit = selectedWindow?.ProfitPerMinute ?? selected?.ProfitPerMinute ?? 0;
            ProfitText.text = selectedTrough != null ? "—" : Loc.Format("amenity.ui.profit_value", profit);
            ProfitText.color = selectedTrough != null || Mathf.Approximately(profit, 0) ? frame.Definition.text
                : profit > 0 ? frame.Definition.openStatusColor : frame.Definition.closedStatusColor;
            ProfitText.font = LocalizationFonts.For(frame.Definition.font, ProfitText.text);
        }
        private int RowsSignature(AmenityProfile profile)
        {
            unchecked
            {
                int hash = (selected?.RuntimeId ?? 0) ^ (int)Kind ^ Loc.Revision;
                if (profile.groups != null) foreach (var group in profile.groups)
                    if (group != null) hash = hash * 397 ^ (group.id ?? "").GetHashCode() ^ (group.options?.Length ?? 0);
                return hash;
            }
        }
        private void RebuildRows(AmenityProfile profile)
        {
            foreach (var row in choiceRows)
            {
                row.Root.SetActive(false); UnityEngine.Object.Destroy(row.Root);
            }
            choiceRows.Clear(); controlRows.Clear();
            if (selected != null && profile.groups != null) foreach (var group in profile.groups)
            {
                if (group?.options == null || group.options.Length == 0) continue;
                string id = group.id;
                var row = Row(controls.transform, "Amenity " + id, () => ChangeChoice(id, -1), () => ChangeChoice(id, 1));
                row.GroupId = id;
                row.IconImage.gameObject.SetActive(true);
                row.ValueText.rectTransform.anchoredPosition = new Vector2(48, -2);
                row.ValueText.rectTransform.sizeDelta -= new Vector2(40, 0);
                choiceRows.Add(row); controlRows.Add(row.Root);
            }
            priceRow.Root.SetActive(HasPrice); if (HasPrice) controlRows.Add(priceRow.Root);
            bool employees = selected != null && selected.Footprint.Definition.IsEmployeeBuilding;
            personnelRow.Root.SetActive(employees); if (employees) controlRows.Add(personnelRow.Root);
            bool speaker=selected!=null&&Kind==BuildingKind.Loudspeaker;speakerRow.Root.SetActive(speaker);if(speaker)controlRows.Add(speakerRow.Root);
            bool mercenaries=selected!=null&&Kind==BuildingKind.MercenaryHQ;
            mercenaryTypeRow.Root.SetActive(mercenaries);if(mercenaries)controlRows.Add(mercenaryTypeRow.Root);
            bool studies = selected != null && Kind == BuildingKind.ResearchCentre;
            studyRow.Root.SetActive(studies); if (studies) controlRows.Add(studyRow.Root);
            UIThemeApplicator.ApplyAll(panel.GetComponentInParent<Canvas>());
        }
        private void RefreshControls()
        {
            var profile = AmenityCustomizationDefinition.Current.Profile(Kind);
            int signature = RowsSignature(profile);
            if (rowsSignature != signature) { rowsSignature = signature; RebuildRows(profile); }
            int pages = Math.Max(1, (controlRows.Count + RowsPerPage - 1) / RowsPerPage);
            optionsPage = Mathf.Clamp(optionsPage, 0, pages - 1);
            bool paging = pages > 1;
            PreviousOptionsButton.gameObject.SetActive(paging); NextOptionsButton.gameObject.SetActive(paging); optionsPageText.gameObject.SetActive(paging);
            PreviousOptionsButton.interactable = optionsPage > 0; NextOptionsButton.interactable = optionsPage + 1 < pages;
            optionsPageText.text = Loc.Format("amenity.ui.page", optionsPage + 1, pages);
            float top = DeveloperMode.Enabled || paging ? 34 : 0;
            for (int i = 0; i < controlRows.Count; i++)
            {
                bool visible = i / RowsPerPage == optionsPage; controlRows[i].SetActive(visible);
                if (visible) ((RectTransform)controlRows[i].transform).anchoredPosition = new Vector2(0, -top - i % RowsPerPage * 80);
            }
            foreach (var row in choiceRows)
            {
                var option = selected.Choice(row.GroupId); var group = FindGroup(profile, row.GroupId);
                row.ValueText.text = option?.DisplayName ?? "";
                row.CostText.text = Loc.Format("amenity.ui.unit_cost", option?.unitCost ?? 0);
                row.CaptionText.text = group?.DisplayName ?? "";
                row.PreviousButton.interactable = row.NextButton.interactable = (group?.options?.Length ?? 0) > 1;
                row.IconImage.sprite = option?.Icon;
            }
            RefreshControlValues(profile);
        }
        private void RefreshIdentity()
        {
            var icons = ConstructionIconDefinition.Current;
            buildingIcon.sprite = selectedTrough != null ? icons?.IconFor("enclosure.trough") : icons?.BuildingIcon(Kind, staff.Progression?.Rules);
            bool open = selected != null ? selected.IsOpen : selectedWindow != null
                ? staff.Buildings.IsPathConnected(selectedWindow.Edge.CellA) || staff.Buildings.IsPathConnected(selectedWindow.Edge.CellB)
                : selectedTrough != null && selectedTrough.Stock > 0;
            buildingIconCaption.text = Loc.Text(selectedTrough != null ? (open ? "park.building_inspection.ready" : "enum.BuildCellContent.Empty")
                : open ? "park.building_inspection.open" : "amenity.ui.closed");
            buildingIconCaption.color = open ? frame.Definition.openStatusColor : frame.Definition.closedStatusColor;
        }
        private void RefreshControlValues(AmenityProfile profile)
        {
            personnelRow.PreviousButton.GetComponentInChildren<Text>().text = "-";
            personnelRow.NextButton.GetComponentInChildren<Text>().text = "+";
            priceRow.CaptionText.text = Loc.Text("amenity.ui.charge"); PriceText.text = Loc.Format("amenity.ui.money", CurrentPrice);
            priceRow.CostText.text = "";
            PriceDecreaseButton.interactable = HasPrice && AdjustedPrice(-1, profile) < CurrentPrice;
            PriceIncreaseButton.interactable = HasPrice && AdjustedPrice(1, profile) > CurrentPrice;
            if (selected != null && selected.Footprint.Definition.IsEmployeeBuilding)
            {
                personnelRow.CaptionText.text = Loc.Text("amenity.ui.personnel");
                StaffCountText.text = Loc.Format("amenity.ui.personnel_count", selected.HiredCount, selected.Capacity);
                personnelRow.CostText.text = Loc.Format("amenity.ui.hire_cost", staff.HireCost(selected,hiringType));
                string reason = staff.HireUnavailableReason(selected,hiringType);
                StaffHireButton.interactable = string.IsNullOrEmpty(reason); StaffFireButton.interactable = selected.HiredCount > 0;
                UIHoverTooltip.Attach(StaffHireButton, StaffHireButton.interactable ? "park.building_inspection.hire_one_employee_for_this_workplace" : reason);
            }
            mercenaryTypeRow.CaptionText.text=Loc.Text("security.ui.unit_type");
            speakerRow.CaptionText.text=Loc.Text("paths.speaker.power");
            speakerRow.ValueText.text=Loc.Text(selected?.SpeakerMuted==true?"paths.speaker.muted":"paths.speaker.active");
            speakerRow.CostText.text=selected!=null?Loc.Format("paths.speaker.range",selected.Footprint.Definition.speakerRange):"";
            speakerRow.PreviousButton.interactable=selected!=null&&!selected.SpeakerMuted;speakerRow.NextButton.interactable=selected?.SpeakerMuted==true;
            if(staff.Progression?.ShotgunnersUnlocked!=true)hiringType=MercenaryType.Rifleman;
            mercenaryTypeRow.ValueText.text=Loc.Text("security.mercenary."+hiringType);
            mercenaryTypeRow.CostText.text=staff.Progression?.ShotgunnersUnlocked==true?"":Loc.Text("security.hire.research_required");
            mercenaryTypeRow.PreviousButton.interactable=mercenaryTypeRow.NextButton.interactable=staff.Progression?.ShotgunnersUnlocked==true;
            studyRow.CaptionText.text = Loc.Text("amenity.ui.study"); studyRow.CostText.text = "";
            StudyNameText.text = selected != null ? staff.ResearchTarget(selected)?.DisplayName ?? Loc.Text("amenity.ui.no_species") : "";
            ChooseStudyButton.GetComponentInChildren<Text>().text=StudyNameText.text;
            ChooseStudyButton.interactable = species.Length > 0;
            PreviousSpeciesButton.gameObject.SetActive(false);NextSpeciesButton.gameObject.SetActive(false);
            StudyNameText.transform.parent.gameObject.SetActive(false);
        }
        private static AmenityChoiceGroup FindGroup(AmenityProfile profile, string id)
        { if (profile.groups != null) foreach (var group in profile.groups) if (group?.id == id) return group; return null; }
        private void ChangeChoice(string id, int direction)
        {
            if (!ValidSelection || selected == null) return;
            var group = FindGroup(AmenityCustomizationDefinition.Current.Profile(Kind), id);
            if (group?.options == null || group.options.Length == 0) return;
            int current = Array.FindIndex(group.options, option => option?.id == selected.ChoiceId(id));
            for (int offset = 1; offset <= group.options.Length; offset++)
            {
                int next = (Math.Max(0, current) + direction * offset + group.options.Length) % group.options.Length;
                if (group.options[next] != null && selected.SetChoice(id, group.options[next].id)) break;
            }
            Refresh();
        }
        private void ChangePrice(int direction)
        {
            if (!ValidSelection || !HasPrice) return;
            var profile = AmenityCustomizationDefinition.Current.Profile(Kind);
            float next = AdjustedPrice(direction, profile);
            if (direction > 0 && next <= CurrentPrice || direction < 0 && next >= CurrentPrice) return;
            if (selectedWindow != null) selectedWindow.SetPrice(next); else selected.SetPrice(next);
            Refresh();
        }
        private float AdjustedPrice(int direction, AmenityProfile profile)
            => profile.AdjustedPrice(CurrentPrice, direction);
        private void Hire() { if (ValidSelection && selected != null) { staff.TryHire(selected,hiringType); Refresh(); } }
        private void SetSpeaker(bool muted){if(ValidSelection&&Kind==BuildingKind.Loudspeaker){selected.SpeakerMuted=muted;Refresh();}}
        private void ChangeMercenaryType() {if(staff.Progression?.ShotgunnersUnlocked!=true)return;hiringType=hiringType==MercenaryType.Rifleman?MercenaryType.Shotgunner:MercenaryType.Rifleman;Refresh();}
        private void Fire() { if (ValidSelection && selected != null) { staff.Fire(selected); Refresh(); } }
        private void ChangeSpecies(int direction)
        {
            if (!ValidSelection || selected == null || Kind != BuildingKind.ResearchCentre || species.Length == 0) return;
            int index = (Math.Max(0, Array.IndexOf(species, staff.ResearchTarget(selected))) + direction + species.Length) % species.Length;
            staff.SetResearchTarget(selected, species[index]); Refresh();
        }
        public void ShowDeveloperDetails(bool show) { developerView = show && DeveloperMode.Enabled; Refresh(); }
        private void DeveloperChanged(bool enabled) { if (!enabled) developerView = false; Refresh(); }
        private void ChangeDetails(int direction)
        { DetailsPage = Mathf.Clamp(DetailsPage + direction, 0, Math.Max(0, detailsPages.Count - 1)); ShowDetailsPage(); }
        private void RefreshDetails()
        {
            PreviousOptionsButton.gameObject.SetActive(false); NextOptionsButton.gameObject.SetActive(false); optionsPageText.gameObject.SetActive(false);
            string report = DetailedReport();
            string signature = report + "|" + Loc.Revision + "|" + accounts.font.GetInstanceID() + "|" + accounts.fontSize + "|"
                + accounts.fontStyle + "|" + accounts.lineSpacing + "|" + accounts.rectTransform.rect.size + "|" + accounts.pixelsPerUnit;
            if (signature != detailsSignature)
            {
                detailsSignature = signature; detailsPages.Clear(); string remaining = report;
                while (remaining.Length > 0)
                {
                    int low = 1, high = remaining.Length, count = 1;
                    while (low <= high)
                    {
                        int middle = (low + high) / 2;
                        if (FitsReport(remaining.Substring(0, middle))) { count = middle; low = middle + 1; } else high = middle - 1;
                    }
                    if (count < remaining.Length)
                    {
                        int whitespace = remaining.LastIndexOfAny(new[] { ' ', '\n', '\t' }, count - 1, count);
                        if (whitespace > count / 2) count = whitespace;
                        if (count > 1 && char.IsHighSurrogate(remaining[count - 1])) count--;
                    }
                    detailsPages.Add(remaining.Substring(0, count).TrimEnd()); remaining = remaining.Substring(count).TrimStart();
                }
                if (detailsPages.Count == 0) detailsPages.Add("");
                DetailsPage = Mathf.Clamp(DetailsPage, 0, detailsPages.Count - 1);
            }
            ShowDetailsPage();
        }
        private bool FitsReport(string value)
        {
            var settings = accounts.GetGenerationSettings(new Vector2(accounts.rectTransform.rect.width, 0));
            settings.verticalOverflow = VerticalWrapMode.Overflow; settings.textAnchor = TextAnchor.UpperLeft;
            var generator = accounts.cachedTextGeneratorForLayout; generator.Populate(value, settings);
            float top = 0, bottom = 0;
            foreach (var vertex in generator.verts) { top = Mathf.Max(top, vertex.position.y); bottom = Mathf.Min(bottom, vertex.position.y); }
            return (top - bottom + 1) / Mathf.Max(.01f, accounts.pixelsPerUnit) <= accounts.rectTransform.rect.height;
        }
        private void ShowDetailsPage()
        {
            if (detailsPages.Count == 0) return;
            accounts.text = detailsPages[DetailsPage];
            PreviousDetailsButton.gameObject.SetActive(detailsPages.Count > 1); NextDetailsButton.gameObject.SetActive(detailsPages.Count > 1);
            PreviousDetailsButton.interactable = DetailsPage > 0; NextDetailsButton.interactable = DetailsPage + 1 < detailsPages.Count;
            detailsPageText.gameObject.SetActive(detailsPages.Count > 1);
            detailsPageText.text = Loc.Format("amenity.ui.page", DetailsPage + 1, detailsPages.Count);
        }
        private string DetailedReport()
        {
            if (selectedTrough != null) return Loc.Format("habitat.trough.accounts", selectedTrough.Stock, selectedTrough.Capacity, selectedTrough.Expenses,
                selectedTrough.Definition.refillThreshold, selectedTrough.Definition.refillCost);
            if (selectedWindow != null)
            {
                bool open = staff.Buildings.IsPathConnected(selectedWindow.Edge.CellA) || staff.Buildings.IsPathConnected(selectedWindow.Edge.CellB);
                return Loc.Format("attraction.window.accounts", open ? Loc.Text("park.building_inspection.open") : Loc.Text("park.building_inspection.closed_reconnect_its_entrance_path"),
                    ViewingWindowDefinition.Current.operatingCostPerSecond * 60, selectedWindow.Revenue, selectedWindow.Expenses, selectedWindow.Profit);
            }
            var definition = selected.Footprint.Definition;
            var text = new StringBuilder(Loc.Format("park.building_inspection.base_upkeep_minute_salaries_minute_total_upkeep_minute_inc",
                Loc.Text(selected.IsOpen ? "park.building_inspection.open" : "park.building_inspection.closed_reconnect_its_entrance_path"),
                definition.operatingCostPerSecond * 60, selected.SalariesPerSecond * 60,
                selected.UpkeepPerSecond * 60, selected.Revenue, selected.Expenses, selected.Profit));
            if (selected.Footprint.Definition.IsCreatureDispenser)
                text.Append(Loc.Format("park.building_inspection.feed_stock_restock_delivery", selected.FeedStock, definition.feederCapacity, definition.restockCost));
            if (definition.IsEmployeeBuilding)
            {
                text.Append(Loc.Format("park.building_inspection.personnel_each_minute", selected.HiredCount, selected.Capacity, definition.staffSalaryPerSecond * 60));
                foreach (var worker in staff.Staff)
                    if (worker.Home == selected && worker.Actor != null && worker.Actor.Alive)
                        text.Append(Loc.Format("park.building_inspection.format", worker.Status ?? Loc.Text("park.building_inspection.ready")));
            }
            if (definition.IsAttraction)
            {
                text.Append(Loc.Format("attraction.building.info", definition.serviceCapacity, definition.serviceSeconds, definition.attraction.appeal.thrill * 100,
                    definition.attraction.appeal.wonder * 100, definition.attraction.appeal.adventure * 100, definition.attraction.appeal.children * 100));
                text.Append(Loc.Format("attraction.building.occupancy", attractionOccupancy?.Invoke(selected) ?? 0, definition.serviceCapacity));
                string unavailable = attractionAvailability?.Invoke(selected); if (!string.IsNullOrEmpty(unavailable)) text.Append('\n').Append(unavailable);
            }
            if (Kind == BuildingKind.ResearchCentre)
            {
                var target = staff.ResearchTarget(selected);
                string notes = target == null ? Loc.Text("park.building_inspection.choose_a_creature_species_to_study")
                    : Loc.Format("park.building_inspection.care_notes", research.Description(target));
                if (staff.Progression?.ActiveProject(selected) != null)
                    notes = Loc.Format("park.building_inspection.technology_project_active_creature_observation_resumes_whe", notes);
                text.Append('\n').Append(notes);
            }
            return text.ToString();
        }
        public void Dispose()
        { DeveloperMode.Changed -= DeveloperChanged; if (panel != null) UnityEngine.Object.Destroy(panel); }
    }
}
