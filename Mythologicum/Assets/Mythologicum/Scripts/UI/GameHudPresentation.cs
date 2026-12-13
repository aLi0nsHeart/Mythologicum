using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Art Deco HUD skin and navigation. The existing controllers still own every action.</summary>
    public sealed partial class GameHudPresentation : MonoBehaviour
    {
        public GameHudDefinition Definition { get; private set; }
        private ExhibitionSkinDefinition Skin => Definition.skin != null ? Definition.skin : ExhibitionSkinDefinition.Current;
        public RectTransform TopBar { get; private set; }
        public RectTransform LeftDock { get; private set; }
        public RectTransform RightDock { get; private set; }
        public RectTransform RightRail { get; private set; }
        public bool ControlsOpen => controlsOpen;
        public float ControlsReveal => controlsReveal;
        public Action ControlsOpening { get; set; }
        public Button PauseButton { get; private set; }
        public Button ConstructionButton { get; private set; }
        public Button ManagementButton { get; private set; }
        public Button EncyclopediaButton { get; private set; }
        public Button ResearchButton { get; private set; }
        public Button ExpeditionsButton { get; private set; }
        public Button SpeedTab { get; private set; }
        public Button OverlayTab { get; private set; }
        public readonly Button[] SpeedButtons = new Button[4], OverlayButtons = new Button[4];
        public readonly Text[] Counters = new Text[8];
        public StarRatingGraphic Stars { get; private set; }
        public float ConstructionFlyoutBottom => LeftDock.anchoredPosition.y + LeftDock.rect.height * LeftDock.localScale.y + 12;
        private RectTransform canvasRect, metrics, leftOrnament, rightOrnament;
        private Text heading;
        private Text placementStatus;
        private GameObject speedPage, overlayPage, mailBadge;
        private Button undoButton;
        private Image mailImage, holdImage;
        private readonly List<Sprite> sprites = new List<Sprite>();
        private readonly List<Text> labels = new List<Text>();
        private bool showingOverlays;
        private bool controlsOpen;
        private float controlsReveal;
        private Action<ParkOverlayMode> chooseOverlay;
        private Func<ParkOverlayMode> currentOverlay;
        private int lastLanguage = -1;
        private int lastBindings = -1, visitorTotal = -1, visitorTotalLanguage = -1;
        private float shownSpeed = float.NaN;
        private Vector3 shownSpeeds;
        private ParkOverlayMode shownOverlay;
        private bool shownBlocked, controlsDirty = true;
        public static GameHudPresentation Attach(Canvas canvas)
        {
            var root = ManagementWidgets.Rect(canvas.transform, "Exhibition HUD", Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            var view = root.gameObject.AddComponent<GameHudPresentation>(); view.Build(canvas);
            // Inspection and management panels take precedence over the fixed HUD.
            root.SetAsFirstSibling(); return view;
        }
        private void Build(Canvas canvas)
        {
            Definition = GameHudDefinition.Current;
            if (Definition == null) throw new InvalidOperationException("The Art Deco game HUD definition is missing.");
            canvasRect = (RectTransform)canvas.transform;
            TopBar = ManagementWidgets.Rect(transform, "Park top bar", Vector2.zero, new Vector2(100, Definition.topBarHeight));
            TopBar.anchorMin = new Vector2(0, 1); TopBar.anchorMax = Vector2.one; TopBar.sizeDelta = new Vector2(0, Definition.topBarHeight);
            var fill = TopBar.gameObject.AddComponent<Image>(); fill.color = Color.clear; fill.canvasRenderer.cullTransparentMesh = false; Ignore(fill);
            ExhibitionSurface.Fill(TopBar, "Exhibition top bar", Skin, false, false, 0);
            Shape(TopBar, "Top bar gold rule", new Rect(0, Definition.topBarHeight - 2, 100, 2), Skin.palette.gold, 0).rectTransform.anchorMax = Vector2.one;
            var rule = (RectTransform)TopBar.Find("Top bar gold rule"); rule.anchorMin = Vector2.zero; rule.anchorMax = new Vector2(1, 0); rule.pivot = Vector2.zero; rule.anchoredPosition = Vector2.zero; rule.sizeDelta = new Vector2(0, 2);
            metrics = ManagementWidgets.Rect(TopBar, "Park counters", new Vector2(150, 4), new Vector2(Definition.metricsWidth, 40));
            Stars = ManagementWidgets.Rect(metrics, "Park stars", new Vector2(0, 3), new Vector2(160, 32)).gameObject.AddComponent<StarRatingGraphic>(); Stars.raycastTarget = true; Ignore(Stars);
            var starHint = Stars.gameObject.AddComponent<Button>(); starHint.targetGraphic = Stars; starHint.navigation = new Navigation { mode = Navigation.Mode.None };
            UIHoverTooltip.Attach(starHint, "ui.hud.star_rating");
            Sprite[] icons = { Definition.money, Definition.thrillSeekers, Definition.wonderlust, Definition.adventurers, Definition.children, Definition.zookeepers, Definition.mercenaries, Definition.creatures };
            string[] names = { "ui.park_status.park_funds", "visitor.type.thrill_seekers", "visitor.type.wonderlust", "visitor.type.adventurers", "visitor.type.children", "ui.hud.zookeepers", "ui.hud.mercenaries", "ui.hud.creatures" };
            float x = 178;
            for (int i = 0; i < icons.Length; i++)
            {
                bool visitor = i >= 1 && i <= 4;
                if (i == 1) x += BuildWeatherCounter(x);
                if (i == 1 || i == 5) x += Definition.visitorGroupGap;
                float width = i == 0 ? 205 : visitor ? Definition.visitorCounterWidth : 100;
                var cell = ManagementWidgets.Rect(metrics, "HUD counter " + i, new Vector2(x, 0), new Vector2(width, 40));
                var hitArea = cell.gameObject.AddComponent<Image>(); hitArea.color = Color.clear;
                hitArea.canvasRenderer.cullTransparentMesh = false; Ignore(hitArea);
                var icon = Picture(cell, "Counter icon", new Rect(0, 4, 30, 30), icons[i]); icon.color = Skin.palette.gold; icon.raycastTarget = true;
                Counters[i] = Label(cell, "Counter value", new Rect(38, 0, width - 40, 40), Definition.counterFontSize);
                Counters[i].raycastTarget = true;
                var hint = cell.gameObject.AddComponent<Button>(); hint.targetGraphic = icon; hint.navigation = new Navigation { mode = Navigation.Mode.None };
                UIHoverTooltip.Attach(hint, names[i]);
                x += width + (visitor && i < 4 ? Definition.visitorCounterGap : 8);
            }
            metrics.sizeDelta = new Vector2(Mathf.Max(Definition.metricsWidth, x), metrics.sizeDelta.y);
            var counterBand = ExhibitionSurface.Fill(metrics, "Burgundy counter band", Skin, true, false, 6);
            counterBand.Pattern.color = new Color(1, 1, 1, .45f);
            // Corners use their actual alpha bounds, not the transparent margins in the source files.
            leftOrnament = Picture(TopBar, "Left top ornament", Rect.zero, Crop(Definition.leftCorner, new Rect(0, 24f / 64, .75f, 40f / 64))).rectTransform;
            rightOrnament = Picture(TopBar, "Right top ornament", Rect.zero, Crop(Definition.rightCorner, new Rect(.25f, 24f / 64, .75f, 40f / 64))).rectTransform;
            rightOrnament.anchorMin = rightOrnament.anchorMax = rightOrnament.pivot = Vector2.one;
            PauseButton = RailButton(TopBar, "HUD pause menu", new Rect(Vector2.zero, Definition.pauseButtonSize), Definition.stop, "ui.hud.pause_menu");
            var pauseRect = (RectTransform)PauseButton.transform;
            pauseRect.anchorMin = pauseRect.anchorMax = new Vector2(1, 0); pauseRect.pivot = Vector2.one;
            pauseRect.anchoredPosition = Definition.pauseButtonOffset;
            LeftDock = Dock("Park navigation dock", false, Definition.leftDockSize);
            RightDock = Dock("Park controls dock", true, Definition.rightDockSize);
            RightRail = Dock("Park controls sidebar", true, new Vector2(64, 265));
            ConstructionCategoriesRoot = Panel(LeftDock, "Construction categories recess", new Rect(12, 86, 330, 182));
            ManagementButton = RailButton(LeftDock, "HUD park management", new Rect(Definition.leftActionRailX, 84, 54, 46), Definition.management, "park.construction_palette.park_management");
            EncyclopediaButton = RailButton(LeftDock, "HUD encyclopedia", new Rect(Definition.leftActionRailX, 130, 54, 46), Definition.encyclopedia, "park.construction_palette.encyclopedia");
            ResearchButton = RailButton(LeftDock, "HUD research", new Rect(Definition.leftActionRailX, 176, 54, 46), Definition.research, "ui.hud.research");
            ExpeditionsButton = RailButton(LeftDock, "HUD expeditions", new Rect(Definition.leftActionRailX, 222, 54, 46), Definition.expeditions, "ui.hud.expeditions");
            BuildConstructionChoices();
            var controls = Panel(RightDock, "Controls recess", new Rect(64, 86, 286, 179));
            heading = Label(controls, "HUD control heading", new Rect(14, 3, 260, 28), Definition.labelFontSize); heading.alignment = TextAnchor.MiddleCenter;
            speedPage = ManagementWidgets.Rect(controls, "Speed page", new Vector2(0, 34), new Vector2(286, 140)).gameObject;
            overlayPage = ManagementWidgets.Rect(controls, "Map overlays page", new Vector2(0, 34), new Vector2(286, 140)).gameObject;
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                SpeedButtons[i] = IconButton(speedPage.transform, i == 0 ? "HUD simulation hold" : "HUD speed " + i,
                    new Rect(32 + (i % 2) * 124, 6 + (i / 2) * 64, 98, 54), i == 0 ? Definition.hold : null, "ui.hud.speed");
                if (i == 0) { holdImage = SpeedButtons[i].transform.Find("HUD symbol").GetComponent<Image>(); SpeedButtons[i].onClick.AddListener(SimulationSpeed.TogglePause); }
                else SpeedButtons[i].onClick.AddListener(() => SimulationSpeed.Select(Speed(index)));
                OverlayButtons[i] = TextButton(overlayPage.transform, "HUD overlay " + i, new Rect(14, i * 34, 258, 31), () => chooseOverlay?.Invoke((ParkOverlayMode)index));
            }
            SpeedTab = RailButton(RightRail, "HUD speed controls", new Rect(10, 112, 54, 50), Definition.speed, "ui.hud.speed");
            OverlayTab = RailButton(RightRail, "HUD map overlays", new Rect(10, 212, 54, 50), Definition.overlays, "ui.hud.overlays");
            SpeedTab.onClick.AddListener(() => ToggleControls(false));
            OverlayTab.onClick.AddListener(() => ToggleControls(true));
            overlayPage.SetActive(false);
            UILayoutElement.Attach((RectTransform)transform).RefreshLayout = RefreshLayout;
            RefreshLayout(); RefreshControls();
        }
        public void ConfigureNavigation(Action management, Action encyclopedia, Action research, Action expeditions, Action pause)
        {
            ManagementButton.onClick.AddListener(() => Navigate(management));
            EncyclopediaButton.onClick.AddListener(() => Navigate(encyclopedia)); ResearchButton.onClick.AddListener(() => Navigate(research));
            ExpeditionsButton.onClick.AddListener(() => Navigate(expeditions)); PauseButton.onClick.AddListener(() => Navigate(pause));
        }
        public void AdoptPlacementStatus(Text status) { placementStatus = status; }
        private void RefreshPlacementStatus(float scale)
        {
            if (placementStatus == null) return;
            float gap = Definition.placementHintDockGap;
            float left = LeftDock.anchoredPosition.x + LeftDock.rect.width * scale + gap;
            float right = canvasRect.rect.width + RightRail.anchoredPosition.x - RightRail.rect.width * scale - gap;
            float width = Mathf.Max(1, (right - left) / scale - Definition.placementHintPadding.x * 2);
            var rect = placementStatus.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0.5f);
            // Bottom screen anchor with a centred label pivot keeps the padded backing above the edge.
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
            rect.sizeDelta = new Vector2(Mathf.Min(Definition.placementHintSize.x, width), Definition.placementHintSize.y);
            rect.anchoredPosition = new Vector2((left + right - canvasRect.rect.width) * .5f,
                Definition.placementHintBottom + (Definition.placementHintSize.y * .5f + Definition.placementHintPadding.y) * scale);
            rect.localScale = Vector3.one * scale;
        }
        private void Navigate(Action action) { CloseControls(); action?.Invoke(); }
        private void ToggleControls(bool overlays)
        {
            if (controlsOpen && showingOverlays == overlays) { CloseControls(); return; }
            ControlsOpening?.Invoke(); showingOverlays = overlays; controlsOpen = true;
            RightDock.gameObject.SetActive(true); controlsDirty = true; RefreshControls();
        }
        public bool CloseControls()
        {
            if (!controlsOpen) return false;
            controlsOpen = false; controlsDirty = true; RefreshControls(); return true;
        }
        public void ConfigureOverlays(Action<ParkOverlayMode> choose, Func<ParkOverlayMode> current) { chooseOverlay = choose; currentOverlay = current; controlsDirty = true; }
        public void SetVisitorTotal(int count)
        {
            if (visitorTotal == count && visitorTotalLanguage == Loc.Revision) return;
            visitorTotal = count; visitorTotalLanguage = Loc.Revision;
            UIHoverTooltip.Attach(Counters[1].GetComponentInParent<Button>(), Loc.Format("ui.hud.visitor_total", count) + "\n" + Loc.Text("visitor.type.thrill_seekers"));
        }
        public void AdoptUndo(Button button)
        {
            undoButton = button; PlaceExisting(button, RightRail, new Rect(10, 162, 54, 50));
            SkinIcon(button, Definition.undo);
            button.onClick.AddListener(() => CloseControls());
        }
        public void AdoptMail(Button button)
        {
            PlaceExisting(button, LeftDock, new Rect(296, 48, 44, 34)); SkinIcon(button, Definition.mail);
            button.onClick.AddListener(() => CloseControls());
            mailImage = button.transform.Find("HUD symbol").GetComponent<Image>();
            mailBadge = Shape(button.transform, "Unread mail badge", new Rect(35, 0, 18, 18), Definition.alert, 9).gameObject;
            var mark = Label(mailBadge.transform, "Mail exclamation", new Rect(0, 0, 18, 18), 18); mark.text = "!"; mark.alignment = TextAnchor.MiddleCenter;
        }
        private void PlaceExisting(Button button, Transform parent, Rect area)
        {
            button.transform.SetParent(parent, false); var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(area.x, -area.y); rect.sizeDelta = area.size;
        }
        public void SetMailCount(int count)
        {
            if (mailImage == null) return;
            var sprite = count > 0 ? Definition.unreadMail : Definition.mail;
            if (mailImage.sprite != sprite) mailImage.sprite = sprite;
            mailBadge.SetActive(count > 0);
        }
        private static float Speed(int index) => index == 1 ? PlayControlsDefinition.Current.normalSpeed : index == 2 ? PlayControlsDefinition.Current.doubleSpeed : PlayControlsDefinition.Current.tripleSpeed;
        public void RefreshControls()
        {
            bool blocked = GameSaveMenu.IsOpen || SettingsPresentation.IsOpen || GameInput.BlocksGameplayInput;
            var speeds = new Vector3(Speed(1), Speed(2), Speed(3));
            var overlay = currentOverlay != null ? currentOverlay() : ParkOverlayMode.Off;
            if (!controlsDirty && shownSpeed == Time.timeScale && shownSpeeds == speeds && shownBlocked == blocked
                && shownOverlay == overlay && lastLanguage == Loc.Revision && lastBindings == GameInput.Revision) return;
            controlsDirty = false; shownSpeed = Time.timeScale; shownSpeeds = speeds; shownBlocked = blocked; shownOverlay = overlay; lastBindings = GameInput.Revision;
            speedPage.SetActive(!showingOverlays); overlayPage.SetActive(showingOverlays);
            heading.text = Loc.Text(showingOverlays ? "ui.hud.overlays" : "ui.hud.speed");
            SpeedTab.GetComponent<ExhibitionButtonSkin>().SetChosen(controlsOpen && !showingOverlays);
            OverlayTab.GetComponent<ExhibitionButtonSkin>().SetChosen((controlsOpen && showingOverlays) || overlay != ParkOverlayMode.Off);
            if (holdImage != null) holdImage.sprite = Time.timeScale <= 0 ? Definition.play : Definition.hold;
            for (int i = 0; i < 4; i++)
            {
                SpeedButtons[i].interactable = !blocked;
                SpeedButtons[i].GetComponent<ExhibitionButtonSkin>().SetChosen(i == 0 ? Time.timeScale <= 0 : Mathf.Approximately(Time.timeScale, Speed(i)));
                if (i > 0) SpeedButtons[i].GetComponentInChildren<Text>().text = Loc.Format("ui.hud.speed_value", Speed(i));
                UIHoverTooltip.Attach(SpeedButtons[i], i == 0 ? Loc.Format("ui.speed.hold_tooltip", GameInput.KeyCaption(GameplayAction.ToggleSimulationPause))
                    : Loc.Format("ui.speed.speed_tooltip", Speed(i), GameInput.KeyCaption(i == 1 ? GameplayAction.NormalSpeed : i == 2 ? GameplayAction.DoubleSpeed : GameplayAction.TripleSpeed)));
                var mode = (ParkOverlayMode)i;
                OverlayButtons[i].interactable = !blocked;
                OverlayButtons[i].GetComponentInChildren<Text>().text = Loc.Enum(mode);
                OverlayButtons[i].GetComponent<ExhibitionButtonSkin>().SetChosen(currentOverlay != null && currentOverlay() == mode);
            }
            if (lastLanguage != Loc.Revision)
            {
                lastLanguage = Loc.Revision;
                foreach (var label in labels) if (label != null) label.font = LocalizationFonts.For(Definition.font, label.text);
            }
        }
        private RectTransform Dock(string name, bool right, Vector2 size)
        {
            var rect = ManagementWidgets.Rect(transform, name, Vector2.zero, size);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(right ? 1 : 0, 0); return rect;
        }
        private RectTransform Panel(Transform parent, string name, Rect area)
            => (RectTransform)ExhibitionSurface.Create(parent, name, area, Skin).transform;
        private Button IconButton(Transform parent, string name, Rect area, Sprite icon, string tooltip)
        {
            var button = ManagementWidgets.Button(parent, name, area.position, area.size, () => { }, Definition.labelFontSize);
            SkinIcon(button, icon); UIHoverTooltip.Attach(button, tooltip); return button;
        }
        private Button RailButton(Transform parent, string name, Rect area, Sprite icon, string tooltip)
            => IconButton(parent, name, area, icon, tooltip);
        private void SkinIcon(Button button, Sprite icon)
        {
            UIIcon.Attach(button, UIIconKind.None);
            var label = button.GetComponentInChildren<Text>(); label.enabled = icon == null;
            StyleLabel(label, Definition.labelFontSize); label.alignment = TextAnchor.MiddleCenter;
            Graphic foreground = label;
            if (icon != null)
            {
                var size = ((RectTransform)button.transform).sizeDelta;
                float extent = Mathf.Min(size.x, size.y) * .66f;
                foreground = Picture(button.transform, "HUD symbol", new Rect((size.x - extent) * .5f, (size.y - extent) * .5f, extent, extent), icon);
            }
            ExhibitionButtonSkin.Apply(button, Skin, foreground);
        }
        private Button TextButton(Transform parent, string name, Rect area, Action action)
        {
            var button = IconButton(parent, name, area, null, null); button.onClick.AddListener(() => action?.Invoke()); return button;
        }
        private Text Label(Transform parent, string name, Rect area, int size)
        {
            var label = ManagementWidgets.Label(parent, name, area.position, area.size, size); StyleLabel(label, size); return label;
        }
        private void StyleLabel(Text label, int size)
        {
            Ignore(label); label.font = LocalizationFonts.For(Definition.font, label.text); label.fontSize = size; label.color = Skin.palette.text;
            label.fontStyle = FontStyle.Normal;
            label.alignment = TextAnchor.MiddleLeft; label.supportRichText = false; label.raycastTarget = false;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 12; label.resizeTextMaxSize = size;
            label.verticalOverflow = VerticalWrapMode.Truncate; labels.Add(label);
        }
        private Image Picture(Transform parent, string name, Rect area, Sprite sprite)
        {
            var image = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false; Ignore(image); return image;
        }
        private LoadingScreenRoundedGraphic Shape(Transform parent, string name, Rect area, Color color, float radius)
        {
            var shape = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            shape.color = color; shape.radius = radius; shape.raycastTarget = false; Ignore(shape); return shape;
        }
        private static void Ignore(Graphic graphic) => UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore);
        private Sprite Crop(Sprite source, Rect crop)
        {
            if (source == null) return null; var r = source.rect;
            var sprite = Sprite.Create(source.texture, new Rect(r.x + r.width * crop.x, r.y + r.height * crop.y, r.width * crop.width, r.height * crop.height), new Vector2(.5f, .5f), source.pixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave; sprites.Add(sprite); return sprite;
        }
        public void RefreshLayout()
        {
            if (canvasRect == null) return;
            float scale = Mathf.Min(Definition.maximumScale, canvasRect.rect.width / Definition.referenceScreen.x, canvasRect.rect.height / Definition.referenceScreen.y);
            scale = Mathf.Max(.1f, scale);
            LeftDock.localScale = RightDock.localScale = Vector3.one * scale;
            RightRail.localScale = Vector3.one * scale;
            LeftDock.anchoredPosition = Definition.leftDockOffset;
            RightDock.anchoredPosition = Definition.rightDockOffset + new Vector2((1 - controlsReveal) * Definition.rightDockSize.x * scale, 0);
            RightRail.anchoredPosition = Definition.rightDockOffset - new Vector2(controlsReveal * (Definition.rightDockSize.x - 64) * scale, 0);
            RefreshPlacementStatus(scale);
            RightDock.gameObject.SetActive(controlsOpen || controlsReveal > 0);
            if (RightDock.TryGetComponent<CanvasGroup>(out var input)) input.interactable = input.blocksRaycasts = controlsOpen;
            else RightDock.gameObject.AddComponent<CanvasGroup>();
            RefreshConstructionLayout(scale);
            // Both ornaments fill the bar down to its gold rule. Reserve their real
            // widths before fitting the counters so decorative dots never overlap values.
            float ornamentHeight = Mathf.Max(1, Definition.topBarHeight - 2);
            var ornamentSprite = leftOrnament.GetComponent<Image>().sprite;
            float ornamentWidth = ornamentHeight * ornamentSprite.rect.width / ornamentSprite.rect.height;
            float sideWidth = ornamentWidth + Definition.topOrnamentGap;
            float headerScale = Mathf.Min(1, canvasRect.rect.width / (metrics.rect.width + 2 * sideWidth));
            metrics.localScale = Vector3.one * Mathf.Max(.1f, headerScale);
            metrics.anchoredPosition = new Vector2(sideWidth * headerScale, -4 * headerScale);
            leftOrnament.sizeDelta = rightOrnament.sizeDelta = new Vector2(ornamentWidth, ornamentHeight);
            leftOrnament.localScale = rightOrnament.localScale = Vector3.one * headerScale;
            leftOrnament.anchoredPosition = rightOrnament.anchoredPosition = Vector2.zero;
            TopBar.sizeDelta = new Vector2(0, ornamentHeight * headerScale + 2);
            PauseButton.transform.localScale = Vector3.one * scale;
        }
        private void LateUpdate()
        {
            controlsReveal = Mathf.MoveTowards(controlsReveal, controlsOpen ? 1 : 0, Time.unscaledDeltaTime / Mathf.Max(.05f, Definition.slideSeconds));
            RefreshLayout(); RefreshControls();
            RefreshWeather();
        }
        private void OnDestroy() { foreach (var sprite in sprites) if (sprite != null) Destroy(sprite); }
    }
}
