using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Imported creature ground preferences, research unlocks and the actual encyclopedia article.</summary>
[InitializeOnLoad]
public static class CreatureGroundPreferencesValidation
{
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureGroundPreferencesResults.txt");
    static CreatureGroundPreferencesValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CreatureGroundPreferences.running", false)) return;
            SessionState.SetBool("CreatureGroundPreferences.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 120) throw new Exception("Encyclopedia validation timed out");
                if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " imported creature, research-gating and encyclopedia UI checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null;
                File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "CreatureGroundPreferencesValidation";
        checks = 0; if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("CreatureGroundPreferences.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool yes, string why) { checks++; if (!yes) throw new Exception(why); }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var oldLanguage = Loc.Language; Loc.SetLanguage(GameLanguage.ENGLISH);
        var roster = Resources.LoadAll<CreatureDefinition>("Creatures");
        var probe = Object.Instantiate(roster.First()); probe.name = "GroundPreferenceProbe"; probe.biography = "";
        probe.habitat = new CreatureHabitatSettings { preferences = new[] {
            new CreatureBiomePreference { biome = HabitatBiome.Grass, minimumFraction = .6f },
            new CreatureBiomePreference { biome = HabitatBiome.Stone, maximumFraction = .2f },
            new CreatureBiomePreference { biome = HabitatBiome.Sand, minimumFraction = .125f, maximumFraction = .375f },
            new CreatureBiomePreference { biome = HabitatBiome.Dirt, minimumFraction = .5f, weight = 0 } } };
        var research = new SpeciesResearch(roster.Concat(new[] { probe }));
        using (var encyclopedia = new EncyclopediaPresentation(SceneTransition.GameplayCanvas, roster.Concat(new[] { probe }).ToArray(), research))
        {
            try
            {
                var article = encyclopedia.CreatureArticle.Habitat;
                string heading = Loc.Text("research.creature.habitat.ground.heading");
                Check(encyclopedia.OpenSpecies(probe), "Open the creature's actual encyclopedia entry");
                Check(!article.text.Contains(heading), "Ground care knowledge is hidden before research");
                research.Study(probe, 49); encyclopedia.Refresh();
                Check(!article.text.Contains(heading), "Diet discovery does not reveal the habitat notes early");
                research.Study(probe, 1); encyclopedia.Refresh();
                Check(article.text.Contains(heading), "Habitat discovery refreshes the open article with ground preferences");
                Check(article.text.Contains("Grass: at least 60%"), "A minimum-only preference is readable in the actual article");
                Check(article.text.Contains("Stone: at most 20%"), "A maximum-only preference is readable in the actual article");
                Check(article.text.Contains("Sand: 12.5-37.5%"), "A bounded fractional preference keeps both limits and decimal precision");
                Check(!article.text.Contains("Dirt:"), "Disabled preferences do not mislead the player");
                foreach (var species in roster)
                {
                    research.Study(species, 50); Check(encyclopedia.OpenSpecies(species), "Open imported " + species.name);
                    Check(Loc.Has("creature.biography." + species.name.ToLowerInvariant()) || !string.IsNullOrEmpty(species.biography),
                        "Every current species has a localized introduction: " + species.name);
                    Check(!string.IsNullOrWhiteSpace(encyclopedia.CreatureArticle.Overview.text), "The species introduction is visible: " + species.name);
                    Check(article.text.Contains(heading), "Imported species expose habitat ground knowledge: " + species.name);
                    foreach (var preference in species.Habitat.preferences ?? Array.Empty<CreatureBiomePreference>())
                        if (preference != null && preference.weight > 0 && (preference.minimumFraction > 0 || preference.maximumFraction < 1))
                            Check(article.text.Contains(Loc.Enum(preference.biome) + ":"), "The article includes the imported biome preference: " + species.name);
                }
                var aquatic = roster.Single(species => species.name == "Illhveli"); encyclopedia.OpenSpecies(aquatic);
                Check(article.text.Contains(Loc.Text("research.creature.habitat.ground.none"))
                    && article.text.Contains(Loc.Text("research.creature.habitat.aquarium_only")),
                    "No ground preference is explicit without hiding the aquarium-water requirement");
                probe.Habitat.preferences[0].minimumFraction = .75f;
                encyclopedia.OpenSpecies(probe);
                Check(article.text.Contains("Grass: at least 75%"), "Reopening reflects designer changes instead of a hardcoded species description");
                var custom = new SpeciesResearch(new[] { probe }, new SpeciesResearchRules { foodDiscovery = 10, habitatDiscovery = 60 });
                custom.Study(probe, 59); Check(!custom.Description(probe).Contains(heading), "Designer-adjusted research thresholds remain authoritative");
                custom.Study(probe, 1); Check(custom.Description(probe).Contains(heading), "The ground notes unlock at a custom habitat threshold");
                Canvas.ForceUpdateCanvases();
                Check(article.rectTransform.rect.height >= article.preferredHeight, "The longer habitat article remains fully accessible in the existing report area");
                var chupacabra = roster.Single(species => species.name == "Chupacabra");
                research.Study(chupacabra, 50); encyclopedia.OpenSpecies(chupacabra);
                Check(encyclopedia.CreatureArticle.UnlockedStages == 4 && encyclopedia.CreatureArticle.ResearchNotes.Contains(research.DiscoveryDescription(chupacabra, 4)),
                    "Complete research displays all four shared care sections");
                Check(encyclopedia.CreatureArticle.Scroll.vertical, "The longer structured profile remains scrollable");
                Capture(encyclopedia, "Overview-1280", 1280, 720);
                encyclopedia.CreatureArticle.Scroll.verticalNormalizedPosition = 0;
                Capture(encyclopedia, "Care-1280", 1280, 720);
                Capture(encyclopedia, "Care-800", 800, 600);
                encyclopedia.CreatureArticle.Scroll.verticalNormalizedPosition = 1;
                Capture(encyclopedia, "Overview-1920", 1920, 1080);
                probe.biography = "Custom designer biography"; encyclopedia.OpenSpecies(probe);
                Check(encyclopedia.CreatureArticle.Overview.text == probe.biography, "An authored biography still overrides the default introduction");
                var fractional = new SpeciesResearch(new[] { probe }, new SpeciesResearchRules { habitatDiscovery = 50.5f });
                fractional.Study(probe, 50.25f);
                using (var fractionalView = new EncyclopediaPresentation(SceneTransition.GameplayCanvas, new[] { probe }, fractional))
                {
                    fractionalView.OpenSpecies(probe); Check(fractionalView.CreatureArticle.UnlockedStages == 1, "A fractional habitat threshold initially stays locked");
                    fractional.Study(probe, .5f); fractionalView.Refresh();
                    Check(fractionalView.CreatureArticle.UnlockedStages == 2 && fractionalView.CreatureArticle.Habitat.text.Contains(heading),
                        "Crossing a fractional threshold refreshes care notes without waiting for the displayed percentage to change");
                }
            }
            finally { Loc.SetLanguage(oldLanguage); Object.Destroy(probe); }
        }
        yield return null;
    }
    private static void Capture(EncyclopediaPresentation encyclopedia, string name, int width, int height)
    {
        string directory = Path.Combine(Directory.GetCurrentDirectory(), "LocalCache/CreatureEncyclopedia"); Directory.CreateDirectory(directory);
        var view = encyclopedia.View; var canvas = view.GetComponentInParent<Canvas>(); var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float distance = canvas.planeDistance; var target = new RenderTexture(width, height, 24); target.Create();
        var active = RenderTexture.active; Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases(); view.RefreshLayout(); Canvas.ForceUpdateCanvases();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            foreach (var text in encyclopedia.CreatureArticle.Scroll.content.GetComponentsInChildren<Text>())
                Check(text.rectTransform.rect.height + 4 >= text.preferredHeight, "Species article text fits: " + text.name);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = active; camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera;
            canvas.planeDistance = distance; if (image != null) Object.Destroy(image); target.Release(); Object.Destroy(target);
        }
    }
}
