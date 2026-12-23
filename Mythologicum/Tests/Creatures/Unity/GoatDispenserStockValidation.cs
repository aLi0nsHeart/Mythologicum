using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class GoatDispenserStockValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "GoatDispenserStockResults.txt");
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("GOAT STOCK PASS: " + why); }
    private static void Set(object owner, string name, object value)
    { var field = owner.GetType().GetField(name, Hidden); if (field != null) field.SetValue(owner, value); else owner.GetType().GetProperty(name, Hidden).SetValue(owner, value); }
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    static GoatDispenserStockValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("GoatDispenserStock.running", false)) return;
            SessionState.SetBool("GoatDispenserStock.running", false);
            try { Run(); File.WriteAllText(Result, "PASS: " + checks + " native enclosure stocking, source independence, release and supply checks."); EditorApplication.Exit(0); }
            catch (Exception error) { File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("GoatDispenserStock.running", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
    }
    private sealed class Fixture : IDisposable
    {
        public readonly SquareBuildGrid Grid = new SquareBuildGrid(new Vector3(3000, 0, 3000), 2, 24, 16);
        public readonly FenceLayout Fences;
        public readonly ParkBuildingNetwork Buildings;
        public readonly CreatureWorld World;
        public readonly CreatureDefinition Goat;
        private readonly Material material;
        private readonly CreatureSimulationDefinition simulation;
        public Fixture(bool enclosed = true)
        {
            Fences = new FenceLayout(Grid); Buildings = new ParkBuildingNetwork(Grid, Fences);
            Check(Buildings.TryPlace(new BuildingFootprint(new BuildingDefinition { kind = BuildingKind.ParkEntrance,
                width = 1, depth = 1 }, new Vector2Int(0, 15), 0)) != null, "Place the required park entrance");
            Goat = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat")); Goat.name = "Goat"; Goat.visualPrefab = null;
            Goat.hungerPerSecond = Goat.energyDrainPerSecond = 0;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            simulation = ScriptableObject.CreateInstance<CreatureSimulationDefinition>(); simulation.placementSpacingTiles = 0;
            World = new CreatureWorld(Grid, Fences, Buildings, null, material, new[] { Goat }, null, simulation);
            if (enclosed)
            {
                for (int x = 2; x < 22; x++) { Fences.TryAdd(new FenceEdge(new Vector2Int(x, 2), true)); Fences.TryAdd(new FenceEdge(new Vector2Int(x, 14), true)); }
                for (int y = 2; y < 14; y++) { Fences.TryAdd(new FenceEdge(new Vector2Int(2, y), false)); Fences.TryAdd(new FenceEdge(new Vector2Int(22, y), false)); }
            }
        }
        public ParkBuildingRecord Feeder(int x, int y, int maximum = 5)
        {
            var definition = BuildingCatalogDefinition.Current.CreateRuntimeCatalog().Single(d => d.kind == BuildingKind.GoatDispenser).Copy();
            definition.width = definition.depth = 1; definition.dispenseInterval = 1; definition.feederCapacity = 50;
            definition.maximumDispensed = maximum; definition.dispensedCreature = Goat;
            var result = Buildings.TryPlace(new BuildingFootprint(definition, new Vector2Int(x, y), 0));
            Check(result != null && result.IsOpen, "Goat dispenser operates without paths"); return result;
        }
        public CreatureAgent Add(int x, int y)
        { Check(World.TrySpawn(Goat, new Vector2Int(x, y)), "Place a manual goat"); return World.Agents.Last(); }
        public void Tick(float seconds = 1.01f) => typeof(CreatureWorld).GetMethod("TickDispensers", Hidden).Invoke(World, new object[] { seconds });
        public int Living(Func<CreatureAgent, bool> inside = null) => World.Agents.Count(a => a.Alive && a.Health.Alive && (inside == null || inside(a)));
        public void Dispose() { World.Dispose(); Object.Destroy(Goat); Object.Destroy(material); Object.Destroy(simulation); }
    }
    private static void Run()
    {
        var catalog = BuildingCatalogDefinition.Current.CreateRuntimeCatalog();
        Check(catalog.Single(d => d.kind == BuildingKind.GoatDispenser).maximumDispensed == 5,
            "Unity imports the editable five-goat enclosure target");
        Check(catalog.Single(d => d.kind == BuildingKind.FishDispenser).maximumDispensed == 4,
            "The imported fish-school limit remains unchanged");
        Check(new BuildingDefinition { kind = BuildingKind.GoatDispenser }.maximumDispensed == 5,
            "New/default goat definitions also use five");
        using (var f = new Fixture())
        {
            var first = f.Feeder(5, 9); var second = f.Feeder(16, 9);
            for (int x = 4; x < 14; x += 2) f.Add(x, 5);
            int supply = first.FeedStock + second.FeedStock;
            f.Tick(); f.Tick();
            Check(f.Living() == 5 && first.FeedStock + second.FeedStock == supply,
                "Five manually placed goats stop all dispensers without consuming stock");
            f.World.Agents.First().Health.Damage(10000); f.Tick();
            Check(f.Living() == 5 && first.FeedStock + second.FeedStock == supply - 1,
                "A dead goat frees exactly one shared place, even before its corpse is cleaned up");
            var released = f.World.Agents.Last();
            Check(Field<ParkBuildingRecord>(released, "SourceDispenser") == first,
                "Replacement retains normal dispenser provenance for saves");
            Set(released, "Cell", new Vector2Int(0, 0)); released.transform.position = f.Grid.ActorPosition(released.Cell, f.Goat.bodyScale.y);
            f.Tick();
            Check(f.Living(a => a.Cell.x >= 2 && a.Cell.x < 22 && a.Cell.y >= 2 && a.Cell.y < 14) == 5 && f.Living() == 6,
                "An escaped dispenser-born goat no longer prevents restocking its former enclosure");
            int beforeBreach = first.FeedStock + second.FeedStock;
            f.Fences.TryRemove(new FenceEdge(new Vector2Int(3, 2), true)); f.Tick();
            Check(f.Living() == 6 && first.FeedStock + second.FeedStock == beforeBreach,
                "Opening the fence invalidates cached regions and counts the newly connected stock");
        }
        using (var f = new Fixture())
        {
            for (int y = 2; y < 14; y++) f.Fences.TryAdd(new FenceEdge(new Vector2Int(12, y), false));
            var left = f.Feeder(5, 9); var right = f.Feeder(17, 9);
            for (int x = 3; x < 8; x++) f.Add(x, 5);
            int leftSupply = left.FeedStock;
            for (int i = 0; i < 10; i++) f.Tick();
            Check(f.Living(a => a.Cell.x < 12) == 5 && f.Living(a => a.Cell.x >= 12) == 5 && left.FeedStock == leftSupply,
                "Separate enclosures each maintain their own five-goat population");
        }
        using (var f = new Fixture())
        {
            var feeder = f.Feeder(17, 9);
            for (int y = 2; y < 14; y++) Check(f.Grid.TryOccupy(new Vector2Int(12, y), BuildCellContent.Building), "Place a solid internal obstruction");
            for (int x = 3; x < 8; x++) f.Add(x, 5);
            int supply = feeder.FeedStock; f.Tick();
            Check(f.Living() == 5 && feeder.FeedStock == supply,
                "Buildings and inaccessible pockets do not split one fence enclosure into extra quotas");
        }
        using (var f = new Fixture())
        {
            var feeder = f.Feeder(5, 2); // Its front points outside the southern fence.
            for (int x = 3; x < 8; x++) f.Add(x, 0);
            f.Fences.TrySetGate(new FenceEdge(new Vector2Int(10, 2), true));
            for (int i = 0; i < 8; i++) f.Tick();
            Check(f.Living(a => a.Cell.y >= 2 && a.Cell.y < 14) == 5 && f.Living(a => a.Cell.y < 2) == 5,
                "Outside goats and closed staff gates do not block stocking; a wall-facing feeder releases inside");
        }
        using (var f = new Fixture(false))
        {
            var first = f.Feeder(5, 9); var second = f.Feeder(17, 9);
            for (int i = 0; i < 8; i++) f.Tick();
            Check(f.Living() == 5, "Unfenced feeders share one connected-area quota instead of producing unlimited goats");
        }
        using (var f = new Fixture())
        {
            var feeder = f.Feeder(5, 9, 3);
            for (int i = 0; i < 8; i++) f.Tick();
            Check(f.Living() == 3, "Designer-adjusted stocking targets remain effective");
        }
    }
}
