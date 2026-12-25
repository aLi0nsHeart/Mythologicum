using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run -batchmode -executeMethod CreatureAvailabilityValidation.Start in a disposable LocalCache project.
[InitializeOnLoad]
public static class CreatureAvailabilityValidation
{
    const string Key = "CreatureAvailabilityValidation";
    static IEnumerator run;
    static double deadline;
    static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

    static CreatureAvailabilityValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            deadline = EditorApplication.timeSinceStartup + 300;
            run = Test();
        };
        EditorApplication.update += () =>
        {
            if (run == null || !Application.isPlaying) return;
            try
            {
                Check(!SceneTransition.HasFailed && EditorApplication.timeSinceStartup < deadline, "Scene load failed or timed out");
                if (run.MoveNext()) return;
                run = null;
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { run = null; Debug.LogException(ex); EditorApplication.Exit(1); }
        };
    }

    public static void Start()
    {
        Check(Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"), "Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = Key;
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }

    static IEnumerator Test()
    {
        while (!Object.FindFirstObjectByType<MainMenuPresentation>()) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            cityPark=true, seed=93742, width=32, depth=32, forestDensity=0, relief=0, ponds=NaturalPondMode.None });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true) yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();
        park.enabled=false;
        Time.timeScale=0;
        var catalog=Resources.LoadAll<CreatureDefinition>("Creatures");
        var active=catalog.Where(c=>c.active).Select(c=>c.name).ToHashSet();
        Check(active.Contains("Goat"), "Goat must be active");
        var book=Field<EncyclopediaPresentation>(park,"encyclopedia");
        foreach(var c in catalog)
        {
            Check(book.HasSpecies(c)==c.active, "Encyclopedia visibility "+c.name);
            if(!c.active) Check(!book.OpenSpecies(c), "Inactive direct article "+c.name);
        }
        Check(book.OpenSpecies(catalog.Single(c=>c.name=="Goat")), "Goat article");
        book.Close();
        var authored=Resources.Load<ProgressionDefinition>("Progression/DefaultProgression").rules;
        var map=Field<ProgressionPresentation>(park,"management");
        map.OpenExpeditions(null);
        var pins=Field<List<KeyValuePair<ExpeditionRegion,Button>>>(map,"pins");
        Check(pins.Count==23, "Region count");
        foreach(var pin in pins)
        {
            pin.Value.onClick.Invoke();
            var region=authored.regions.Single(r=>r.id==pin.Key.id);
            Check(region.species.Where(active.Contains).SequenceEqual(map.RegionDetails.SpeciesIds), "Roster "+region.id);
            foreach(var d in authored.difficulties)
                Check(park.Progression.Eligible(region.id,d.id).All(active.Contains), "Inactive reward "+region.id);
            if(!map.RegionDetails.SpeciesIds.Any())
                Check(!park.Progression.RegionHasCreatures(region.id) && !Field<Button>(map,"send").interactable &&
                    !Field<Button>(map,"buyRegion").interactable, "Empty region "+region.id);
        }
        map.Close();
        var sample=authored.WithActiveSpecies(id=>id=="Chupacabra");
        Check(sample.regions.Single(r=>r.id=="central-america").species.SequenceEqual(new[]{"Chupacabra"}), "Reactivation");
        var grid=Field<SquareBuildGrid>(park,"grid");
        var gate=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(b=>b.kind==BuildingKind.ParkEntrance);
        Check(Field<BuildingConstruction>(park,"buildingConstruction").TryPlace(grid.SnapEntrance(gate,grid.CellCenter(new Vector2Int(16,0)))),"Gate");
        DeveloperMode.SetEnabled(true);
        var palette=Field<ConstructionPalette>(park,"palette");
        palette.Toggle(ConstructionCategory.Creatures);
        var buttons=Field<List<KeyValuePair<CreatureDefinition,Button>>>(palette,"creatureButtons");
        Check(buttons.Count==catalog.Length && buttons.All(b=>b.Value.interactable), "All species available to developers");
        var test=buttons.Single(b=>b.Key.name=="Chupacabra");
        test.Value.onClick.Invoke();
        var world=Field<CreatureWorld>(park,"creatureWorld");
        Check(Field<CreatureDefinition>(park,"selectedCreature")==test.Key &&
            world.TrySpawnForTesting(test.Key,new Vector2Int(16,16)), "Developer placement");
        DeveloperMode.SetEnabled(false);
        Check(!world.TrySpawnForTesting(test.Key,new Vector2Int(12,12)), "Normal mode blocks developer placement");
        var save=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));
        save.progression.inventory.Add(new CreatureStock{species=test.Key.name,count=2});
        park.ValidateSave(save);
        ParkSaveStore.Pending=save;
        SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()==park ||
              Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true) yield return null;
        var loaded=Object.FindFirstObjectByType<BuildModeController>();
        Check(loaded.Progression.Stock(test.Key.name)==2 && Field<CreatureWorld>(loaded,"creatureWorld").Agents.Any(a=>a.Definition==test.Key),
            "Preserve saved stock and placed creatures");
        Debug.Log($"AVAILABILITY PASS active={string.Join(",",active)} developer={buttons.Count} regions={pins.Count} saved stock and placement");
    }
}
