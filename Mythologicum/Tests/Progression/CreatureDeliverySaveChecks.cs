using System;
using System.Collections.Generic;
using System.IO;
using Mythologicum;
using UnityEngine;

public static class CreatureDeliverySaveChecks
{
    private static int checks;
    private static void Check(bool condition, string reason) { checks++; if (!condition) throw new Exception(reason); }
    private static void Reject(Action action, string reason)
    { bool rejected = false; try { action(); } catch (InvalidDataException) { rejected = true; } Check(rejected, reason); }

    private static SavedActor Actor(string species, Vector2Int cell) => new SavedActor
    { species = species, cell = cell, health = 100, energy = 80, happiness = 70, hunger = 20 };
    private static SavedCreatureDelivery Order(SquareBuildGrid grid, CreatureDeliveryPhase phase = CreatureDeliveryPhase.Queued)
    {
        var item = new SavedCreatureDelivery { id = 1, building = 0, species = "Chupacabra",
            destination = new Vector2Int(7, 7), approach = new Vector2Int(7, 7), phase = phase };
        if (phase != CreatureDeliveryPhase.Queued)
        {
            item.hasCourier = true; item.courier = Actor("ExpeditionDeliveryCourier", new Vector2Int(2, 2));
            item.courierPosition = grid.CellCenter(item.courier.cell) + Vector3.up * .85f; item.courierYaw = 45;
        }
        if (phase == CreatureDeliveryPhase.Outbound)
        { item.hasCargo = true; item.cargo = Actor("Chupacabra", item.courier.cell); item.cargo.sedation = 90; }
        return item;
    }
    private static bool ActorValid(SavedActor item) => item != null && item.health > 0 && !float.IsNaN(item.health)
        && !float.IsInfinity(item.health) && !float.IsNaN(item.hunger);

    public static void Main()
    {
        var grid = new SquareBuildGrid(Vector3.zero, 2, 12, 12);
        var network = new ParkBuildingNetwork(grid, new FenceLayout(grid));
        var rules = new ProgressionRules { startingCreatures = new[] { new CreatureStock { species = "Chupacabra", count = 2 } } };
        var economy = new ParkEconomy(1234);
        var stock = new ParkProgression(rules, economy, network, new Dictionary<string, int> { { "Chupacabra", 2 } });
        int revision = stock.Revision;
        Check(stock.Stock("Chupacabra") == 2, "Acquired stock begins available without a delivery reservation");
        Check(!stock.TryReserveCreature(null) && !stock.TryReserveCreature("Missing") && stock.Revision == revision,
            "Invalid or absent species cannot reserve inventory or mutate revision");
        Check(stock.TryReserveCreature("Chupacabra") && stock.Stock("Chupacabra") == 1 && stock.Revision == revision + 1,
            "An accepted delivery reserves exactly one creature");
        Check(stock.TryReserveCreature("Chupacabra") && stock.Stock("Chupacabra") == 0,
            "A second acquired creature can be reserved independently");
        revision = stock.Revision;
        Check(!stock.TryReserveCreature("Chupacabra") && stock.Stock("Chupacabra") == 0 && stock.Revision == revision,
            "Already reserved stock cannot be promised twice or become negative");
        Check(!stock.ReturnReservedCreature(null) && !stock.ReturnReservedCreature("Missing") && stock.Revision == revision,
            "Cancelling an invalid species never manufactures acquired stock");
        Check(stock.ReturnReservedCreature("Chupacabra") && stock.Stock("Chupacabra") == 1,
            "An unspawned delivery cancellation restores one reserved creature");
        Check(economy.Balance == 1234 && economy.Income == 0 && economy.Expenses == 0,
            "Creature reservations are inventory transfers rather than new purchases or income");
        var captured = stock.Capture(network.Records);
        Check(captured.regionVersion == ExpeditionRegionMigration.CurrentVersion && captured.inventory.Find(item => item.species == "Chupacabra").count == 1,
            "Progression snapshots retain the unreserved stock and the existing region schema marker");
        var reloaded = new ParkProgression(rules, economy, network, new Dictionary<string, int> { { "Chupacabra", 2 } });
        reloaded.Restore(captured, network.Records);
        Check(reloaded.Stock("Chupacabra") == 1 && reloaded.TryReserveCreature("Chupacabra") && !reloaded.TryReserveCreature("Chupacabra"),
            "Reloading inventory does not reissue a reservation or duplicate available creatures");

        var records = new List<ParkBuildingRecord>
        {
            new ParkBuildingRecord(new BuildingFootprint(new BuildingDefinition { kind = BuildingKind.ExpeditionCentre }, new Vector2Int(1, 1), 0)),
            new ParkBuildingRecord(new BuildingFootprint(new BuildingDefinition { kind = BuildingKind.Kiosk }, new Vector2Int(4, 1), 0))
        };
        void Validate(IReadOnlyList<SavedCreatureDelivery> items, int next = 1)
            => CreatureDeliveryWorld.ValidateSaved(items, next, records, grid, id => id == "Chupacabra", ActorValid, ActorValid);
        Validate(null, 0); Validate(new List<SavedCreatureDelivery>(), 20);
        Check(true, "Legacy saves without deliveries and empty histories with a retained ID counter remain valid");
        foreach (CreatureDeliveryPhase phase in Enum.GetValues(typeof(CreatureDeliveryPhase)))
        {
            var item = Order(grid, phase); Validate(new[] { item });
            Check(item.phase == phase && item.id == 1, "Validation preserves a valid delivery phase without mutation: " + phase);
        }
        Reject(() => Validate(null, -1), "Negative delivery history counters are rejected even for empty payloads");
        Reject(() => Validate(new[] { Order(grid) }, 0), "An active ID cannot exceed the persisted monotonic ID counter");
        var duplicate = Order(grid);
        Reject(() => Validate(new[] { duplicate, duplicate }), "Duplicate delivery IDs cannot represent one reserved creature twice");
        duplicate = Order(grid); var other = Order(grid); other.id = 2;
        Reject(() => Validate(new[] { duplicate, other }, 2), "Two pending deliveries cannot reserve the same drop-off cell");
        var returning = Order(grid, CreatureDeliveryPhase.Returning); returning.id = 2;
        Validate(new[] { Order(grid), returning }, 2);
        Check(true, "An already delivered returning courier does not retain a creature reservation at its old destination");

        void Invalid(Action<SavedCreatureDelivery> mutate, string reason, CreatureDeliveryPhase phase = CreatureDeliveryPhase.Queued)
        { var item = Order(grid, phase); mutate(item); Reject(() => Validate(new[] { item }), reason); }
        Invalid(item => item.id = 0, "Zero delivery IDs are invalid");
        Invalid(item => item.building = -2, "Impossible negative building indices are invalid");
        Invalid(item => item.building = records.Count, "A delivery cannot point outside its saved building list");
        Invalid(item => item.building = 1, "A kiosk cannot masquerade as an expedition delivery centre");
        var removedHome = Order(grid); removedHome.building = -1; Validate(new[] { removedHome });
        Check(true, "A removed home can be reconciled by restoring and cancelling its queued reservation once");
        Invalid(item => item.species = "Missing", "Unknown delivery species are rejected");
        Invalid(item => item.phase = (CreatureDeliveryPhase)999, "Unknown phases cannot bypass reservation ownership");
        Invalid(item => item.destination = new Vector2Int(12, 2), "Off-map destinations are rejected");
        Invalid(item => item.approach = new Vector2Int(-1, 2), "Off-map courier approach cells are rejected");
        Invalid(item => item.hasCourier = true, "A queued reservation cannot already own a courier");
        Invalid(item => item.hasCargo = true, "A queued reservation cannot already own a spawned creature");
        Invalid(item => item.hasCourier = false, "An outbound delivery must retain its carrier", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.hasCargo = false, "An outbound delivery must retain its sole creature payload", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.hasCargo = true, "A returning courier cannot duplicate the creature already released in the park", CreatureDeliveryPhase.Returning);
        Invalid(item => item.courier = null, "A courier presence flag requires an actual actor snapshot", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.cargo = null, "A cargo presence flag requires an actual creature snapshot", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.courier.species = "Mercenary", "Normal personnel cannot be restored as a temporary courier", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.cargo.species = "Oni", "A payload cannot change the reserved species", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.cargo.cell = new Vector2Int(3, 3), "Carried creatures resume on the courier's logical safe-side cell", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.cargo.sedation = 0, "An outbound transport cannot resume with an uncontrolled awake cargo", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.cargo.health = 0, "A living creature reservation cannot restore a dead payload", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.courier.health = float.NaN, "Invalid courier health is rejected", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.courier.capturedByAquatic = true, "A detached courier snapshot cannot omit a live predator capture link", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.cargo.hasAquaticHunt = true, "An animal in a carrier cannot also own a hunting state", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.cargo.hasShelterHome = true, "A new animal in transit cannot duplicate a shelter binding", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.courierPosition = new Vector3(float.NaN, 1, 1), "Non-finite courier positions are rejected", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.courierPosition = new Vector3(100, 1, 100), "A courier cannot be restored far from its logical cell", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.courierPosition = new Vector3(5, 1000000, 5), "Unbounded courier height is rejected", CreatureDeliveryPhase.Outbound);
        Invalid(item => item.courierYaw = float.PositiveInfinity, "Non-finite carrier orientation is rejected", CreatureDeliveryPhase.Outbound);

        // Construction and fencing can invalidate an order between dispatch and save.
        // Shape validation must permit this legitimate paused state so the runtime can wait/reroute.
        var blocked = Order(grid); grid.TryOccupy(blocked.destination, BuildCellContent.Building);
        Validate(new[] { blocked });
        Check(true, "A blocked destination remains loadable rather than losing its already reserved creature");
        Console.WriteLine("PASS: " + checks + " delivery stock ownership, legacy compatibility and saved-payload integrity checks.");
    }
}
