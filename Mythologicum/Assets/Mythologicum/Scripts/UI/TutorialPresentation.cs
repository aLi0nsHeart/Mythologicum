using System;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Compact objectives and a manager briefing, using the shared exhibition skin.</summary>
    public sealed class TutorialPresentation : MonoBehaviour
    {
        public Text ObjectiveText { get; private set; }
        public Text DialogueText { get; private set; }
        public Button ContinueButton { get; private set; }
        public Button ReviewButton { get; private set; }
        public Button EndButton { get; private set; }
        public Image Portrait { get; private set; }
        public RectTransform Dialogue { get; private set; }
        public RectTransform Objectives { get; private set; }
        private TutorialDefinition definition;
        private RectTransform canvas, layout;
        private CanvasGroup visibility;
        private Text title, manager, progress;
        public static TutorialPresentation Create(Canvas canvas, TutorialDefinition definition, Action next, Action review, Action end)
        {
            var root = ManagementWidgets.Rect(canvas.transform, "Tutorial guidance", Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            var view = root.gameObject.AddComponent<TutorialPresentation>(); view.definition = definition;
            view.canvas = (RectTransform)canvas.transform; view.visibility = root.gameObject.AddComponent<CanvasGroup>();
            view.layout = ManagementWidgets.Rect(root, "Tutorial reference layout", Vector2.zero, definition.referenceSize);
            view.layout.anchorMin = view.layout.anchorMax = view.layout.pivot = new Vector2(0, 1);
            var skin = ExhibitionSkinDefinition.Current;
            view.Objectives = (RectTransform)ExhibitionSurface.Create(view.layout, "Current tutorial objective", definition.objectivesRect, skin).transform;
            view.title = view.Label(view.Objectives, "Objective title", definition.objectiveTitleRect, definition.titleSize, true);
            view.ObjectiveText = view.Label(view.Objectives, "Objective instructions", definition.objectiveTextRect, definition.objectiveSize);
            view.progress = view.Label(view.Objectives, "Tutorial progress", definition.objectiveProgressRect, definition.objectiveSize);
            view.ReviewButton = view.Button(view.Objectives, "Review briefing", definition.reviewRect, "tutorial.review", review);
            view.Dialogue = (RectTransform)ExhibitionSurface.Create(view.layout, "Park manager dialogue", definition.dialogueRect, skin).transform;
            var portrait = ExhibitionSurface.Create(view.Dialogue, "Manager portrait frame", definition.portraitRect, skin);
            var image = ManagementWidgets.Rect(portrait.transform, "Manager silhouette", Vector2.one * 6, definition.portraitRect.size - Vector2.one * 12).gameObject.AddComponent<Image>();
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = Vector2.one * .5f;
            image.rectTransform.anchoredPosition = Vector2.zero;
            image.sprite = definition.managerPortrait; image.preserveAspect = true; image.raycastTarget = false; view.Portrait = image;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
            view.manager = view.Label(view.Dialogue, "Manager name", definition.managerRect, definition.titleSize, true);
            var body = ExhibitionSurface.Create(view.Dialogue, "Manager message", definition.textRect, skin);
            view.DialogueText = view.Label(body.transform, "Manager instructions", new Rect(14, 10, definition.textRect.width - 28, definition.textRect.height - 20), definition.bodySize);
            view.ContinueButton = view.Button(view.Dialogue, "Continue tutorial", definition.continueRect, "tutorial.continue", next);
            view.EndButton = view.Button(view.Dialogue, "End tutorial", definition.endRect, "tutorial.end", end);
            view.RefreshLayout(); return view;
        }
        private Text Label(Transform parent, string name, Rect rectangle, int size, bool heading = false)
        {
            var label = ManagementWidgets.Label(parent, name, rectangle.position, rectangle.size, size);
            label.alignment = TextAnchor.UpperLeft; label.raycastTarget = false;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 16; label.resizeTextMaxSize = size;
            label.color = heading ? ExhibitionSkinDefinition.Current.palette.gold : ExhibitionSkinDefinition.Current.palette.text;
            label.font = definition.font; UIThemeElement.Mark(label.gameObject, UIThemeRole.Ignore); return label;
        }
        private Button Button(Transform parent, string name, Rect rectangle, string id, Action action)
        {
            var button = ManagementWidgets.Button(parent, name, rectangle.position, rectangle.size, action, definition.objectiveSize);
            var label = button.GetComponentInChildren<Text>(); label.font = definition.font;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 14; label.resizeTextMaxSize = definition.objectiveSize;
            Loc.Set(label, id); ExhibitionButtonSkin.Apply(button, ExhibitionSkinDefinition.Current, label); return button;
        }
        private void SetLabel(Text label, string value)
        { label.font = LocalizationFonts.For(definition.font, value); if (label.text != value) label.text = value; }
        public void Show(TutorialStep step, bool dialogue, int complete, int total)
        {
            SetLabel(title, Loc.Resolve(step.title)); SetLabel(ObjectiveText, StepText(step.objective, step.goal));
            SetLabel(manager, Loc.Resolve(definition.managerName)); SetLabel(DialogueText, StepText(step.dialogue, step.goal));
            SetLabel(progress, Loc.Format("tutorial.progress", complete + 1, total));
            SetLabel(ContinueButton.GetComponentInChildren<Text>(), Loc.Text("tutorial.continue"));
            SetLabel(ReviewButton.GetComponentInChildren<Text>(), Loc.Text("tutorial.review"));
            SetLabel(EndButton.GetComponentInChildren<Text>(), Loc.Text("tutorial.end"));
            Dialogue.gameObject.SetActive(dialogue);
        }
        private static string StepText(string id, TutorialGoal goal)
        {
            if (goal == TutorialGoal.MoveCamera) return Loc.Format(id, GameInput.KeyCaption(GameplayAction.MoveForward), GameInput.KeyCaption(GameplayAction.MoveLeft), GameInput.KeyCaption(GameplayAction.MoveBack), GameInput.KeyCaption(GameplayAction.MoveRight));
            if (goal == TutorialGoal.RotateCamera) return Loc.Format(id,
                GameInput.KeyCaption(GameplayAction.RotateLeft), GameInput.KeyCaption(GameplayAction.RotateRight),
                GameInput.KeyCaption(GameplayAction.TiltSteeper), GameInput.KeyCaption(GameplayAction.TiltFlatter), GameInput.KeyCaption(GameplayAction.ResetTilt));
            if (goal == TutorialGoal.PlaceBuilding || goal == TutorialGoal.OpenBuilding) return Loc.Format(id, GameInput.KeyCaption(GameplayAction.RotateBuilding));
            return Loc.Resolve(id);
        }
        public void SetVisible(bool value)
        {
            visibility.alpha = value ? 1 : 0; visibility.interactable = visibility.blocksRaycasts = value;
        }
        private void RefreshLayout()
        {
            if (canvas == null || definition == null) return;
            float scale = Mathf.Min(canvas.rect.width / definition.referenceSize.x, canvas.rect.height / definition.referenceSize.y);
            layout.localScale = Vector3.one * Mathf.Max(.1f, scale);
        }
        private void OnRectTransformDimensionsChange() => RefreshLayout();
    }
}
