using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class SavedCreatureDelivery
    {
        public int id, building = -1;
        public string species;
        public string captureRegion;
        public Vector2Int destination, approach;
        public CreatureDeliveryPhase phase;
        // Unity serializes missing nested reference objects as empty objects in
        // some versions. These flags distinguish a reservation from live actors.
        public bool hasCourier, hasCargo;
        public SavedActor courier, cargo;
        public Vector3 courierPosition;
        public float courierYaw;
    }

    public sealed partial class CreatureDeliveryWorld
    {
        public List<SavedCreatureDelivery> Capture(IReadOnlyList<ParkBuildingRecord> records, Func<CreatureAgent, SavedActor> captureActor)
        {
            if (records == null || captureActor == null) throw new ArgumentNullException();
            PrepareSnapshot();
            var result = new List<SavedCreatureDelivery>();
            foreach (var order in orders)
            {
                int home = -1;
                for (int i = 0; i < records.Count; i++) if (records[i] == order.Home) { home = i; break; }
                var saved = new SavedCreatureDelivery
                {
                    id = order.Id, building = home, species = order.Definition.name,
                    captureRegion=order.CaptureRegion,
                    destination = order.Destination, approach = order.ApproachCell, phase = order.Phase,
                    hasCourier = order.Carrier != null && order.Carrier.Alive,
                    hasCargo = order.Phase == CreatureDeliveryPhase.Outbound && order.Cargo != null && order.Cargo.Alive
                };
                if (saved.hasCourier)
                {
                    saved.courier = captureActor(order.Carrier);
                    saved.courierPosition = order.Carrier.transform.position;
                    saved.courierYaw = order.Carrier.transform.eulerAngles.y;
                }
                if (saved.hasCargo)
                {
                    saved.cargo = captureActor(order.Cargo);
                    // Carry offsets and halfway movement can lie across a cell
                    // boundary. Resume from the carrier's logical safe-side cell.
                    saved.cargo.cell = saved.courier.cell;
                }
                result.Add(saved);
            }
            return result;
        }

        /// <summary>Checks shape and actor ownership without requiring a currently open route.</summary>
        public static void ValidateSaved(IReadOnlyList<SavedCreatureDelivery> saved, int savedNextId,
            IReadOnlyList<ParkBuildingRecord> records, SquareBuildGrid checkGrid,
            Predicate<string> knownSpecies, Predicate<SavedActor> validCourier, Predicate<SavedActor> validCargo)
        {
            if (savedNextId < 0) throw InvalidDelivery();
            if (saved == null) return; // No delivery data in older parks.
            if (records == null || checkGrid == null || knownSpecies == null || validCourier == null || validCargo == null)
                throw new ArgumentNullException();
            var ids = new HashSet<int>();
            var targets = new HashSet<Vector2Int>();
            foreach (var item in saved)
            {
                if (item == null || item.id <= 0 || item.id > savedNextId || !ids.Add(item.id)
                    || !CreatureTaxonomy.ValidCaptureRegion(item.captureRegion)
                    || item.building < -1 || item.building >= records.Count
                    || item.building >= 0 && records[item.building].Footprint.Definition.kind != BuildingKind.ExpeditionCentre
                    || string.IsNullOrEmpty(item.species) || !knownSpecies(item.species)
                    || !Enum.IsDefined(typeof(CreatureDeliveryPhase), item.phase)
                    || !checkGrid.Contains(item.destination) || !checkGrid.Contains(item.approach)) throw InvalidDelivery();
                bool queued = item.phase == CreatureDeliveryPhase.Queued;
                bool outbound = item.phase == CreatureDeliveryPhase.Outbound;
                if ((queued && (item.hasCourier || item.hasCargo)) || (!queued && !item.hasCourier)
                    || item.hasCargo != outbound || (queued || outbound) && !targets.Add(item.destination)) throw InvalidDelivery();
                if (item.hasCourier)
                {
                    if (item.courier == null || item.courier.species != "ExpeditionDeliveryCourier" || !validCourier(item.courier) || !SavedFinite(item.courierPosition.x)
                        || !SavedFinite(item.courierPosition.y) || !SavedFinite(item.courierPosition.z) || !SavedFinite(item.courierYaw)
                        || item.courier.retire || item.courier.sedate || item.courier.capturedByAquatic
                        || item.courier.hasAquaticHunt || item.courier.hasShelterHome || item.courier.shelterSleeping || item.courier.shelterRetreat)
                        throw InvalidDelivery();
                    Vector3 logical = checkGrid.CellCenter(item.courier.cell);
                    if (!checkGrid.Contains(checkGrid.WorldToCell(item.courierPosition))
                        || Math.Abs(item.courierPosition.x - logical.x) > checkGrid.CellSize * 1.01f
                        || Math.Abs(item.courierPosition.z - logical.z) > checkGrid.CellSize * 1.01f
                        || Math.Abs(item.courierPosition.y - checkGrid.GroundHeight(item.courierPosition)) > Math.Max(2f, checkGrid.CellSize * 4f))
                        throw InvalidDelivery();
                }
                if (item.hasCargo && (item.cargo == null || item.cargo.species != item.species || !validCargo(item.cargo) || item.cargo.sedation <= 0
                    || CreatureTaxonomy.CanonicalCaptureRegion(item.cargo.captureRegion)!=CreatureTaxonomy.CanonicalCaptureRegion(item.captureRegion)
                    || item.cargo.cell != item.courier.cell || item.cargo.retire || item.cargo.sedate || item.cargo.capturedByAquatic
                    || item.cargo.hasAquaticHunt || item.cargo.hasShelterHome || item.cargo.shelterSleeping || item.cargo.shelterRetreat))
                    throw InvalidDelivery();
            }
        }

        public void Restore(IReadOnlyList<SavedCreatureDelivery> saved, int savedNextId,
            IReadOnlyList<ParkBuildingRecord> records, Action<CreatureAgent, SavedActor> restoreActor)
        {
            if (orders.Count != 0) throw new InvalidOperationException("Creature deliveries must be restored into an empty world.");
            if (records == null || restoreActor == null) throw new ArgumentNullException();
            nextId = savedNextId;
            if (saved == null) return;
            foreach (var item in saved)
            {
                if (!species[item.species].active)
                {
                    // A returning courier already dropped off its cargo.
                    if (item.phase != CreatureDeliveryPhase.Returning)
                        progression.ReturnReservedCreature(item.species, item.captureRegion);
                    continue;
                }
                var order = new CreatureDelivery
                {
                    Id = item.id, Home = item.building >= 0 ? records[item.building] : null,
                    Definition = species[item.species], Destination = item.destination,
                    CaptureRegion=CreatureTaxonomy.CanonicalCaptureRegion(item.captureRegion),
                    ApproachCell = item.approach, Phase = item.phase
                };
                if (item.hasCourier)
                {
                    order.Carrier = SpawnCarrier(item.courier.cell);
                    if (order.Carrier == null) throw InvalidDelivery();
                    restoreActor(order.Carrier, item.courier);
                    order.Carrier.transform.position = item.courierPosition;
                    order.Carrier.transform.rotation = Quaternion.Euler(0, item.courierYaw, 0);
                }
                if (item.hasCargo)
                {
                    order.Cargo = creatures.SpawnCarried(order.Definition, order.Carrier, item.cargo.visualVariant);
                    if (order.Cargo == null) throw InvalidDelivery();
                    restoreActor(order.Cargo, item.cargo);
                    ConfigureCargo(order);
                    order.Cargo.TransportRig.RestoreProgress(item.cargo.hasTransportContainer?item.cargo.containerAssembly:1,item.cargo.containerUnpack,item.cargo.containerUnpacking);
                    if(item.cargo.hasTransportContainer)order.Cargo.TransportRig.SourceCell=item.cargo.containerSource;
                }
                SetPhase(order, item.phase, item.phase == CreatureDeliveryPhase.Queued ? "delivery.status.queued"
                    : item.phase == CreatureDeliveryPhase.Outbound ? "delivery.status.outbound" : "delivery.status.returning");
                orders.Add(order);
            }
            PrepareSnapshot();
        }

        private static bool SavedFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static InvalidDataException InvalidDelivery() => new InvalidDataException(Loc.Text("delivery.save.invalid"));
    }
}
