using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Copy into Assets/Editor in a disposable LocalCache project. Run with a graphics device
// and -batchmode -executeMethod PolyNatureValidation.Start without -quit.
[InitializeOnLoad]
public static class PolyNatureValidation
{
    const string Key = "PolyNatureValidation";
    static IEnumerator run;
    static double began;
    static T Field<T>(object instance, string name) =>
        (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance);
    static void Check(bool valid, string message)
    {
        if (!valid) throw new Exception(message);
    }

    static PolyNatureValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            began = EditorApplication.timeSinceStartup;
            run = Validate();
        };
        EditorApplication.update += () =>
        {
            if (run == null || !Application.isPlaying) return;
            try
            {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 400)
                    throw new Exception("Nature validation timed out or loading failed");
                if (run.MoveNext()) return;
                run = null;
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                run = null;
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        };
    }

    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))
            throw new Exception("Use a disposable project");
        foreach (var file in new[] {"Terrain/TerrainArt", "Decorations/DefaultDecorations", "Environment/Vegetation", "Environment/ParkScenery"})
        {
            var paths = AssetDatabase.GetDependencies("Assets/Mythologicum/Resources/" + file + ".asset", true);
            foreach (var path in paths)
                Check(!path.StartsWith("Assets/") || path.StartsWith("Assets/Mythologicum/"), path);
        }
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = Key;
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    static IEnumerator Validate()
    {
        var veg = Resources.Load<VegetationDefinition>("Environment/Vegetation");
        var art = Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt");
        Check(veg.species.Length == 15 && veg.species.All(s => s.icon && Loc.Has(s.title)), "Species artwork or names");
        Check(veg.rocks.Length == 13 && veg.cover.Length == 8, "Missing rocks or cover");
        var decorations = DecorationDefinition.Current.CreateRuntimeCatalog();
        Check(decorations.Count(d => d.id.StartsWith("nature-")) >= 25, "New decorations");
        Check(decorations.Where(d => d.id.StartsWith("nature-")).All(d => d.visualPrefab && d.icon && Loc.Has(d.displayName)), "Decoration references");
        foreach (var mat in new[]{art.grass, art.thicket, art.soil, art.sand, art.stone, art.swamp, art.aquariumFloor})
            Check(mat && mat.GetTexture("_BaseMap"), "Ground texture missing");
        var models = veg.species.SelectMany(s => s.variants).Concat(veg.cover.SelectMany(p => p.plants))
            .Concat(veg.rocks).Concat(veg.flowers).Concat(veg.grasses).Concat(veg.herbs)
            .Concat(decorations.Where(d => d.visualPrefab).Select(d => d.visualPrefab)).Distinct().ToArray();
        foreach (var model in models)
        {
            Check(model && !model.name.Contains("Snow") && !model.name.Contains("Winter"), "Invalid model");
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            var materials = model.GetComponent<MeshRenderer>().sharedMaterials;
            Check(mesh && mesh.vertexCount > 0 && materials.Length == mesh.subMeshCount
                && materials.All(m => m && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader)
                && m.GetTexture(m.HasProperty("_Base_Color") ? "_Base_Color" : "_BaseMap")), model.name);
        }
        while (!Object.FindFirstObjectByType<MainMenuPresentation>()) yield return null;
        var navigation = Object.FindFirstObjectByType<SceneNavigation>();
        var setup = NewGameSetup.Open(SceneTransition.GameplayCanvas, navigation.StartConfiguredGame);
        setup.FlushPreview();
        var options = setup.CurrentOptions;
        var previewField = setup.PreviewField;
        Check(options.cityPark && previewField.HasCliffs, "Default park terrain preview");
        Check(!setup.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("Natural pond")), "No pond controls");
        File.WriteAllBytes("Nature-Preview.png", ((Texture2D)setup.PreviewImage.texture).EncodeToPNG());
        var forest = options.Clone();
        forest.seed ^= art.forest.seed;
        var preview = UrbanLandscapeGeneration.Nature(forest, previewField);
        forest.forestDensity = 0;
        Check(UrbanLandscapeGeneration.Nature(forest, previewField).Trees.Count == 0, "Zero forest density");
        setup.CreateButton.onClick.Invoke();
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>();
        Check(park.Terrain.Capture().heights.SequenceEqual(previewField.Capture().heights), "Preview elevations match created park");
        park.enabled = false;
        Time.timeScale = 0;
        park.GetComponent<IsometricCameraController>().enabled = false;
        var camera = Camera.main;
        var generated = Field<TreeConstruction>(park, "trees").CaptureVisuals();
        Check(generated.Count > 10 && generated.Select(t => t.prefab).Distinct().Count() > 3, "Forest diversity");
        var families = generated.Select(t => t.prefab.Split('_')[1]).ToHashSet();
        Check(families.SetEquals(new[]{"Birch","Oak","Spruce"}) && generated.All(t=>t.prefab.Contains("_Mature_")), "City starter trees");
        var palette = Field<ConstructionPalette>(park, "palette");
        var buttons = Field<Dictionary<Button, VegetationDefinition.TreeSpecies>>(palette, "speciesButtons");
        Check(buttons.Count == veg.species.Length && buttons.Keys.All(b => !b.interactable), "Tree tool gating");
        palette.Refresh(true);
        palette.Toggle(ConstructionCategory.Enclosures);
        var rockButton = Field<Button>(palette, "rockChoice");
        Check(veg.rockIcon && rockButton.GetComponentsInChildren<Image>(true).Any(im=>im.sprite == veg.rockIcon), "Rock menu artwork");
        var scenery = ParkSceneryDefinition.Load();
        Check(scenery && scenery.gravestones.Length==7 && scenery.scarecrows.Length==2, "Halloween pack variants");
        Check(scenery.gravestoneIcon && Field<Button>(palette,"gravestoneChoice").GetComponentsInChildren<Image>(true)
            .Any(im=>im.sprite==scenery.gravestoneIcon), "Gravestone thumbnail");
        Check(scenery.scarecrowIcon && Field<Button>(palette,"scarecrowChoice").GetComponentsInChildren<Image>(true)
            .Any(im=>im.sprite==scenery.scarecrowIcon), "Scarecrow thumbnail");
        Check(buttons.All(p => p.Key.interactable && p.Key.GetComponentsInChildren<Image>(true)
            .Any(image => image.sprite == p.Value.icon)), "Tree menu icons");
        palette.Close();
        palette.Refresh(false);
        var grid = Field<SquareBuildGrid>(park, "grid");
        var planted = generated.Select(t => t.cell).ToHashSet();
        Check(planted.SetEquals(preview.Trees), "Preview and planted trees agree");
        Check(planted.All(c => !grid.Habitat.IsWater(c) && !grid.OnMapEdge(c)), "No planting in water or on the fence line");
        var groveSpecies = generated.ToDictionary(t => t.cell, t => t.prefab.Split('_')[1]);
        int neighbours = 0;
        foreach (var tree in groveSpecies)
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
            if ((x != 0 || z != 0) && groveSpecies.TryGetValue(tree.Key + new Vector2Int(x,z), out var adjacent))
            {
                Check(tree.Value == adjacent, "Mixed species inside grove");
                neighbours++;
            }
        Check(neighbours > planted.Count, "Trees grow in groups");
        var entrance = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(d => d.kind == BuildingKind.ParkEntrance);
        var construction = Field<BuildingConstruction>(park, "buildingConstruction");
        foreach (var edge in new[] { new Vector2Int(25,0), new Vector2Int(25,49), new Vector2Int(0,25), new Vector2Int(49,25) })
        {
            var gate = grid.SnapEntrance(entrance, grid.CellCenter(edge));
            Check(construction.CanPlace(gate) && !gate.Cells().Any(planted.Contains) && !planted.Contains(gate.AccessCell),
                "Entrance and access path blocked at " + edge);
        }
        var rock = Field<RockConstruction>(park, "rocks");
        Check(rock.Capture().Count > 0, "Generated rocks");
        var center = grid.CellCenter(new Vector2Int(25,25));
        camera.transform.position = center + new Vector3(25,56,-48);
        camera.transform.LookAt(center);
        yield return null;
        while (ShaderUtil.anythingCompiling) yield return null;
        camera.Render();
        yield return null;
        Shot(camera, "Nature-Park", center + new Vector3(25,87,-57), center);
        Shot(camera, "Nature-Overview", center + new Vector3(0,104,-4), center);
        var pond = grid.CellCenter(grid.Habitat.WaterCells.OrderByDescending(c => grid.Habitat.WaterDepth(c)).First());
        Shot(camera, "Nature-Pond", pond + new Vector3(7,14,-20), pond);
        var rockCell = rock.Capture().OrderByDescending(r => generated.Min(t => (t.cell-r).sqrMagnitude)).First();
        var rockPosition = grid.CellCenter(rockCell);
        Shot(camera, "Nature-Rock", rockPosition + new Vector3(-3,5,4), rockPosition);
        var urban = Field<UrbanParkSurroundings>(park,"urbanSurroundings");
        var perimeter = urban.Root.transform.Find("Decorative cast-iron park boundary");
        var filter = perimeter.GetComponent<MeshFilter>();
        var closed = filter.sharedMesh;
        Check(closed.vertexCount>0 && !perimeter.GetComponent<Collider>() &&
            perimeter.GetComponent<MeshRenderer>().sharedMaterial==scenery.fencePanel.GetComponent<MeshRenderer>().sharedMaterial, "Perimeter artwork");
        Check(construction.TryPlace(grid.SnapEntrance(entrance, grid.CellCenter(new Vector2Int(25,0)))), "Place test gate");
        urban.Refresh();
        Check(filter.sharedMesh != closed && filter.sharedMesh.vertexCount < closed.vertexCount, "Entrance opens perimeter");
        var corner = grid.CellCenter(new Vector2Int(0,0));
        Shot(camera,"Halloween-Fence",corner+new Vector3(6,4,7),corner+Vector3.up);
        var gateCenter = grid.CellCenter(new Vector2Int(25,0));
        Shot(camera,"Halloween-Gate",gateCenter+new Vector3(-3,12,-14),gateCenter+Vector3.up);
        palette.Refresh(true);
        rockButton.onClick.Invoke();
        Check(Field<object>(park, "tool").ToString()=="Rock", "Rocks button selects tool");
        CheckSceneryTools(park, rock, veg);
        var tool = typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic);
        typeof(BuildModeController).GetMethod("SelectTool",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(park,new[]{Enum.Parse(tool,"None")});
        yield return null;
        var display = grid.CellCenter(new Vector2Int(2,24));
        Shot(camera,"Halloween-Scenery",display+new Vector3(-2,6,9),display+Vector3.up*.7f);
        var sandbox = new SquareBuildGrid(new Vector3(500,3,500), 2, 20, 20);
        var env = new EnvironmentGrid(sandbox);
        var ground = new GroundVegetation(sandbox, env, veg);
        var roots = Field<GameObject>(ground, "root");
        var cell = new Vector2Int(1,1);
        var patch = roots.transform.Find("Ground cover [1, 1]");
        var original = patch.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
        foreach (var biome in new[] { HabitatBiome.Dirt, HabitatBiome.Thicket, HabitatBiome.Stone,
            HabitatBiome.Sand, HabitatBiome.Swamp, HabitatBiome.Grass })
        {
            Check(sandbox.Habitat.PaintBiome(new Vector2(1.5f,1.5f), .8f, biome, null, out _), "Paint " + biome);
            ground.Refresh();
            if (biome == HabitatBiome.Thicket)
                Check(veg.cover.Single(c => c.biome == biome).plants.Any(p => p.GetComponent<MeshFilter>().sharedMesh ==
                    patch.GetChild(0).GetComponent<MeshFilter>().sharedMesh), "Thicket repaint");
        }
        Check(original == patch.GetChild(0).GetComponent<MeshFilter>().sharedMesh, "Deterministic repaint");
        var parent = new GameObject("Test placements");
        var trees = new TreeConstruction(sandbox, env, parent.transform, art.grass, veg);
        var deco = new DecorationConstruction(sandbox, parent.transform, art.grass);
        int placed = 0;
        foreach (var item in decorations.Where(d => d.id.StartsWith("nature-") && !d.aquariumOnly && !d.swampOnly))
        {
            Check(deco.TryPlace(item, new Vector2Int(placed % 10, 10 + placed / 10)), item.id);
            placed++;
        }
        var tanks = Enumerable.Range(0, 15).Select(x => new WaterSurfaceEdit(new Vector2Int(x, 15), true, 6)).ToArray();
        Check(sandbox.Habitat.TryApplyTankWaterSurfaces(tanks, out _, 3), "Tank setup");
        ground.Refresh();
        Check(tanks.Any(t => roots.transform.Find($"Ground cover [{t.Cell.x}, 15]").GetComponentInChildren<MeshRenderer>()),
            "Aquarium growth");
        int waterSlot = 0;
        foreach (var item in decorations.Where(d => d.aquariumOnly && d.visualPrefab != null))
            Check(deco.TryPlace(item, tanks[waterSlot++].Cell), "Cannot place " + item.id);
        int i = 0;
        foreach (var species in veg.species)
            for (int j = 0; j < species.variants.Length; j++, i++)
            {
                trees.SelectSpecies(species, j);
                Check(trees.TryPlace(new Vector2Int(i%20, i/20)), "Cannot plant " + species.title);
            }
        var appearances = trees.CaptureVisuals();
        Check(appearances.Select(t => t.prefab).Distinct().Count() == i, "Variant selection");
        ground.Refresh();
        Check(!patch.gameObject.activeSelf, "Trees clear ground cover");
        var saved = appearances.First(t => t.prefab.Contains("_Young_"));
        Check(trees.RestoreTree(new Vector2Int(19,19), saved) && trees.CaptureVisuals().Any(t =>
            t.cell == new Vector2Int(19,19) && t.prefab == saved.prefab && t.height == saved.height && t.yaw == saved.yaw), "Tree save round trip");
        saved.prefab = "Retired prototype";
        Check(trees.RestoreTree(new Vector2Int(18,19), saved) && trees.CaptureVisuals().Any(t =>
            t.cell == new Vector2Int(18,19) && t.prefab.StartsWith("Tree_") && t.height == saved.height && t.yaw == saved.yaw),
            "Legacy tree replacement");
        Debug.Log($"NATURE PASS {models.Length} models, {i} variants, {generated.Count} trees, {rock.Capture().Count} rocks, {decorations.Length} decorations");
        trees.Dispose();
        deco.Dispose();
        ground.Dispose();
        var snapshot = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));
        park.ValidateSave(snapshot);
        Check(snapshot.enrichmentVisuals.Count==9,"All nine enrichment choices saved");
        Check(park.UndoLastConstruction() && park.CapturePark().enrichmentVisuals.Count==8, "Undo removes selected scarecrow model");
        ParkSaveStore.Pending = snapshot;
        SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()==park ||
            Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true) yield return null;
        var loaded = Object.FindFirstObjectByType<BuildModeController>();
        var restoredVisuals = loaded.CapturePark().enrichmentVisuals;
        Check(snapshot.enrichmentVisuals.All(v=>restoredVisuals.Any(r=>r.cell==v.cell && r.prefab==v.prefab)), "Enrichment save round trip");
        Debug.Log("HALLOWEEN PASS perimeter, entrance, icons, variant keys, placement and scene reload");
    }

    static void CheckSceneryTools(BuildModeController park, RockConstruction rocks, VegetationDefinition veg)
    {
        var oldSettings = InputSystem.settings;
        var settings = Object.Instantiate(oldSettings);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var background = Application.runInBackground;
        Application.runInBackground = true;
        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        var update = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
            null, new[] { typeof(InputUpdateType) }, null);
        void Input(bool rotate, bool click)
        {
            InputSystem.QueueStateEvent(keyboard, rotate ? new KeyboardState(GameInput.GetKey(GameplayAction.RotateBuilding)) : new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = (ushort)(click ? 1 : 0), position = new Vector2(-500,-500) });
            update.Invoke(null, new object[] { InputUpdateType.Dynamic });
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
        }
        var late = typeof(BuildModeController).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        var apply = typeof(BuildModeController).GetMethod("ApplyRock", BindingFlags.Instance | BindingFlags.NonPublic);
        var site = new Vector2Int(25, 49);
        try
        {
            Input(false,false);
            apply.Invoke(park, new object[]{mouse,site});
            for(int n=1;n<=veg.rocks.Length+1;n++)
            {
                Input(true,false);
                Check(GameInput.Pressed(GameplayAction.RotateBuilding), "Rotate key did not reach gameplay input");
                late.Invoke(park,null);
                Check(rocks.Variant==n%veg.rocks.Length, $"Rock selection {rocks.Variant}, step {n}, management {park.ManagementOpen}");
                Input(false,false);
                apply.Invoke(park, new object[]{mouse,site});
                var model = veg.rocks[n%veg.rocks.Length];
                Check(rocks.Variant==n%veg.rocks.Length && Field<GameObject>(park,"modelPreview")
                    .GetComponentsInChildren<MeshFilter>().Any(m=>m.sharedMesh==model.GetComponent<MeshFilter>().sharedMesh), "Cycle preview "+n);
            }
            Input(false,true);
            apply.Invoke(park,new object[]{mouse,site});
            Input(false,false);
            var data=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));
            Check(data.rocks.Contains(site) && data.rockVisuals.Single(r=>r.cell==site).prefab==veg.rocks[1].name, "Selected rock saved");
            var grid=new SquareBuildGrid(new Vector3(700,3,700),2,50,50);
            var parent=new GameObject("Rock restore check");
            using(var restored=new RockConstruction(grid,parent.transform,Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt").cliff))
            {
                Check(restored.TryPlace(new SceneryAnchor(site),data.rockVisuals.Single().prefab),"Restore selected rock");
                restored.RefreshTerrain();
                Check(parent.GetComponentsInChildren<MeshFilter>().Any(m=>m.sharedMesh==veg.rocks[1].GetComponent<MeshFilter>().sharedMesh),"Restored rock model");
                Check(restored.TryPlace(new Vector2Int(4,4)) && restored.CaptureVisuals().Count==1, "Legacy seeded rock");
            }
            Object.Destroy(parent);
            var palette=Field<ConstructionPalette>(park,"palette");
            var scenery=ParkSceneryDefinition.Load();
            void PlaceVariants(string button,string handler,GameObject[] choices,int offset)
            {
                Field<Button>(palette,button).onClick.Invoke();
                var place=typeof(BuildModeController).GetMethod(handler,BindingFlags.Instance|BindingFlags.NonPublic);
                for(int n=0;n<choices.Length;n++)
                {
                    int slot=n+offset;
                    var target=new Vector2Int(slot%5,slot<5?23:25);
                    Input(n!=0,false);
                    late.Invoke(park,null);
                    Input(false,false);
                    place.Invoke(park,new object[]{mouse,target});
                    var expected=choices[n].GetComponent<MeshFilter>().sharedMesh;
                    Check(Field<GameObject>(park,"modelPreview").GetComponentInChildren<MeshFilter>().sharedMesh==expected, "Preview "+choices[n].name);
                    Input(false,true);
                    place.Invoke(park,new object[]{mouse,target});
                    Input(false,false);
                    Check(park.Environment.GravestonesAt(target)+park.Environment.ScarecrowsAt(target)==1,"Place "+choices[n].name);
                }
            }
            PlaceVariants("gravestoneChoice","ApplyGravestone",scenery.gravestones,0);
            PlaceVariants("scarecrowChoice","ApplyScarecrow",scenery.scarecrows,7);
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            Application.runInBackground = background;
            InputSystem.settings = oldSettings;
            Object.Destroy(settings);
        }
    }

    static void Shot(Camera cam, string name, Vector3 eye, Vector3 focus)
    {
        cam.transform.position = eye;
        cam.transform.LookAt(focus);
        var rt = RenderTexture.GetTemporary(1100, 660, 24);
        var old = cam.targetTexture;
        var active = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        texture.Apply();
        File.WriteAllBytes(name + ".png", texture.EncodeToPNG());
        cam.targetTexture = old;
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(rt);
        Object.Destroy(texture);
    }
}
