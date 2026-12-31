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

    static void CheckSkeletonVariant(CreatureAgent actor, int variant, string[] equipment, bool checkStates = false)
    {
        // Occupied gravestones hide the model until the sleeping creature wakes.
        var animator = actor.GetComponentInChildren<Animator>(true);
        var label = actor.Definition.name + " variant " + variant;
        Check(actor.VisualVariant == variant && animator != null && animator.runtimeAnimatorController != null && !animator.applyRootMotion,
            label + " uses its animated model");
        var weapons = animator.GetComponentsInChildren<MeshRenderer>(true).Select(mesh => mesh.name)
            .Where(name => name.StartsWith("Skeleton ")).ToArray();
        Check(weapons.Length == equipment.Length && equipment.All(item => weapons.Contains("Skeleton " + item)), label + " equipment");
        if (checkStates)
            foreach (var state in new[] { "idle", "walk_forward", "run_forward", "attack", "hit", "death", "stand_to_sit" })
                Check(animator.HasState(0, Animator.StringToHash("Base Layer." + state)), label + " animation " + state);
    }

    static void CheckFantasyModel(CreatureAgent actor, string model, params string[] equipment)
    {
        var rig = actor.GetComponentInChildren<Animator>(true);
        Check(rig != null && rig.runtimeAnimatorController.name == model && !rig.applyRootMotion, model + " animated rig");
        var props = rig.GetComponentsInChildren<MeshRenderer>(true).Select(m => m.name).ToArray();
        Check(props.Length == equipment.Length && equipment.All(props.Contains), model + " equipment");
        foreach (var state in new[] { "idle", "walk_forward", "run_forward", "attack", "hit", "death", "stand_to_sit" })
            Check(rig.HasState(0, Animator.StringToHash("Base Layer." + state)), model + " animation " + state);
        if (actor.Definition.feedsOnFear)
            Check(rig.HasState(0, Animator.StringToHash("Base Layer.scare")), model + " scare animation");
        if (model == "RakshasaSorcerer")
            Check(rig.HasState(0, Animator.StringToHash("Base Layer.cast")), model + " casting animation");
    }

    // The isolated field is flat, has no barriers and lies outside the park's baked NavMesh.
    sealed class OpenField : ICreaturePathfinder
    {
        public int Revision => 1;
        public bool CanTravel(CreatureTravelProfile profile, Vector3 from, Vector3 to) => true;
        public CreaturePathResult FindPath(CreatureTravelProfile profile, Vector3 start, Vector3 destination,
            CreaturePassage permissions, List<CreatureWaypoint> result)
        {
            result.Clear();
            result.Add(new CreatureWaypoint(start));
            result.Add(new CreatureWaypoint(destination));
            return CreaturePathResult.Complete;
        }
    }

    static void CheckIsonade(CreatureDefinition species, CreatureDefinition fish)
    {
        Check(!species.IsDomestic && species.Aquatic.waterOnly && !species.Aquatic.breathesAir
            && species.Aquatic.swimCycleRate == 4.5f && species.maximumCompanions == 0
            && species.preyTags == (CreatureTags.Fish | CreatureTags.Visitor | CreatureTags.Staff),
            "Isonade is a solitary aquatic predator");
        Check(species.visualPrefab != null, "Isonade prefab imported");
        foreach (var path in AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(species.visualPrefab)))
            if (path.StartsWith("Assets/")) Check(path.StartsWith("Assets/Mythologicum/"), "External shark asset " + path);
        Check(CreaturePreviewCache.TryGet(species, out var sharkPreview) && sharkPreview.Portrait != null
            && sharkPreview.Silhouette != null && sharkPreview.Size.x > 5f, "Isonade portrait and side view");

        var grid = new SquareBuildGrid(new Vector3(-20000, 0, -20000), 2, 20, 20, new GridHeightField(20, 20, 2));
        var fences = new FenceLayout(grid);
        var hungry = Object.Instantiate(species);
        hungry.name = species.name;
        hungry.initialHunger = 100;
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { hungry, fish });
        try
        {
            var start = new Vector2Int(9, 10);
            Check(!world.TrySpawn(hungry, start), "Isonade cannot spawn on land");
            grid.Habitat.ConfigureNaturalWater(true, 4f);
            Check(world.TrySpawn(fish, new Vector2Int(12, 10)), "School spawns in deep water");
            var school = world.Agents.Last();
            Check(world.TrySpawn(hungry, start), "Isonade spawns in deep water");
            var hunter = world.Agents.Last();
            foreach (var swimmer in new[] { school, hunter })
            {
                var skin = swimmer.GetComponentInChildren<SkinnedMeshRenderer>();
                world.Tick(.05f);
                var wave = new Vector2(skin.GetBlendShapeWeight(0), skin.GetBlendShapeWeight(1));
                world.Tick(.05f);
                var next = new Vector2(skin.GetBlendShapeWeight(0), skin.GetBlendShapeWeight(1));
                float rate = swimmer == hunter ? 4.5f : 10f;
                Check(Mathf.Abs(Vector2.Angle(wave, next) - rate * .05f * Mathf.Rad2Deg) < .1f,
                    swimmer.name + " swims at its own rate");
            }
            var tail = hunter.GetComponentInChildren<SkinnedMeshRenderer>();
            bool lashed = false;
            for (int i = 0; i < 2400 && hunter.Vitals.Hunger >= 90; i++)
            {
                var previous = new Vector2(tail.GetBlendShapeWeight(0), tail.GetBlendShapeWeight(1));
                world.Tick(.05f);
                if (hunter.Activity == CreatureActivity.Attacking)
                    lashed |= Vector2.Angle(previous, new Vector2(tail.GetBlendShapeWeight(0), tail.GetBlendShapeWeight(1))) > 30f;
            }
            Check(lashed, "The hooked tail accelerates during a strike");
            Check(hunter.Vitals.Hunger < 90 && (school == null || !school.Alive)
                && world.IsSwimming(hunter), "Isonade hunts and feeds on the school underwater");
        }
        finally
        {
            world.Dispose();
            Object.Destroy(hungry);
            Object.Destroy(material);
        }
    }

    static void CheckCreatureTraits(CreatureDefinition[] catalog)
    {
        var oni = catalog.Single(c => c.name == "Oni");
        var ogre = catalog.Single(c => c.name == "Ogre");
        var rakshasa = catalog.Single(c => c.name == "Rakshasa");
        var zimwi = catalog.Single(c => c.name == "Zimwi");
        var antjie = catalog.Single(c => c.name == "AntjieSomers");
        var gnome = catalog.Single(c => c.name == "Gnome");
        Check(oni.damage > ogre.damage && oni.canBreakFences && ogre.maximumHealth > oni.maximumHealth
            && ogre.energyDrainPerSecond < oni.energyDrainPerSecond, "Oni strength and Ogre endurance");
        Check(zimwi.mythology == CreatureMythology.EastAfrican && zimwi.damage == 0 && zimwi.feedsOnFear
            && zimwi.Shelter.mode == CreatureShelterMode.TreeShade && zimwi.canUseScarecrows, "Zimwi care settings");

        var grid = new SquareBuildGrid(new Vector3(1100, 0, -1600), 2f, 18, 16);
        var fences = new FenceLayout(grid);
        var environment = new EnvironmentGrid(grid);
        var simulation = ScriptableObject.CreateInstance<CreatureSimulationDefinition>();
        simulation.placementSpacingTiles = 0;
        var guest = ScriptableObject.CreateInstance<CreatureDefinition>();
        guest.tags = CreatureTags.Visitor;
        guest.threat = 1;
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null,
            material, new[] { zimwi, rakshasa, antjie, gnome }, environment, simulation, new OpenField());
        try
        {
            Check(world.TrySpawn(zimwi, new Vector2Int(4, 4), visualVariant: 1), "Spawn Drummer");
            var drummer = world.Agents.Last();
            Check(environment.AddScarecrow(drummer.Cell), "Add practice target");
            drummer.Vitals.Restore(90, 0);
            var observer = world.SpawnExternal(guest, new Vector2Int(12, 4));
            Check(observer != null && world.FindThreat(observer, 20) == null, "Distant visitor overlooks Zimwi");
            for (int i = 0; i < 10 && drummer.Activity != CreatureActivity.Scaring; i++) world.Tick(.1f);
            Check(drummer.Activity == CreatureActivity.Scaring, "Drummer practises on a reachable scarecrow");
            Check(world.FindThreat(observer, 20) == drummer, "A scare exposes Zimwi at a distance");
            for (int i = 0; i < 23; i++) world.Tick(.1f);
            Check(world.FindThreat(observer, 20) == drummer && drummer.Vitals.Hunger < 40, "Scare grants food and reveals Zimwi during cooldown");

            Check(world.TrySpawn(rakshasa, new Vector2Int(13, 10)), "Spawn Rakshasa");
            var hunter = world.Agents.Last();
            var phase = typeof(CreatureWorld).GetMethod("CanPhase", BindingFlags.Instance | BindingFlags.NonPublic);
            hunter.Vitals.Restore(64, 0);
            Check(!(bool)phase.Invoke(world, new object[] { hunter }), "Fed Rakshasa stays grounded");
            hunter.Vitals.Restore(65, 0);
            Check((bool)phase.Invoke(world, new object[] { hunter }), "Hungry Rakshasa can phase");

            Check(world.TrySpawn(antjie, new Vector2Int(2, 12)), "Spawn hungry Antjie Somers");
            var fright = world.Agents.Last();
            fright.Vitals.Restore(90, 0);
            var visitor = world.SpawnExternal(guest, new Vector2Int(3, 12));
            visitor.transform.position = fright.transform.position + Vector3.right * 1.35f;
            float health = visitor.Health.Current;
            for (int i = 0; i < 10 && fright.Activity != CreatureActivity.Scaring; i++) world.Tick(.1f);
            Check(fright.Activity == CreatureActivity.Scaring && visitor.Vitals.Fear > 0, "Antjie Somers scares a nearby visitor");
            for (int i = 0; i < 20; i++) world.Tick(.1f);
            Check(fright.Vitals.Hunger < 40 && visitor.Health.Current == health, "A completed scare feeds Antjie Somers without injury");
            world.RemoveExternal(visitor);
            world.RemoveExternal(observer);
            Check(world.TrySpawn(antjie, new Vector2Int(16, 14)), "Spawn isolated Antjie Somers");
            var solitary = world.Agents.Last();
            Check(environment.AddScarecrow(solitary.Cell), "Give Antjie Somers a scarecrow");
            solitary.Vitals.Restore(90, 0);
            for (int i = 0; i < 30 && solitary.Vitals.Hunger > 40; i++) world.Tick(.1f);
            Check(solitary.Vitals.Hunger < 40, "Antjie Somers can feed on a scarecrow without people");

            Check(world.TrySpawn(gnome, new Vector2Int(16, 2), visualVariant: 2), "Spawn Gnome Miner");
            var miner = world.Agents.Last();
            miner.Energy.Spend(100);
            for (int i = 0; i < 100 && !world.IsHiddenInShelter(miner); i++) world.Tick(.1f);
            Check(miner.Activity == CreatureActivity.Sleeping && world.IsHiddenInShelter(miner),
                "A tired Gnome digs a burrow on clear ground and sleeps inside");
        }
        finally
        {
            world.Dispose();
            Object.Destroy(guest);
            Object.Destroy(simulation);
            Object.Destroy(material);
        }
    }

    static void CheckHumanoid(CreatureAgent actor, string expectedMesh)
    {
        var rig = actor.GetComponentInChildren<Animator>(true);
        Check(rig != null && rig.avatar != null && rig.avatar.isValid && rig.avatar.isHuman && !rig.applyRootMotion,
            actor.Definition.name + " uses a humanoid rig driven by park movement");
        var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Check(skin != null && skin.sharedMesh != null && skin.sharedMesh.name == expectedMesh && skin.sharedMaterial != null,
            actor.Definition.name + " uses " + expectedMesh);
        var clips = rig.runtimeAnimatorController.animationClips;
        Check(clips.Length >= 3 && clips.All(c => c != null && c.isHumanMotion), actor.Definition.name + " has retargetable humanoid clips");
        foreach (var state in new[] { "idle", "walk_forward", "run_forward" })
            Check(rig.HasState(0, Animator.StringToHash("Base Layer." + state)), actor.Definition.name + " animation " + state);
    }

    static void CheckPegasus(CreatureAgent actor)
    {
        var id = actor.Definition.name;
        var rig = actor.GetComponentInChildren<Animator>(true);
        Check(rig != null && !rig.applyRootMotion, id + " uses simulation movement");
        foreach (var state in new[] { "idle", "walk_forward", "run_forward", "takeoff", "fly", "land",
            "eating", "stand_to_sit", "attack", "hit", "death" })
            Check(rig.HasState(0, Animator.StringToHash("Base Layer." + state)), id + " animation " + state);
        var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var horns = skin.bones.Single(b => b.name == "def_head").Find("Swept horns");
        Check(id == "EthiopianPegasus" ? horns != null && horns.GetComponent<MeshFilter>().sharedMesh != null
            && skin.sharedMaterial.name == id : horns == null, id + " has the correct head and coat");
    }

    static void CheckFuzhuBlossoms(CreatureAgent actor)
    {
        var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();
        var blossoms=skin.bones.Single(bone=>bone.name=="DEF_head").Find("Plum Blossoms");
        Check(blossoms!=null && blossoms.GetComponent<MeshFilter>().sharedMesh!=null
            && blossoms.GetComponent<MeshRenderer>().sharedMaterial!=null, "Fuzhu blossoms follow the animated head");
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
        var isonade = catalog.Single(c => c.name == "Isonade");
        Check(isonade.active && isonade.territoryRegion == "east-asia"
            && park.Progression.Eligible("east-asia", "dangerous").Contains(isonade.name)
            && book.OpenSpecies(isonade), "Isonade article and East Asia expedition");
        book.Close();
        CheckIsonade(isonade, catalog.Single(c => c.name == "FishSchool"));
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
        var construction=Field<BuildingConstruction>(park,"buildingConstruction");
        var labType=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(b=>b.kind==BuildingKind.ResearchCentre);
        Check(construction.TryPlace(new BuildingFootprint(labType,new Vector2Int(6,7),0)), "Research centre");
        int labIndex=construction.Network.Records.Count-1;
        var lab=construction.Network.Records[labIndex];
        var goat=catalog.Single(c=>c.name=="Goat");
        var hidden=catalog.Where(c=>!c.active && c.manuallyPlaceable && !c.Aquatic.waterOnly)
            .OrderByDescending(c=>c.name=="Chupacabra").First();
        var inspection=Field<BuildingInspection>(park,"buildingInspection");
        inspection.Select(lab);
        inspection.ChooseStudyButton.onClick.Invoke();
        Check(inspection.StudyPickerRoot.activeInHierarchy &&
            inspection.StudyPickerButtons.Count(b=>b.gameObject.activeSelf)==Math.Min(inspection.StudyPickerButtons.Count,active.Count) &&
            inspection.NextStudyPage.interactable==(active.Count>inspection.StudyPickerButtons.Count), "Research roster and pages");
        inspection.StudySearch.text=hidden.DisplayName;
        Check(!inspection.StudyPickerButtons.Any(b=>b.gameObject.activeSelf), "Disabled species search");
        inspection.StudySearch.text=goat.DisplayName;
        inspection.StudyPickerButtons.Single(b=>b.gameObject.activeSelf).onClick.Invoke();
        Check(park.Personnel.ResearchTarget(lab)==goat && !park.Personnel.SetResearchTarget(lab,hidden), "Active study only");
        inspection.Select(null);
        DeveloperMode.SetEnabled(true);
        var palette=Field<ConstructionPalette>(park,"palette");
        var buildings=Field<List<KeyValuePair<BuildingDefinition,Button>>>(palette,"buildingButtons");
        Check(buildings.Any(b=>b.Key.kind==BuildingKind.GoatDispenser), "Active feeder available");
        if(!active.Contains("FishSchool"))
        {
            Check(!buildings.Any(b=>b.Key.kind==BuildingKind.FishDispenser || b.Key.kind==BuildingKind.AquaticFeedingPlatform)
                && park.Progression.Technology("aquatic-feeding").legacyOnly, "Disabled feeders and unlocks");
        }
        palette.Toggle(ConstructionCategory.Creatures);
        var buttons=Field<List<KeyValuePair<CreatureDefinition,Button>>>(palette,"creatureButtons");
        Check(buttons.Count==catalog.Length && buttons.All(b=>b.Value.interactable), "All species available to developers");
        foreach (var pair in buttons)
        {
            var symbol = pair.Value.transform.Find("Construction symbol").GetComponent<Image>();
            if (CreaturePreviewCache.TryGet(pair.Key, out var preview) && preview.Portrait != null)
                Check(symbol.sprite != null && symbol.sprite.texture == preview.Portrait && symbol.preserveAspect
                    && !symbol.raycastTarget && symbol.color == Color.white && symbol.canvasRenderer.GetColor() == Color.white,
                    pair.Key.name + " developer tile uses the full-colour profile portrait");
            else
                Check(symbol.sprite != null, pair.Key.name + " developer tile has a fallback icon");
        }
        var test=buttons.Single(b=>b.Key==hidden);
        test.Value.onClick.Invoke();
        var world=Field<CreatureWorld>(park,"creatureWorld");
        Check(Field<CreatureDefinition>(park,"selectedCreature")==test.Key &&
            world.TrySpawnForTesting(test.Key,new Vector2Int(16,16)), "Developer placement");
        var draugr=catalog.Single(c=>c.name=="Draugr");
        Check(draugr.active && draugr.VisualVariantCount==3 && draugr.mythology==CreatureMythology.Nordic
            && !draugr.needsFood && !draugr.Thirst.needsWater && draugr.Shelter.mode==CreatureShelterMode.Gravestone
            && draugr.canPhaseFences && draugr.requiredGravestones==2, "Draugr imports its undead profile");
        var draugrEquipment = new[] { new[] { "Sword", "Shield" }, new[] { "Crossbow" }, new[] { "Poleaxe" } };
        for(int variant=0;variant<draugrEquipment.Length;variant++)
        {
            Check(world.TrySpawnForTesting(draugr,new Vector2Int(22,12+variant*6),variant), "Spawn Draugr variant");
            CheckSkeletonVariant(world.Agents.Last(),variant,draugrEquipment[variant],true);
        }
        var vetala=catalog.Single(c=>c.name=="Vetala");
        Check(vetala.active && vetala.VisualVariantCount==2 && vetala.VisualFor(0)!=vetala.VisualFor(1)
            && vetala.mythology==CreatureMythology.Indian && vetala.territoryRegion=="south-asia"
            && !vetala.needsFood && !vetala.Thirst.needsWater && vetala.canPhaseFences && vetala.requiredGravestones==2
            && vetala.Shelter.mode==CreatureShelterMode.Gravestone && vetala.Shelter.requiredForSleep
            && vetala.Shelter.retreatWhenAfraid, "Vetala imports both forms and requires graveyard shelter");
        var vetalaEquipment = new[] { Array.Empty<string>(), new[] { "Club" } };
        for(int variant=0;variant<vetalaEquipment.Length;variant++)
        {
            Check(world.TrySpawnForTesting(vetala,new Vector2Int(26,14+variant*5),variant), "Spawn Vetala variant");
            CheckSkeletonVariant(world.Agents.Last(),variant,vetalaEquipment[variant],true);
        }
        var hind=catalog.Single(c=>c.name=="CeryneianHind");
        Check(hind.active && !hind.IsDomestic && hind.mythology==CreatureMythology.Greek
            && hind.territoryRegion=="southern-europe" && hind.territory=="creature.territory.greece"
            && hind.DietCategory==CreatureDiet.Herbivore && hind.Thirst.needsWater
            && hind.Shelter.mode==CreatureShelterMode.TreeShade && hind.Shelter.requiredForSleep,
            "Ceryneian Hind imports its Greek meadow profile");
        Check(world.TrySpawnForTesting(hind,new Vector2Int(7,15)), "Spawn Ceryneian Hind");
        var deer=world.Agents.Last();
        var hindAnimator=deer.GetComponentInChildren<Animator>();
        var hindSkin=deer.GetComponentInChildren<SkinnedMeshRenderer>();
        Check(hindAnimator!=null && !hindAnimator.applyRootMotion && hindSkin!=null,
            "Ceryneian Hind uses a skinned model with simulation movement");
        Check(hindSkin.sharedMesh.subMeshCount==3 && hindSkin.sharedMaterials.Length==3
            && hindSkin.sharedMaterials.All(material=>material!=null), "Hind has coat, antler and hoof materials");
        foreach(var state in new[] { "idle", "walk_forward", "run_forward", "eating", "stand_to_sit", "attack", "hit", "death" })
            Check(hindAnimator.HasState(0, Animator.StringToHash("Base Layer." + state)), "Ceryneian Hind animation " + state);
        var fuzhu=catalog.Single(c=>c.name=="Fuzhu");
        Check(fuzhu.active && !fuzhu.IsDomestic && fuzhu.mythology==CreatureMythology.Chinese
            && fuzhu.territoryRegion=="east-asia" && fuzhu.territory=="creature.territory.china"
            && fuzhu.DietCategory==CreatureDiet.Herbivore && fuzhu.Thirst.needsWater
            && fuzhu.Shelter.mode==CreatureShelterMode.TreeShade
            && fuzhu.Habitat.preferences.Any(p=>p.biome==HabitatBiome.Swamp && p.minimumFraction>0),
            "Fuzhu imports its Chinese wetland profile");
        Check(world.TrySpawnForTesting(fuzhu,new Vector2Int(16,25)), "Spawn Fuzhu");
        CheckFuzhuBlossoms(world.Agents.Last());
        var bakotsu=catalog.Single(c=>c.name=="Bakotsu");
        Check(bakotsu.active && bakotsu.mythology==CreatureMythology.Yokai && bakotsu.territoryRegion=="east-asia"
            && bakotsu.territory=="creature.territory.japan" && bakotsu.Shelter.mode==CreatureShelterMode.Gravestone
            && bakotsu.requiredGravestones==2 && bakotsu.canPhaseFences && !bakotsu.needsFood && !bakotsu.Thirst.needsWater,
            "Bakotsu imports its Japanese graveyard profile");
        var graves=Field<GravestoneConstruction>(park,"graves");
        var home=new Vector2Int(9,23);
        var ghostHome=new Vector2Int(12,23);
        Check(graves.TryPlace(home) && graves.TryPlace(ghostHome), "Place Bakotsu and Yurei gravestones");
        Check(world.TrySpawnForTesting(bakotsu,home), "Spawn Bakotsu");
        var horse=world.Agents.Last();
        CheckSkeletonVariant(horse,0,Array.Empty<string>(),true);
        var yurei = catalog.Single(c => c.name == "Yurei");
        Check(yurei.active && yurei.territoryRegion == "east-asia" && park.Progression.Eligible("east-asia", "dangerous").Contains(yurei.name)
            && yurei.canPhaseFences && yurei.requiredGravestones == 2 && !yurei.needsFood && !yurei.Thirst.needsWater
            && book.OpenSpecies(yurei), "Yurei is available in East Asia with its original care requirements");
        book.Close();
        Check(world.TrySpawnForTesting(yurei, ghostHome), "Spawn Yurei");
        var ghost = world.Agents.Last();
        CheckHumanoid(ghost, "YureiGhost");
        horse.Energy.Spend(100);
        ghost.Energy.Spend(100);
        for(int i=0;i<200 && (!world.IsHiddenInShelter(horse) || !world.IsHiddenInShelter(ghost));i++) world.Tick(.05f);
        Check(ghost.Activity == CreatureActivity.Sleeping && world.IsHiddenInShelter(ghost), "Yurei rests inside its gravestone");
        Check(horse.Activity==CreatureActivity.Sleeping && world.IsHiddenInShelter(horse), "Bakotsu rests inside its gravestone");
        CheckCreatureTraits(catalog);
        var pairs = new[] {
            ("Oni", "east-asia", new[] { "OniRed", "OniBlue" }, new[] { Array.Empty<string>(), Array.Empty<string>() }),
            ("Ogre", "western-europe", new[] { "OgreSpearman", "OgreAxeman" }, new[] { new[] { "Catcher" }, new[] { "Bardiche" } }),
            ("Rakshasa", "south-asia", new[] { "RakshasaArcher", "RakshasaSorcerer" }, new[] { new[] { "Bow", "Arrow" }, new[] { "Staff" } }),
            ("Zimwi", "east-africa", new[] { "ZimwiCleaver", "ZimwiDrummer" }, new[] { new[] { "Cleaver", "Shield" }, new[] { "Drum", "Drum_Stick", "Banner" } })
        };
        for (int i = 0; i < pairs.Length; i++)
        {
            var (id, regionId, models, gear) = pairs[i];
            var species = catalog.Single(c => c.name == id);
            Check(species.active && species.VisualVariantCount == 2 && species.territoryRegion == regionId
                && park.Progression.Eligible(regionId, "dangerous").Contains(id) && book.OpenSpecies(species), id + " availability");
            book.Close();
            for (int v = 0; v < 2; v++)
            {
                Check(world.TrySpawnForTesting(species, new Vector2Int(4 + i * 8, 4 + v * 24), v), "Spawn " + models[v]);
                var actor = world.Agents.Last();
                Check(actor.VisualVariant == v, models[v] + " selection");
                CheckFantasyModel(actor, models[v], gear[v]);
            }
        }
        var wingedHorses = new[] { ("Pegasus", "southern-europe", HabitatBiome.Grass, 10),
            ("EthiopianPegasus", "east-africa", HabitatBiome.Sand, 21) };
        foreach (var (id, regionId, ground, z) in wingedHorses)
        {
            var species = catalog.Single(c => c.name == id);
            Check(species.active && species.VisualVariantCount == 1 && species.territoryRegion == regionId
                && park.Progression.Eligible(regionId, "dangerous").Contains(id) && book.OpenSpecies(species), id + " availability");
            book.Close();
            Check(species.Flight.canFly && !species.Flight.buildsNest && !species.Flight.swoopHunting
                && species.Shelter.mode == CreatureShelterMode.TreeShade && species.DietCategory == CreatureDiet.Herbivore
                && species.Habitat.preferences.Any(p => p.biome == ground && p.minimumFraction > 0), id + " care");
            Check(world.TrySpawnForTesting(species, new Vector2Int(14, z)), "Spawn " + id);
            CheckPegasus(world.Agents.Last());
        }
        var antjie = catalog.Single(c => c.name == "AntjieSomers");
        Check(antjie.active && antjie.territoryRegion == "south-africa" && antjie.rating == 2
            && park.Progression.Eligible("south-africa", "survey").Contains(antjie.name)
            && book.OpenSpecies(antjie), "Antjie Somers is available in Southern Africa");
        book.Close();
        Check(antjie.feedsOnFear && antjie.DietCategory == CreatureDiet.Fear && antjie.canUseScarecrows
            && antjie.damage == 0 && antjie.canClimbWoodenFences && antjie.Thirst.needsWater
            && antjie.mythology == CreatureMythology.SouthernAfrican && antjie.Shelter.mode == CreatureShelterMode.TreeShade,
            "Antjie Somers care and containment");
        Check(world.TrySpawnForTesting(antjie, new Vector2Int(4, 20)), "Spawn Antjie Somers");
        var fright = world.Agents.Last();
        CheckHumanoid(fright, "man-killer-halloween");
        var gnome = catalog.Single(c => c.name == "Gnome");
        var gnomes = new[] {
            ("GnomeGardener", new[] { "PointedCap" }),
            ("GnomeHerbalist", new[] { "PointedCap" }),
            ("GnomeMiner", new[] { "SM_Pickaxe_Dwarf", "SM_Chest_Dwarf" }),
            ("GnomeRanger", new[] { "Crossbow_Dwarf_Base", "Crossbow_Dwarf_Armrest", "Crossbow_Dwarf_Arms",
                "Crossbow_Dwarf_Bolt", "Crossbow_Dwarf_Trigger" }),
            ("GnomeSmith", new[] { "SM_Hammer_Dwarf", "SM_Axe_Dwarf" }),
            ("GnomeHammer", new[] { "SM_Hammer_War_Dwarf" }),
            ("GnomeGuard", new[] { "SM_Shield_Dwarf", "SM_Axe_War_Dwarf" }) };
        Check(gnome.active && gnome.VisualVariantCount == gnomes.Length && gnome.territoryRegion == "western-europe"
            && park.Progression.Eligible("western-europe", "survey").Contains(gnome.name)
            && book.OpenSpecies(gnome), "One Gnome article and Western Europe survey entry");
        book.Close();
        Check(gnome.DietCategory == CreatureDiet.Herbivore && gnome.Thirst.needsWater && gnome.requiresBurrowForSleep
            && gnome.Shelter.mode == CreatureShelterMode.Burrow && gnome.canBurrowFences
            && gnome.minimumCompanions == 1 && gnome.maximumCompanions == 7, "Gnome colony care");
        for (int v = 0; v < gnomes.Length; v++)
        {
            var (model, gear) = gnomes[v];
            Check(Enumerable.Range(1, grid.Depth - 2).Any(z =>
                world.TrySpawnForTesting(gnome, new Vector2Int(2 + v * 4, z), v)), "Spawn " + model);
            var actor = world.Agents.Last();
            var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Check(actor.VisualVariant == v && skin.sharedMesh.name == model && skin.sharedMaterials.Length > 1
                && skin.sharedMaterials.All(m => m != null), model + " palette");
            CheckFantasyModel(actor, model, gear);
            Check(CreaturePreviewCache.TryGet(gnome, out var portrait, v) && portrait.Portrait != null
                && portrait.Silhouette != null && portrait.Size.y > .5f && portrait.Size.y < .85f, model + " preview and height");
        }
        var inbox=park.Progression.Inbox;
        foreach (var species in new[]{hidden,goat})
            inbox.PostLocalized("creature-study:"+species.name,ParkNoticeKind.ResearchFinished,
                "park.notification.creature_study_finished","park.notification.creature_study_finished_body",
                titleArguments:new[]{species.displayName});
        Check(!park.Personnel.Research.Study(hidden,20), "Cannot research inactive test subjects");
        var save=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));
        DeveloperMode.SetEnabled(false);
        Check(!world.TrySpawnForTesting(test.Key,new Vector2Int(12,12)), "Normal mode blocks developer placement");
        Check(!world.Agents.Any(a=>a.Definition==hidden), "Hide test animals on developer exit");
        save.buildings[labIndex].research=hidden.name;
        save.research.Single(r=>r.species==hidden.name).progress=42;
        save.progression.inventory.Add(new CreatureStock{species=test.Key.name,count=2});
        park.ValidateSave(save);
        ParkSaveStore.Pending=save;
        SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()==park ||
              Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true) yield return null;
        var loaded=Object.FindFirstObjectByType<BuildModeController>();
        var loadedWorld=Field<CreatureWorld>(loaded,"creatureWorld");
        for(int variant=0;variant<draugrEquipment.Length;variant++)
            CheckSkeletonVariant(loadedWorld.Agents.Single(actor=>actor.Definition.name=="Draugr" && actor.VisualVariant==variant),variant,draugrEquipment[variant]);
        for(int variant=0;variant<vetalaEquipment.Length;variant++)
            CheckSkeletonVariant(loadedWorld.Agents.Single(actor=>actor.Definition.name=="Vetala" && actor.VisualVariant==variant),variant,vetalaEquipment[variant]);
        Check(loadedWorld.Agents.Single(actor=>actor.Definition.name=="CeryneianHind").GetComponentInChildren<Animator>()!=null,
            "Restore Ceryneian Hind");
        CheckFuzhuBlossoms(loadedWorld.Agents.Single(actor=>actor.Definition.name=="Fuzhu"));
        var restoredHorse=loadedWorld.Agents.Single(actor=>actor.Definition.name=="Bakotsu");
        CheckSkeletonVariant(restoredHorse,0,Array.Empty<string>());
        Check(loadedWorld.IsHiddenInShelter(restoredHorse), "Bakotsu keeps its gravestone on reload");
        var restoredGhost = loadedWorld.Agents.Single(a => a.Definition.name == "Yurei");
        Check(loadedWorld.IsHiddenInShelter(restoredGhost), "Yurei keeps its gravestone on reload");
        // The sleeping model is inactive. Exercise the animator after the ghost emerges.
        restoredGhost.Energy.Tick(1f, 0f, 1f, true, 100f);
        for (int i = 0; i < 80 && restoredGhost.GetComponentInChildren<Animator>() == null; i++)
            loadedWorld.Tick(.05f);
        Check(!loadedWorld.IsHiddenInShelter(restoredGhost) && restoredGhost.GetComponentInChildren<Animator>() != null,
            "Yurei emerges from the gravestone after reloading");
        CheckHumanoid(restoredGhost, "YureiGhost");
        CheckHumanoid(loadedWorld.Agents.Single(a => a.Definition.name == "AntjieSomers"), "man-killer-halloween");
        foreach (var (id, _, models, gear) in pairs)
            for (int v = 0; v < 2; v++)
                CheckFantasyModel(loadedWorld.Agents.Single(a => a.Definition.name == id && a.VisualVariant == v), models[v], gear[v]);
        for (int v = 0; v < gnomes.Length; v++)
            CheckFantasyModel(loadedWorld.Agents.Single(a => a.Definition.name == "Gnome" && a.VisualVariant == v),
                gnomes[v].Item1, gnomes[v].Item2);
        foreach (var (id, _, _, _) in wingedHorses)
            CheckPegasus(loadedWorld.Agents.Single(a => a.Definition.name == id));
        var letters=loaded.Progression.Inbox.Entries;
        Check(letters.Any(n=>n.key=="creature-study:Goat") && !letters.Any(n=>n.key=="creature-study:"+hidden.name),
            "Only active species letters shown after load");
        loaded.Progression.Inbox.MarkAllRead();
        var loadedLab=Field<BuildingConstruction>(loaded,"buildingConstruction").Network.Records[labIndex];
        Check(loaded.Personnel.ResearchTarget(loadedLab)==null && loaded.Personnel.Research.Progress(hidden)==42,
            "Clear unavailable study but preserve knowledge");
        var captured=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(loaded.CapturePark()));
        loaded.ValidateSave(captured);
        Check(captured.progression.notices.Any(n=>n.key=="creature-study:"+hidden.name) &&
            loaded.Progression.Inbox.UnreadCount==0, "Hidden letters preserved outside unread count");
        Check(loaded.Progression.Stock(hidden.name)==2 && !loadedWorld.Agents.Any(a=>a.Definition==hidden) &&
            captured.inactiveCreatures.Single().species==hidden.name, "Preserve inactive animals off map");
        DeveloperMode.SetEnabled(true);
        Check(loadedWorld.Agents.Count(a=>a.Definition==hidden)==1, "Restore developer placement");
        DeveloperMode.SetEnabled(false);
        var tutorial=TutorialController.Attach(loaded,new TutorialSave{step="study"});
        Check(tutorial.Current?.id==(active.Contains("Chupacabra")?"study":"finances"), "Resume past unavailable lessons");
        Debug.Log($"AVAILABILITY PASS active={string.Join(",",active)} developer={buttons.Count} regions={pins.Count} research picker, save, tutorial and placement");
    }
}
