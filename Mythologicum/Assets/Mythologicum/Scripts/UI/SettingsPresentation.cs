using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mythologicum
{
    // Retained as a navigation helper for editor tools; the screen has no category tabs.
    public enum SettingsCategory { Audio, Graphics, Controls, Interface }

    /// <summary>A unified Art Deco settings list. Only Apply commits pending preferences.</summary>
    public sealed class SettingsPresentation : MonoBehaviour
    {
        private static SettingsPresentation active;
        public static bool IsOpen => active != null && active.gameObject.activeSelf;
        private ArtDecoSettingsControls art;
        private RectTransform canvasRect, body;
        private Image bodyFill;
        private readonly List<Image> border = new List<Image>();
        private readonly List<GameObject> underlyingMenus = new List<GameObject>();
        private readonly Dictionary<string, RectTransform> locations = new Dictionary<string, RectTransform>();
        private readonly Dictionary<GameplayAction, Button> bindingButtons = new Dictionary<GameplayAction, Button>();
        private readonly Vector3[] corners = new Vector3[4];
        private Slider volume, movement, rotation, zoom, interfaceScale;
        private Dropdown display, quality, cartoon, antiAliasing, vSync, language;
        private Text title, volumeLabel, movementLabel, rotationLabel, zoomLabel, scaleLabel, notice, movementKeys;
        private bool refreshing, dropdownWasOpen;
        private GameObject lastSelection;
        private float nextRow;
        private sealed class SectionTitle
        {
            public RectTransform Root;
            public Text Caption;
            public Image Left, Right;
            public string LastCaption;
        }
        private readonly List<SectionTitle> sectionTitles = new List<SectionTitle>();
        private Vector4 headingGeometry, headingTypography;
        private Color headingColor;
        private Font headingFont;
        private int headingLanguage = -1;
        public OptionsMenuDefinition Definition { get; private set; }
        public SettingsDraft Draft { get; private set; }
        public RectTransform LayoutRoot { get; private set; }
        public Image FrameImage { get; private set; }
        public Image HeaderImage { get; private set; }
        public ScrollRect SettingsScroll { get; private set; }
        public RectTransform SettingsContent { get; private set; }
        public Button CancelButton { get; private set; }
        public Button ResetButton { get; private set; }
        public Button ApplyButton { get; private set; }

        private void OnEnable() => Loc.Changed += LanguageChanged;
        private void OnDisable()
        {
            Loc.Changed -= LanguageChanged;
            GameInput.CancelCapture(); RestoreUnderlyingMenus();
        }
        private void LanguageChanged() => Refresh();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => active = null;

        public static SettingsPresentation Open(Canvas canvas)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            if (IsOpen) { active.transform.SetAsLastSibling(); return active; }
            Canvas.ForceUpdateCanvases();
            var root = ManagementWidgets.Modal(canvas, "Settings window");
            UIThemeElement.Mark(root, UIThemeRole.Ignore);
            active = root.AddComponent<SettingsPresentation>(); active.Build(canvas);
            root.SetActive(true); root.transform.SetAsLastSibling();
            active.Refresh();
            Canvas.ForceUpdateCanvases(); active.SettingsScroll.verticalNormalizedPosition = 1;
            active.FocusInitial(); UIThemeApplicator.ApplyAll(canvas);
            return active;
        }
        public static void CloseActive()
        {
            if (active == null) return;
            if (GameInput.IsCapturing) { GameInput.CancelCapture(); return; }
            if (active.dropdownWasOpen || active.AnyDropdownOpen()) { active.HideDropdowns(); return; }
            active.Cancel();
        }
        public void Close() => Cancel();
        public void Cancel() => Finish();
        public void Apply()
        {
            GameInput.CancelCapture(); HideDropdowns();
            if (!Draft.Apply(out string error)) { notice.text = error; return; }
            Finish();
        }
        public void ResetDefaults()
        {
            GameInput.CancelCapture(); HideDropdowns();
            Draft.ResetDefaults(); Refresh();
            Loc.Set(notice, "ui.options.pending_defaults");
        }
        private void Finish()
        {
            GameInput.CancelCapture(); HideDropdowns();
            gameObject.SetActive(false);
            if (active == this) active = null;
            Destroy(gameObject);
        }

        private void Build(Canvas canvas)
        {
            Definition = OptionsMenuDefinition.Current; Draft = SettingsDraft.Capture();
            art = new ArtDecoSettingsControls(Definition); canvasRect = (RectTransform)canvas.transform;
            GetComponent<Image>().color = new Color(.09f, .055f, .045f, Definition.darkening);
            foreach (var menu in canvas.GetComponentsInChildren<MainMenuPresentation>()) HideMenu(menu.LayoutRoot);
            foreach (var menu in canvas.GetComponentsInChildren<PauseMenuPresentation>()) HideMenu(menu.LayoutRoot);
            LayoutRoot = ManagementWidgets.Rect(transform, "Art Deco options layout", Vector2.zero, Definition.referenceSize);
            LayoutRoot.anchorMin = LayoutRoot.anchorMax = LayoutRoot.pivot = new Vector2(.5f, .5f);
            bodyFill = MakeImage("Options interior", Definition.bodyRect, null, Definition.backgroundColor, false);
            ExhibitionSurface.Fill(bodyFill.rectTransform,"Options teal interior",ExhibitionSkinDefinition.Current,false,false,0);
            HeaderImage = MakeImage("Options patterned header", Definition.headerRect, Definition.header, Color.white);
            HeaderImage.color=Color.clear; ExhibitionSurface.Fill(HeaderImage.rectTransform,"Options blue title",ExhibitionSkinDefinition.Current,false,false,30).UseBluePlaque();
            FrameImage = MakeImage("Options blue frame and crest", Definition.frameRect, Definition.frame, Color.white);
            for (int i = 0; i < 4; i++) border.Add(MakeImage("Options gold border " + i, Rect.zero, null, Definition.goldColor, false));
            title = art.Label(LayoutRoot, "Options title", Definition.titleRect, Definition.titleFontSize);
            title.font = Definition.titleFont != null ? Definition.titleFont : Definition.bodyFont;
            title.alignment = TextAnchor.MiddleCenter; Loc.Set(title, "ui.settings.title");
            body = ManagementWidgets.Rect(LayoutRoot, "Options body", Definition.bodyRect.position, Definition.bodyRect.size);
            SettingsScroll = art.Scroll(body, "All options", Definition.viewportRect, Definition.scrollbarRect, Definition.contentWidth, out var content);
            SettingsContent = content;
            BuildPreferences(); BuildBindings();
            SettingsContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, nextRow + Definition.sectionGap);
            SettingsScroll.verticalNormalizedPosition = 1;
            CancelButton = art.Button(LayoutRoot, "Cancel", "ui.options.cancel", Definition.actionRects[0], Cancel, Definition.tabLeft);
            ResetButton = art.Button(LayoutRoot, "Reset defaults", "ui.settings.reset", Definition.actionRects[1], ResetDefaults, Definition.tabMiddle);
            ApplyButton = art.Button(LayoutRoot, "Apply", "ui.options.apply", Definition.actionRects[2], Apply, Definition.tabRight);
            notice = art.Label(LayoutRoot, "Settings notice", Definition.feedbackRect, Definition.feedbackFontSize);
            Loc.Set(notice, "ui.options.pending_changes");
            RefreshLayout();
        }

        private void BuildPreferences()
        {
            Section("Audio", "ui.options.audio");
            volumeLabel = RowLabel("Master volume label", out var row);
            volume = art.Slider(row, "Master volume", Definition.sliderRectInRow, 0, 1, value => Changed(() => Draft.MasterVolume = value));
            Register(volume);
            Section("Graphics", "ui.options.graphics");
            RowLabel("Window mode label", "ui.settings.window_mode", out row);
            display = art.Dropdown(row, "Window mode", Definition.dropdownRectInRow, WindowModeNames(), value => Changed(() => Draft.WindowMode = value));
            Register(display);
            RowLabel("Graphics quality label", "ui.settings.graphics_quality", out row);
            quality = art.Dropdown(row, "Quality", Definition.dropdownRectInRow, QualityNames(), value => Changed(() => Draft.Quality = value));
            Register(quality);
            RowLabel("Cartoon Shader label", "ui.settings.cartoon_shader", out row);
            cartoon = art.Dropdown(row, "Cartoon Shader", Definition.dropdownRectInRow, OnOffNames(), value => Changed(() => Draft.CartoonShader = value == 1));
            Register(cartoon);
            RowLabel("Anti-aliasing label", "ui.settings.anti_aliasing", out row);
            antiAliasing = art.Dropdown(row, "Anti-aliasing", Definition.dropdownRectInRow, AntiAliasingNames(),
                value => Changed(() => Draft.AntiAliasing = (AntiAliasingOption)value));
            Register(antiAliasing);
            RowLabel("VSync label", "ui.settings.vsync", out row);
            vSync = art.Dropdown(row, "VSync", Definition.dropdownRectInRow, OnOffNames(), value => Changed(() => Draft.VSync = value == 1));
            Register(vSync);
            Section("Interface", "ui.options.interface");
            scaleLabel = RowLabel("Interface scale label", out row);
            interfaceScale = art.Slider(row, "Interface scale", Definition.sliderRectInRow,
                PlayControlsDefinition.Current.minimumUIScale, PlayControlsDefinition.Current.maximumUIScale, value => Changed(() => Draft.UIScale = value));
            Register(interfaceScale);
            RowLabel("Language label", "ui.settings.language", out row);
            language = art.Dropdown(row, "Language", Definition.dropdownRectInRow, LanguageNames(), value => Changed(() => Draft.Language = (GameLanguage)value));
            Register(language);
            Section("Controls", "ui.options.controls");
            movementLabel = RowLabel("Camera movement label", out row);
            movement = art.Slider(row, "Camera movement", Definition.sliderRectInRow, .25f, 3, value => Changed(() => Draft.MoveSensitivity = value));
            Register(movement);
            rotationLabel = RowLabel("Camera rotation label", out row);
            rotation = art.Slider(row, "Camera rotation", Definition.sliderRectInRow, .25f, 3, value => Changed(() => Draft.RotationSensitivity = value));
            Register(rotation);
            zoomLabel = RowLabel("Camera zoom label", out row);
            zoom = art.Slider(row, "Camera zoom", Definition.sliderRectInRow, .25f, 3, value => Changed(() => Draft.ZoomSensitivity = value));
            Register(zoom);
            movementKeys = art.Label(SettingsContent, "Movement keys", new Rect(30, nextRow, Definition.contentWidth - 60, 150), 20);
            movementKeys.resizeTextForBestFit = true;
            movementKeys.resizeTextMinSize = 16; movementKeys.resizeTextMaxSize = 20;
            movementKeys.verticalOverflow = VerticalWrapMode.Truncate;
            Register(movementKeys); nextRow += movementKeys.rectTransform.sizeDelta.y + 16;
        }
        private void BuildBindings()
        {
            Section("Keyboard shortcuts", "ui.settings.keyboard_shortcuts");
            foreach (GameplayAction action in Enum.GetValues(typeof(GameplayAction)))
            {
                RowLabel("Shortcut " + action, GameInput.NameId(action), out var row);
                var current = action;
                var button = art.Button(row, "Rebind " + action, "", Definition.sliderRectInRow, () => BeginBinding(current));
                bindingButtons.Add(action, button); Register(button);
            }
        }
        private void BeginBinding(GameplayAction action)
        {
            // Do not turn a captured Enter/Space into a second Submit in the same frame.
            if (GameInput.BlocksGameplayInput) return;
            Loc.Set(notice, "ui.settings.press_shortcut", GameInput.Name(action));
            GameInput.BeginCapture(action, (success, message) =>
            {
                if (this == null || notice == null) return;
                Refresh(); notice.text = message;
            }, Draft.TrySetKey);
        }
        private void Section(string name, string key)
        {
            if (nextRow > 0) nextRow += Definition.sectionGap;
            var root=ManagementWidgets.Rect(SettingsContent,name+" divider row",new Vector2(Definition.sectionHeadingInset,nextRow),
                new Vector2(Definition.contentWidth-2*Definition.sectionHeadingInset,Definition.sectionHeadingHeight));
            var heading=art.Label(root,name+" section",new Rect(Vector2.zero,root.sizeDelta),Definition.sectionHeadingFontSize);
            heading.alignment=TextAnchor.MiddleCenter;heading.horizontalOverflow=HorizontalWrapMode.Wrap;
            heading.verticalOverflow=VerticalWrapMode.Truncate;heading.resizeTextForBestFit=true;
            Loc.Set(heading,key);Register(heading);
            sectionTitles.Add(new SectionTitle {Root=root,Caption=heading,Left=Divider("Left divider"),Right=Divider("Right divider")});
            Image Divider(string side)
            {
                var line=ManagementWidgets.Rect(root,side,Vector2.zero,Vector2.zero).gameObject.AddComponent<Image>();
                line.raycastTarget=false;UIThemeElement.Mark(line.gameObject,UIThemeRole.Ignore);return line;
            }
            nextRow += Definition.sectionHeadingHeight;
        }
        private void RefreshSectionTitles()
        {
            var geometry=new Vector4(Definition.contentWidth,Definition.sectionHeadingInset,Definition.sectionDividerGap,Definition.sectionDividerThickness);
            var typography=new Vector4(Definition.sectionHeadingHeight,Definition.sectionHeadingFontSize,Definition.bodyFontSize,Definition.sectionHeadingMaximumWidth);
            var font=Definition.bodyFont!=null?Definition.bodyFont:UITheme.BodyFont;
            bool changed=headingLanguage!=Loc.Revision||headingGeometry!=geometry||headingTypography!=typography||headingColor!=Definition.goldColor||headingFont!=font;
            headingLanguage=Loc.Revision;headingGeometry=geometry;headingTypography=typography;headingColor=Definition.goldColor;headingFont=font;
            foreach(var section in sectionTitles)
            {
                var caption=section.Caption;
                if(!changed&&section.LastCaption==caption.text)continue;
                section.LastCaption=caption.text;
                float width=Mathf.Max(1,Definition.contentWidth-2*Definition.sectionHeadingInset),height=Definition.sectionHeadingHeight;
                section.Root.sizeDelta=new Vector2(width,height);
                section.Root.anchoredPosition=new Vector2(Definition.sectionHeadingInset,section.Root.anchoredPosition.y);
                caption.font=LocalizationFonts.For(font,caption.text);caption.fontSize=caption.resizeTextMaxSize=Definition.sectionHeadingFontSize;
                caption.resizeTextMinSize=Mathf.Min(Definition.bodyFontSize,Definition.sectionHeadingFontSize);caption.color=Definition.goldColor;
                float textWidth=Mathf.Clamp(caption.preferredWidth+2,1,width*Definition.sectionHeadingMaximumWidth);
                var rect=caption.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
                rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(textWidth,height);
                float lineWidth=Mathf.Max(0,(width-textWidth)*.5f-Definition.sectionDividerGap);
                PlaceDivider(section.Left,false);PlaceDivider(section.Right,true);
                void PlaceDivider(Image line,bool right)
                {
                    var lineRect=line.rectTransform;lineRect.anchorMin=lineRect.anchorMax=lineRect.pivot=new Vector2(right?1:0,.5f);
                    lineRect.anchoredPosition=Vector2.zero;lineRect.sizeDelta=new Vector2(lineWidth,Definition.sectionDividerThickness);line.color=Definition.goldColor;
                }
            }
        }
        private Text RowLabel(string name, out RectTransform row)
        {
            row = ManagementWidgets.Rect(SettingsContent, name + " row", new Vector2(0, nextRow), new Vector2(Definition.contentWidth, Definition.rowHeight));
            nextRow += Definition.rowHeight;
            return art.Label(row, name, Definition.labelRectInRow);
        }
        private void RowLabel(string name, string key, out RectTransform row)
        { var label = RowLabel(name, out row); Loc.Set(label, key); }
        private void Register(Component component) => locations[component.name] = (RectTransform)component.transform;
        private void HideMenu(RectTransform menu)
        {
            if (menu == null || !menu.gameObject.activeSelf) return;
            underlyingMenus.Add(menu.gameObject); menu.gameObject.SetActive(false);
        }
        private void RestoreUnderlyingMenus()
        {
            foreach (var menu in underlyingMenus) if (menu != null) menu.SetActive(true);
            underlyingMenus.Clear();
        }
        private Image MakeImage(string name, Rect rectangle, Sprite sprite, Color tint, bool preserveAspect = true)
        {
            var image = ManagementWidgets.Rect(LayoutRoot, name, rectangle.position, rectangle.size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = tint; image.raycastTarget = false; image.preserveAspect = sprite != null && preserveAspect;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); return image;
        }

        /// <summary>Editor tools can navigate to a section without introducing category controls.</summary>
        public void SelectCategory(SettingsCategory category) => ScrollTo(category + " section");
        public void ScrollTo(string stableControlName)
        {
            if (!locations.TryGetValue(stableControlName, out var target)) return;
            HideDropdowns(); Canvas.ForceUpdateCanvases();
            target.GetWorldCorners(corners);
            float top = -SettingsContent.InverseTransformPoint(corners[1]).y;
            float bottom = -SettingsContent.InverseTransformPoint(corners[0]).y;
            float overflow = Mathf.Max(0, SettingsContent.rect.height - SettingsScroll.viewport.rect.height);
            SetScroll(Mathf.Clamp((top + bottom - SettingsScroll.viewport.rect.height) * .5f, 0, overflow));
        }
        private void SetScroll(float y)
        {
            SettingsScroll.StopMovement();
            SettingsContent.anchoredPosition = new Vector2(0, y);
            Canvas.ForceUpdateCanvases();
        }
        private void KeepSelectedVisible(GameObject selected)
        {
            if (selected == null || AnyDropdownOpen()) return;
            var target = selected.transform as RectTransform;
            if (target == null || !target.IsChildOf(SettingsContent)) return;
            target.GetWorldCorners(corners);
            float top = -SettingsContent.InverseTransformPoint(corners[1]).y;
            float bottom = -SettingsContent.InverseTransformPoint(corners[0]).y;
            float current = SettingsContent.anchoredPosition.y, height = SettingsScroll.viewport.rect.height;
            if (top < current) SetScroll(Mathf.Max(0, top - 8));
            else if (bottom > current + height) SetScroll(Mathf.Min(SettingsContent.rect.height - height, bottom - height + 8));
        }
        private void FocusInitial()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(CancelButton.gameObject);
        }
        private void Changed(Action action)
        {
            if (refreshing) return;
            action(); Refresh(); Loc.Set(notice, "ui.options.pending_changes");
        }
        private void Update() => GameInput.UpdateCapture();
        private void Refresh()
        {
            if (volume == null || Draft == null) return;
            refreshing = true;
            volume.SetValueWithoutNotify(Draft.MasterVolume); movement.SetValueWithoutNotify(Draft.MoveSensitivity);
            rotation.SetValueWithoutNotify(Draft.RotationSensitivity); zoom.SetValueWithoutNotify(Draft.ZoomSensitivity);
            interfaceScale.SetValueWithoutNotify(Draft.UIScale);
            SetOptions(display, WindowModeNames()); SetOptions(quality, QualityNames()); SetOptions(language, LanguageNames());
            SetOptions(cartoon, OnOffNames()); SetOptions(antiAliasing, AntiAliasingNames()); SetOptions(vSync, OnOffNames());
            cartoon.SetValueWithoutNotify(Draft.CartoonShader ? 1 : 0);
            antiAliasing.SetValueWithoutNotify((int)Draft.AntiAliasing);
            vSync.SetValueWithoutNotify(Draft.VSync ? 1 : 0);
            language.SetValueWithoutNotify((int)Draft.Language); display.SetValueWithoutNotify(Draft.WindowMode); quality.SetValueWithoutNotify(Draft.Quality);
            Loc.Set(volumeLabel, "ui.settings.volume_value", Draft.MasterVolume);
            Loc.Set(movementLabel, "ui.settings.movement_value", Draft.MoveSensitivity);
            Loc.Set(rotationLabel, "ui.settings.rotation_value", Draft.RotationSensitivity);
            Loc.Set(zoomLabel, "ui.settings.zoom_value", Draft.ZoomSensitivity);
            Loc.Set(scaleLabel, "ui.settings.scale_value", Draft.UIScale);
            bool defaults = Draft.GetKey(GameplayAction.MoveForward) == GameInput.DefaultKey(GameplayAction.MoveForward)
                && Draft.GetKey(GameplayAction.MoveBack) == GameInput.DefaultKey(GameplayAction.MoveBack)
                && Draft.GetKey(GameplayAction.MoveLeft) == GameInput.DefaultKey(GameplayAction.MoveLeft)
                && Draft.GetKey(GameplayAction.MoveRight) == GameInput.DefaultKey(GameplayAction.MoveRight);
            string caption = defaults ? Loc.Text("ui.settings.default_movement") : string.Join("/", Draft.KeyCaption(GameplayAction.MoveForward),
                Draft.KeyCaption(GameplayAction.MoveLeft), Draft.KeyCaption(GameplayAction.MoveBack), Draft.KeyCaption(GameplayAction.MoveRight)) + " / " + Loc.Text("ui.settings.arrows");
            Loc.Set(movementKeys, "ui.settings.movement_instructions", caption,
                Draft.KeyCaption(GameplayAction.RotateLeft), Draft.KeyCaption(GameplayAction.RotateRight),
                Draft.KeyCaption(GameplayAction.TiltSteeper), Draft.KeyCaption(GameplayAction.TiltFlatter), Draft.KeyCaption(GameplayAction.ResetTilt));
            foreach (var pair in bindingButtons) pair.Value.GetComponentInChildren<Text>().text = Draft.KeyCaption(pair.Key);
            refreshing = false;
        }
        private static string[] WindowModeNames() => new[] { Loc.Text("ui.settings.windowed"), Loc.Text("ui.settings.borderless"), Loc.Text("ui.settings.exclusive") };
        private static string[] OnOffNames() => new[] { Loc.Text("ui.settings.off"), Loc.Text("ui.settings.on") };
        private static string[] AntiAliasingNames() => new[] { Loc.Text("ui.settings.off"), Loc.Text("ui.settings.fxaa"),
            Loc.Text("ui.settings.smaa_low"), Loc.Text("ui.settings.smaa_medium"), Loc.Text("ui.settings.smaa_high") };
        private static string[] QualityNames()
        {
            var names = QualitySettings.names;
            return names.Length == 0 ? new[] { Loc.Text("ui.settings.default_quality") } : Array.ConvertAll(names, name => Loc.Resolve("quality." + name));
        }
        private static string[] LanguageNames() => Array.ConvertAll((GameLanguage[])Enum.GetValues(typeof(GameLanguage)), value => Loc.Text("language." + value));
        private static void SetOptions(Dropdown target, string[] values)
        {
            if (target == null) return;
            if (target.options.Count != values.Length) { target.ClearOptions(); target.AddOptions(new List<string>(values)); }
            else for (int i = 0; i < values.Length; i++) target.options[i].text = values[i];
            target.RefreshShownValue();
        }
        private bool AnyDropdownOpen()
            => (display != null && display.transform.Find("Dropdown List") != null)
                || (quality != null && quality.transform.Find("Dropdown List") != null)
                || (cartoon != null && cartoon.transform.Find("Dropdown List") != null)
                || (antiAliasing != null && antiAliasing.transform.Find("Dropdown List") != null)
                || (vSync != null && vSync.transform.Find("Dropdown List") != null)
                || (language != null && language.transform.Find("Dropdown List") != null);
        private void HideDropdowns()
        {
            // Dropdown.Hide selects its control even when no popup is open. Leave closed
            // selectors alone so scrolling/navigation cannot steal focus to an offscreen row.
            HideDropdown(display); HideDropdown(quality); HideDropdown(cartoon); HideDropdown(antiAliasing);
            HideDropdown(vSync); HideDropdown(language); dropdownWasOpen = false;
        }
        private static void HideDropdown(Dropdown dropdown)
        { if (dropdown != null && dropdown.transform.Find("Dropdown List") != null) dropdown.Hide(); }
        private static void Place(RectTransform target, Rect rect)
        { target.anchoredPosition = new Vector2(rect.x, -rect.y); target.sizeDelta = rect.size; }
        public void RefreshLayout()
        {
            if (Definition == null || canvasRect == null || LayoutRoot == null) return;
            Vector2 size = Vector2.Max(Vector2.one, Definition.referenceSize);
            LayoutRoot.sizeDelta = size; LayoutRoot.anchoredPosition = Definition.position;
            LayoutRoot.localScale = Vector3.one * Mathf.Max(.01f, Mathf.Min(canvasRect.rect.width / size.x, canvasRect.rect.height / size.y) * Mathf.Clamp(Definition.scale, .5f, 1.5f));
            Place(FrameImage.rectTransform, Definition.frameRect); Place(HeaderImage.rectTransform, Definition.headerRect);
            Place(bodyFill.rectTransform, Definition.bodyRect); Place(body, Definition.bodyRect); Place(title.rectTransform, Definition.titleRect);
            FrameImage.sprite = Definition.frame; HeaderImage.sprite = Definition.header; bodyFill.color = Color.clear;
            title.font = Definition.titleFont != null ? Definition.titleFont : Definition.bodyFont; title.fontSize = Definition.titleFontSize;
            var rect = Definition.bodyRect;
            Place(border[0].rectTransform, new Rect(rect.x, rect.y, rect.width, 2));
            Place(border[1].rectTransform, new Rect(rect.x, rect.yMax - 2, rect.width, 2));
            Place(border[2].rectTransform, new Rect(rect.x, rect.y, 2, rect.height));
            Place(border[3].rectTransform, new Rect(rect.xMax - 2, rect.y, 2, rect.height));
            foreach (var line in border) line.color = Definition.goldColor;
            Place(SettingsScroll.viewport, Definition.viewportRect);
            Place((RectTransform)SettingsScroll.verticalScrollbar.transform, Definition.scrollbarRect);
            SettingsScroll.scrollSensitivity = Definition.scrollSensitivity;
            Place((RectTransform)CancelButton.transform, Definition.actionRects[0]);
            Place((RectTransform)ResetButton.transform, Definition.actionRects[1]);
            Place((RectTransform)ApplyButton.transform, Definition.actionRects[2]);
            Place(notice.rectTransform, Definition.feedbackRect);
            RefreshSectionTitles();
        }
        private void LateUpdate()
        {
            RefreshLayout(); dropdownWasOpen = AnyDropdownOpen();
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != lastSelection) { lastSelection = selected; KeepSelectedVisible(selected); }
        }
        private void OnDestroy()
        {
            GameInput.CancelCapture(); RestoreUnderlyingMenus(); art?.Dispose();
            if (active == this) active = null;
        }
    }
}
