using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Native controls, preview fidelity and cancellation; run in SceneTransitionNativeChecks' isolated project.</summary>
public static class ArtDecoMapSetupChecks
{
    public static int Checks { get; private set; }
    private static string Captures => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "ArtDecoMapSetupValidation");
    private static void Check(bool value, string message)
    { Checks++; if (!value) throw new Exception(message); Debug.Log("MAP SETUP PASS: " + message); }
    public static IEnumerator Run()
    {
        Checks = 0;
        var main = Object.FindFirstObjectByType<MainMenuPresentation>();
        var originalScene = SceneManager.GetActiveScene();
        var originalRandom = UnityEngine.Random.state;
        float originalTime = Time.timeScale;
        MapGenerationOptions submitted = null;
        var setup = NewGameSetup.Open(SceneTransition.GameplayCanvas, value => submitted = value);
        try
        {
            Check(originalRandom.Equals(UnityEngine.Random.state), "opening setup leaves gameplay randomness untouched");
            yield return null;
            Check(setup.Definition == Resources.Load<MapGenerationMenuDefinition>("ArtDecoMapGeneration")
                && setup.Definition.font == UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Mythologicum/UI/Fonts/BebasNeue.ttf"),
                "Unity imports the editable map screen and BebasNeue font");
            Check(!main.LayoutRoot.gameObject.activeSelf && setup.GetComponentsInChildren<ScrollRect>(true).Length == 0,
                "the map setup replaces the main-menu controls without scrolling panels");
            Check(setup.PreviewImage.texture != null && setup.PreviewField != null && setup.PreviewGenerationCount == 1,
                "opening the screen immediately generates one real terrain preview");
            foreach (var text in setup.GetComponentsInChildren<Text>(true))
                Check(text.font == setup.Definition.font, "BebasNeue is used by " + text.name);
            Check(!setup.GetComponentsInChildren<Button>(true).Any(button => button.name == "Close"),
                "the redundant top-right close button is absent");
            foreach (var title in setup.GetComponentsInChildren<Text>().Where(text => text.name.EndsWith(" heading")))
            {
                Check(title.alignment == TextAnchor.MiddleCenter, title.name + " centers its text");
                if (title.transform.parent.GetComponent<HorizontalLayoutGroup>() != null)
                {
                    var line = (RectTransform)title.transform.parent.parent;
                    Check(Mathf.Abs(line.InverseTransformPoint(title.rectTransform.TransformPoint(title.rectTransform.rect.center)).x - line.rect.center.x) < 1,
                        title.name + " sits in the middle of its divider line");
                }
            }
            foreach (var slider in new[] { setup.ReliefSlider, setup.FeatureSlider, setup.ForestSlider })
                Check(slider.fillRect.GetComponent<Image>().sprite != null && slider.fillRect.GetComponent<Image>().color == Color.white,
                    slider.name + " retains the contrasting shared red fill artwork");
            EventSystem.current.SetSelectedGameObject(null);
            Check(setup.CreateButton.transform.Find("Pattern mask/Pattern").GetComponent<RawImage>().texture == setup.Definition.buttonPattern.texture,
                "Create Park uses the same normal blue pattern as other actions");
            foreach (var button in new[] { setup.RandomSeedButton, setup.CreateButton, setup.CancelButton, setup.SizeButtons[0], setup.StyleButtons[0] })
            {
                var pattern = button.transform.Find("Pattern mask/Pattern").GetComponent<RawImage>();
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Check(pattern.texture == setup.Definition.selectedButtonPattern.texture && button.colors.highlightedColor == setup.Definition.selectedTextColor,
                    button.name + " uses gold artwork and dark text on pointer hover");
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Check(pattern.texture == setup.Definition.buttonPattern.texture, button.name + " restores blue artwork after pointer exit");
            }
            foreach (int i in new[] { 0, 1, 2 })
            {
                setup.SizeButtons[i].onClick.Invoke(); setup.FlushPreview();
                Check(setup.CurrentOptions.width == new[] { 32, 50, 72 }[i] && setup.CurrentOptions.depth == setup.CurrentOptions.width,
                    "map size buttons retain the supported square-grid dimensions");
            }
            for (int i = 0; i < setup.StyleButtons.Count; i++)
            {
                setup.StyleButtons[i].onClick.Invoke(); setup.FlushPreview();
                var preset = setup.Definition.terrainPresets[i];
                Check(setup.CurrentOptions.relief == preset.relief && setup.CurrentOptions.featureSize == preset.featureSize,
                    "terrain style applies the actual configured preset");
            }
            setup.SizeButtons[1].onClick.Invoke(); setup.StyleButtons[1].onClick.Invoke();
            setup.SeedField.text = "2471"; setup.FlushPreview(); yield return null;
            Check(setup.CurrentOptions.Validate(out _), "the default setup remains valid for the real generator");
            Capture("Map-1920x1080", setup, 1920, 1080);
            Capture("Map-1280x720", setup, 1280, 720);
            Capture("Map-2560x1080", setup, 2560, 1080);
            Capture("Map-800x600", setup, 800, 600);
            var hover = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(setup.CreateButton.gameObject, hover, ExecuteEvents.pointerEnterHandler);
            Capture("Map-create-hover", setup, 1280, 720, setup.CreateButton);
            ExecuteEvents.Execute(setup.CreateButton.gameObject, hover, ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(setup.SizeButtons[1].gameObject, hover, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(setup.SizeButtons[1].gameObject, hover, ExecuteEvents.pointerExitHandler);
            Check(setup.SizeButtons[1].transform.Find("Pattern mask/Pattern").GetComponent<RawImage>().texture == setup.Definition.selectedButtonPattern.texture,
                "the chosen size stays gold after hover ends");
            int generationCount = setup.PreviewGenerationCount;
            for (int frame = 0; frame < 5; frame++) yield return null;
            Check(setup.PreviewGenerationCount == generationCount, "an idle screen does not regenerate the preview each frame");
            setup.ReliefSlider.value = 4.5f; setup.FeatureSlider.value = 42; setup.ForestSlider.value = .35f; setup.FlushPreview();
            var options = setup.CurrentOptions;
            Check(Mathf.Approximately(options.relief, 4.5f) && Mathf.Approximately(options.featureSize, 42) && Mathf.Approximately(options.forestDensity, .35f),
                "advanced controls update the same options used for park creation");
            var field = options.CreateHeightField();
            foreach (var point in new[] { new Vector2(.5f, .5f), new Vector2(12.25f, 18.5f), new Vector2(37.8f, 40.1f) })
                Check(Mathf.Abs(field.Sample(point.x, point.y) - setup.PreviewField.Sample(point.x, point.y)) < .0001f,
                    "preview elevations match the actual selected terrain rules");
            var pixels = ((Texture2D)setup.PreviewImage.texture).GetPixels32();
            setup.SeedField.text = "2472"; setup.FlushPreview(); setup.SeedField.text = "2471"; setup.FlushPreview();
            Check(pixels.SequenceEqual(((Texture2D)setup.PreviewImage.texture).GetPixels32()), "returning to the same settings reproduces the same preview pixels");
            setup.SeedField.text = "";
            setup.CreateButton.onClick.Invoke();
            Check(!setup.CreateButton.interactable && submitted == null && NewGameSetup.IsOpen, "an empty seed cannot start a park");
            ExecuteEvents.Execute(setup.CreateButton.gameObject, hover, ExecuteEvents.pointerEnterHandler);
            Check(setup.CreateButton.transform.Find("Pattern mask/Pattern").GetComponent<RawImage>().texture == setup.Definition.buttonPattern.texture,
                "disabled Create Park does not show an enabled gold hover state");
            ExecuteEvents.Execute(setup.CreateButton.gameObject, hover, ExecuteEvents.pointerExitHandler);
            Capture("Map-invalid-seed", setup, 1280, 720);
            setup.SeedField.text = "99999999999";
            Check(!setup.CreateButton.interactable, "an out-of-range seed disables Create Park");
            setup.SeedField.text = int.MinValue.ToString(System.Globalization.CultureInfo.InvariantCulture); setup.FlushPreview();
            Check(setup.CreateButton.interactable && setup.CurrentOptions.seed == int.MinValue, "the full signed integer seed range remains available");
            var beforePreview = UnityEngine.Random.state;
            setup.RandomSeedButton.onClick.Invoke(); setup.FlushPreview();
            Check(setup.CreateButton.interactable && setup.CurrentOptions.seed.ToString(System.Globalization.CultureInfo.InvariantCulture) == setup.SeedField.text,
                "Random seed updates both the field and the generator options");
            Check(beforePreview.Equals(UnityEngine.Random.state), "random seed selection and preview generation leave gameplay randomness untouched");
            setup.CancelButton.onClick.Invoke(); yield return null;
            Check(!NewGameSetup.IsOpen && submitted == null && main.LayoutRoot.gameObject.activeSelf,
                "Cancel restores the main menu without creating a park");
            setup = NewGameSetup.Open(SceneTransition.GameplayCanvas, value => submitted = value);
            Check(setup.CurrentOptions.seed == 2471 && setup.CurrentOptions.width == 50, "cancelled edits do not become the next new-park defaults");
            setup.SeedField.text = "123456"; var expected = setup.CurrentOptions;
            setup.CreateButton.onClick.Invoke(); setup.CreateButton.onClick.Invoke(); yield return null;
            Check(submitted != null && submitted.seed == expected.seed && submitted.width == expected.width && !NewGameSetup.IsOpen,
                "Create Park submits valid selected options and closes the setup");
            submitted.seed = 7;
            setup = NewGameSetup.Open(SceneTransition.GameplayCanvas, value => { });
            Check(setup.CurrentOptions.seed == 123456, "last-used settings own a clone independent of the creation callback");
            setup.CancelButton.onClick.Invoke(); yield return null;
            Check(!NewGameSetup.IsOpen && SceneManager.GetActiveScene() == originalScene && Mathf.Approximately(Time.timeScale, originalTime),
                "Cancel preserves the current scene and simulation speed");
        }
        finally { if (NewGameSetup.IsOpen) Object.FindFirstObjectByType<NewGameSetup>().Close(); }
        yield return null;
    }
    private static void Capture(string name, NewGameSetup setup, int width, int height, Button hovered = null)
    {
        Directory.CreateDirectory(Captures);
        var canvas = setup.GetComponentInParent<Canvas>(); var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float oldDistance = canvas.planeDistance; var oldActive = RenderTexture.active;
        var scaler = canvas.GetComponent<CanvasScaler>(); bool scalerEnabled = scaler != null && scaler.enabled; float oldScale = canvas.scaleFactor;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); target.Create(); Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            if (scaler != null)
            {
                float x = width / Mathf.Max(1f, scaler.referenceResolution.x), y = height / Mathf.Max(1f, scaler.referenceResolution.y);
                float scale = scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(x, y)
                    : scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink ? Mathf.Max(x, y)
                    : Mathf.Pow(2, Mathf.Lerp(Mathf.Log(x, 2), Mathf.Log(y, 2), scaler.matchWidthOrHeight));
                scaler.enabled = false; canvas.scaleFactor = scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize ? scale : oldScale;
            }
            Canvas.ForceUpdateCanvases(); setup.RefreshLayout(); UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
            foreach (var button in setup.GetComponentsInChildren<Button>())
                if (button.targetGraphic is Text) button.targetGraphic.canvasRenderer.SetColor(!button.interactable ? button.colors.disabledColor
                    : button == hovered ? button.colors.highlightedColor : button.colors.normalColor);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(Captures, name + ".png"), image.EncodeToPNG());
            Check(Mathf.Abs(setup.LayoutRoot.lossyScale.x - setup.LayoutRoot.lossyScale.y) < .001f, name + " scales the layout uniformly");
            Check(Mathf.Abs(setup.PreviewImage.rectTransform.rect.width - setup.PreviewImage.rectTransform.rect.height) < .001f,
                name + " keeps the map preview square");
            foreach (var control in setup.GetComponentsInChildren<Selectable>().Where(c => c.gameObject.activeInHierarchy))
            {
                var rect = (RectTransform)control.transform; var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                    Check(point.x >= -.5f && point.x <= width + .5f && point.y >= -.5f && point.y <= height + .5f,
                        name + " retains " + control.name + " within the viewport");
                }
                if (!control.interactable) continue;
                var hits = new List<RaycastResult>();
                var pointCentre = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = pointCentre }, hits);
                var hit = hits.FirstOrDefault(value => value.module is GraphicRaycaster);
                Check(hit.gameObject != null && hit.gameObject.GetComponentInParent<Selectable>() == control,
                    name + " accepts pointer input on " + control.name);
            }
            foreach (var text in setup.GetComponentsInChildren<Text>())
                Check(text.font != null && text.preferredHeight <= text.rectTransform.rect.height + 4,
                    name + " retains fitting text: " + text.name + " (preferred " + text.preferredHeight + ", available " + text.rectTransform.rect.height + ")");
            foreach (var line in setup.GetComponentsInChildren<LoadingScreenRoundedGraphic>().Where(graphic => graphic.name.EndsWith("divider")))
                Check(line.GetPixelAdjustedRect().height > 0, name + " keeps heading dividers visible after pixel alignment");
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            if (scaler != null) scaler.enabled = scalerEnabled; canvas.scaleFactor = oldScale;
            RenderTexture.active = oldActive; if (image != null) Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target);
            Canvas.ForceUpdateCanvases(); setup.RefreshLayout();
        }
    }
}
