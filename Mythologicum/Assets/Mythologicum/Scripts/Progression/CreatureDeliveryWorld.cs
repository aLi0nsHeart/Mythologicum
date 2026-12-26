using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public enum CreatureDeliveryPhase { Queued = 0, Outbound = 1, Returning = 2 }

    public sealed class CreatureDelivery
    {
        public int Id { get; internal set; }
        public ParkBuildingRecord Home { get; internal set; }
        public CreatureDefinition Definition { get; internal set; }
        public string CaptureRegion { get; internal set; }
        public Vector2Int Destination { get; internal set; }
        public Vector2Int ApproachCell { get; internal set; }
        public CreatureAgent Carrier { get; internal set; }
        public CreatureAgent Cargo { get; internal set; }
        public CreatureDeliveryPhase Phase { get; internal set; }
        internal string StatusId = "delivery.status.queued";
        internal float RetryAfter;
        public string Status => Loc.Resolve(StatusId);
    }

    /// <summary>Temporary, physical expedition couriers. They never join employee lists or charge salaries.</summary>
    public sealed partial class CreatureDeliveryWorld : IDisposable
    {
        private static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly ParkBuildingNetwork buildings;
        private readonly CreatureWorld creatures;
        private readonly ParkProgression progression;
        private readonly PeopleDefinition people;
        private readonly Dictionary<string, CreatureDefinition> species = new Dictionary<string, CreatureDefinition>(StringComparer.Ordinal);
        private readonly CreatureDeliveryDefinition settings;
        private readonly StaffNavigation navigation;
        private readonly List<CreatureDelivery> orders = new List<CreatureDelivery>();
        private readonly Dictionary<(Vector2Int from, Vector2Int destination), Vector2Int?> approachCache = new Dictionary<(Vector2Int, Vector2Int), Vector2Int?>();
        private int cachedGridRevision = -1, cachedFenceRevision = -1;
        private readonly CreatureDefinition courierProfile;
        private int nextId;
        private bool disposed;
        public IReadOnlyList<CreatureDelivery> Deliveries => orders;
        public CreatureDeliveryDefinition Settings => settings;
        public int LastDeliveryId => nextId;

        public CreatureDeliveryWorld(SquareBuildGrid grid, FenceLayout fences, ParkBuildingNetwork buildings,
            CreatureWorld creatures, ParkProgression progression, PeopleDefinition people,
            IEnumerable<CreatureDefinition> species, CreatureDeliveryDefinition settings = null)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.fences = fences ?? throw new ArgumentNullException(nameof(fences));
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.creatures = creatures ?? throw new ArgumentNullException(nameof(creatures));
            this.progression = progression ?? throw new ArgumentNullException(nameof(progression));
            this.people = people; this.settings = settings != null ? settings : CreatureDeliveryDefinition.Current;
            foreach (var item in species ?? throw new ArgumentNullException(nameof(species)))
                if (item != null && !string.IsNullOrEmpty(item.name)) this.species[item.name] = item;
            navigation = new StaffNavigation(grid, fences, creatures.IsClear);
            courierProfile = ScriptableObject.CreateInstance<CreatureDefinition>();
            courierProfile.name = "ExpeditionDeliveryCourier";
            courierProfile.displayName = "delivery.courier.name"; courierProfile.origin = "creature.origin.human";
            courierProfile.tags = CreatureTags.Staff | CreatureTags.Visitor;
            courierProfile.diet = CreatureDiet.None; courierProfile.needsFood = false;
            courierProfile.damage = 0; courierProfile.maximumHealth = this.settings.maximumHealth; courierProfile.threat = this.settings.threat;
            courierProfile.hungerPerSecond = 0; courierProfile.energyDrainPerSecond = 0;
            courierProfile.minimumSpace = 0; courierProfile.manuallyPlaceable = false;
            courierProfile.bodyScale = new Vector3(.5f, .85f, .5f); courierProfile.color = new Color(.2f, .25f, .7f);
        }

        public int PendingCount(string speciesId)
        {
            int count = 0;
            foreach (var order in orders)
                if (order.Phase != CreatureDeliveryPhase.Returning && order.Definition.name == speciesId) count++;
            return count;
        }
        public bool IsCargo(CreatureAgent actor)
        {
            if (actor == null) return false;
            foreach (var order in orders)
                if (order.Phase == CreatureDeliveryPhase.Outbound && order.Cargo == actor && actor.CarriedBy == order.Carrier) return true;
            return false;
        }
        public string ClaimBlock(ParkBuildingRecord home, CreatureDefinition definition)
        {
            if (disposed || home == null || !buildings.Contains(home) || home.Footprint.Definition.kind != BuildingKind.ExpeditionCentre)
                return Loc.Text("delivery.block.centre");
            buildings.Refresh();
            if (!home.IsOpen) return Loc.Text("delivery.block.connection");
            if (definition == null || !definition.active || string.IsNullOrEmpty(definition.name) || !species.ContainsKey(definition.name))
                return Loc.Text("delivery.block.species");
            if (progression.Stock(definition.name) < 1) return Loc.Text("delivery.block.stock");
            if (nextId == int.MaxValue || creatures.NonVisitorPopulation > creatures.PopulationLimit - 2) return Loc.Text("delivery.block.population");
            return "";
        }
        public bool CanDeliver(ParkBuildingRecord home, CreatureDefinition definition, Vector2Int destination)
            => DeliveryBlock(home, definition, destination).Length == 0;
        public string DeliveryBlock(ParkBuildingRecord home, CreatureDefinition definition, Vector2Int destination)
        {
            string reason = ClaimBlock(home, definition); if (reason.Length > 0) return reason;
            foreach (var order in orders)
                if (order.Phase != CreatureDeliveryPhase.Returning && order.Destination == destination)
                    return Loc.Text("delivery.block.reserved");
            if (!creatures.CanSpawn(definition, destination)) return Loc.Text("delivery.block.destination");
            return FindApproach(home.Footprint.AccessCell, destination, out _, out _) ? "" : Loc.Text("delivery.block.access");
        }
        public bool Request(ParkBuildingRecord home, CreatureDefinition definition, Vector2Int destination)
        {
            if (!CanDeliver(home, definition, destination)
                || !FindApproach(home.Footprint.AccessCell, destination, out var approach, out _)
                || !progression.TryReserveCreature(definition.name,out var captureRegion)) return false;
            orders.Add(new CreatureDelivery { Id = ++nextId, Home = home, Definition = definition,
                Destination = destination, ApproachCell = approach, CaptureRegion=captureRegion, Phase = CreatureDeliveryPhase.Queued });
            return true;
        }

        private bool OpenEdge(Vector2Int from, Vector2Int to)
        {
            var edge = from.x != to.x ? new FenceEdge(new Vector2Int(Math.Max(from.x, to.x), from.y), false)
                : new FenceEdge(new Vector2Int(from.x, Math.Max(from.y, to.y)), true);
            return !fences.HasFence(edge) || fences.IsGate(edge);
        }
        private bool FindApproach(Vector2Int from, Vector2Int destination, out Vector2Int approach, out List<Vector2Int> path)
        {
            approach = destination; path = null;
            if (cachedGridRevision != grid.Revision || cachedFenceRevision != fences.Revision)
            {
                cachedGridRevision = grid.Revision; cachedFenceRevision = fences.Revision; approachCache.Clear();
            }
            var key = (from, destination);
            if (approachCache.TryGetValue(key, out var cached))
            { approach = cached ?? destination; return cached.HasValue; }
            bool found = FindApproachUncached(from, destination, out approach, out path);
            if (approachCache.Count >= 256) approachCache.Clear();
            approachCache[key] = found ? approach : (Vector2Int?)null;
            return found;
        }
        private bool FindApproachUncached(Vector2Int from, Vector2Int destination, out Vector2Int approach, out List<Vector2Int> path)
        {
            approach = destination; path = null;
            if (!grid.Contains(destination) || !navigation.IsWalkable(from)) return false;
            if (navigation.IsWalkable(destination))
            {
                path = navigation.FindPath(from, destination);
                return path.Count > 0;
            }
            // Water animals can be handed down from a dry bank, through an opening
            // or authorized staff gate. A solid aquarium wall is still a barrier.
            if (!grid.Habitat.IsWater(destination)) return false;
            foreach (var direction in Directions)
            {
                var bank = destination + direction;
                if (!navigation.IsWalkable(bank) || !OpenEdge(bank, destination)) continue;
                var candidate = navigation.FindPath(from, bank);
                if (candidate.Count == 0 || path != null && candidate.Count >= path.Count) continue;
                path = candidate; approach = bank;
            }
            return path != null;
        }

        private CreatureAgent SpawnCarrier(Vector2Int cell)
        {
            var actor = creatures.SpawnExternal(courierProfile, cell, people != null ? people.police : null);
            if (actor == null) return null;
            actor.gameObject.AddComponent<CreatureDeliveryCourier>();
            UseLocomotion(actor); return actor;
        }
        private void UseLocomotion(CreatureAgent actor)
        {
            if (actor.BodyAnimator == null || people?.civilians == null) return;
            bool female = actor.Body.name.IndexOf("Female", StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (var model in people.civilians)
            {
                if (model == null || model.name.IndexOf(female ? "_Female_" : "_Male_", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var animator = model.GetComponentInChildren<Animator>();
                if (animator?.runtimeAnimatorController == null) continue;
                actor.BodyAnimator.runtimeAnimatorController = animator.runtimeAnimatorController;
                actor.BodyAnimator.applyRootMotion = false; return;
            }
        }
        private void BindCarrier(CreatureDelivery order)
        {
            if (order.Carrier != null)
            {
                var marker = order.Carrier.GetComponent<CreatureDeliveryCourier>();
                if (marker != null) marker.Delivery = order;
            }
        }
        private void SetPhase(CreatureDelivery order, CreatureDeliveryPhase phase, string status)
        {
            order.Phase = phase; order.StatusId = status; BindCarrier(order);
            if (order.Cargo != null && phase == CreatureDeliveryPhase.Outbound) order.Cargo.StaffStatus = "delivery.status.carried";
        }
        private void ConfigureCargo(CreatureDelivery order)
        {
            if (order.Cargo == null || order.Carrier == null) return;
            order.Cargo.CaptureRegion=order.CaptureRegion;
            order.Cargo.IsSedated = true; order.Cargo.SedationRemaining = settings.transportSedationSeconds;
            if (order.Cargo.CarriedBy != order.Carrier) creatures.BeginCarry(order.Cargo, order.Carrier);
            creatures.RefreshTransportCargoPose(order.Cargo);
            order.Cargo.StaffStatus = "delivery.status.carried"; BindCarrier(order);
        }

        /// <summary>Normalize cancellations before either a simulation update or a save snapshot.</summary>
        public void PrepareSnapshot()
        {
            for (int i = orders.Count - 1; i >= 0; i--)
            {
                var order = orders[i];
                if (order.Phase == CreatureDeliveryPhase.Queued)
                {
                    if (!buildings.Contains(order.Home))
                    { progression.ReturnReservedCreature(order.Definition.name,order.CaptureRegion); orders.RemoveAt(i); }
                    continue;
                }
                var carrier = order.Carrier;
                if (carrier == null || !carrier.Alive || carrier.CapturedBy != null || !navigation.IsWalkable(carrier.Cell))
                {
                    if (order.Cargo != null && order.Cargo.Alive)
                    {
                        // A courier lost on unsuitable water/terrain cannot strand a
                        // new animal there. Undo only that still-held reservation.
                        if (!creatures.CanOccupy(order.Definition, carrier != null ? carrier.Cell : order.Cargo.Cell)
                            && creatures.ReturnTransportCargo(order.Cargo))
                            progression.ReturnReservedCreature(order.Definition.name,order.CaptureRegion);
                        else
                        {
                            creatures.CancelCarry(order.Cargo); creatures.ReleaseTransportOwnership(order.Cargo);
                            order.Cargo.StaffStatus = "creature.staff.transport_interrupted_animal_placed_on_the_ground";
                        }
                    }
                    if (carrier != null) creatures.RemoveExternal(carrier);
                    order.Cargo = null; orders.RemoveAt(i); continue;
                }
                if (order.Phase == CreatureDeliveryPhase.Outbound && (order.Cargo == null || !order.Cargo.Alive || order.Cargo.CarriedBy != carrier))
                {
                    if (order.Cargo != null){if(order.Cargo.CarriedBy==carrier)creatures.CancelCarry(order.Cargo);creatures.ReleaseTransportOwnership(order.Cargo);}
                    order.Cargo = null; SetPhase(order, CreatureDeliveryPhase.Returning, "delivery.status.returning");
                }
                if (order.Phase == CreatureDeliveryPhase.Returning && !buildings.Contains(order.Home))
                { creatures.RemoveExternal(carrier); orders.RemoveAt(i); }
            }
        }

        public void Tick(float dt)
        {
            if (disposed || dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            buildings.Refresh(); PrepareSnapshot();
            // Oldest claims leave first. Only this loop can create courier actors.
            for (int i = 0; i < orders.Count; i++)
            {
                var order = orders[i]; order.RetryAfter -= dt;
                if (order.Phase == CreatureDeliveryPhase.Queued)
                {
                    if (order.RetryAfter > 0 || !order.Home.IsOpen) continue;
                    order.RetryAfter = Mathf.Max(.05f, settings.retrySeconds);
                    int active = 0;
                    foreach (var other in orders)
                        if (other.Home == order.Home && other.Phase != CreatureDeliveryPhase.Queued) active++;
                    if (active >= Math.Max(1, settings.maxConcurrentPerCentre)) continue;
                    if (creatures.NonVisitorPopulation > creatures.PopulationLimit - 2 || !navigation.IsWalkable(order.Home.Footprint.AccessCell)
                        || !creatures.CanSpawn(order.Home.Footprint.AccessCell))
                    { order.StatusId = "delivery.status.waiting_exit"; continue; }
                    if (!FindApproach(order.Home.Footprint.AccessCell, order.Destination, out var approach, out _))
                    { order.StatusId = "delivery.status.blocked"; continue; }
                    order.Carrier = SpawnCarrier(order.Home.Footprint.AccessCell);
                    if (order.Carrier == null) { order.StatusId = "delivery.status.waiting_exit"; continue; }
                    order.Cargo = creatures.SpawnCarried(order.Definition, order.Carrier);
                    if (order.Cargo == null)
                    { creatures.RemoveExternal(order.Carrier); order.Carrier = null; order.StatusId = "delivery.status.waiting_exit"; continue; }
                    order.ApproachCell = approach; ConfigureCargo(order);
                    SetPhase(order, CreatureDeliveryPhase.Outbound, "delivery.status.outbound"); order.RetryAfter = 0;
                }
                if (order.Phase == CreatureDeliveryPhase.Outbound) TickOutbound(order, dt);
                else if (order.Phase == CreatureDeliveryPhase.Returning) TickReturning(order, dt);
            }
        }
        private void TickOutbound(CreatureDelivery order, float dt)
        {
            var actor = order.Carrier;
            if (actor == null || order.Cargo == null) return;
            if(!creatures.AssembleTransport(order.Cargo,dt))
            {order.StatusId=order.Cargo.TransportRig.IsTank?"transport.loading_tank":"transport.loading_cage";creatures.RefreshExternal(actor);return;}
            if (order.RetryAfter <= 0)
            {
                order.RetryAfter = Mathf.Max(.05f, settings.retrySeconds);
                bool validApproach = order.ApproachCell == order.Destination && navigation.IsWalkable(order.ApproachCell)
                    || grid.Habitat.IsWater(order.Destination) && navigation.IsWalkable(order.ApproachCell)
                    && Math.Abs(order.ApproachCell.x - order.Destination.x) + Math.Abs(order.ApproachCell.y - order.Destination.y) == 1
                    && OpenEdge(order.ApproachCell, order.Destination);
                if (!validApproach || !SetGoal(actor, order.ApproachCell))
                {
                    if (!FindApproach(actor.Cell, order.Destination, out var approach, out _) || !SetGoal(actor, approach))
                    {
                        actor.Route.Clear(); actor.Goal = null;
                        actor.transform.position = grid.ActorPosition(actor.Cell, actor.Definition.bodyScale.y);
                        order.StatusId = "delivery.status.blocked"; return;
                    }
                    order.ApproachCell = approach;
                }
                order.StatusId = "delivery.status.outbound";
            }
            Move(actor, dt);
            ConfigureCargo(order);
            if (actor.Cell == order.ApproachCell && actor.Route.Count == 0 && AtNode(actor))
            {
                if(!creatures.UnpackTransport(order.Cargo,dt))
                {order.StatusId="transport.unpacking";creatures.RefreshExternal(actor);return;}
                if (!creatures.DropCarried(order.Cargo, order.Destination, order.ApproachCell != order.Destination))
                { order.StatusId = "delivery.status.drop_blocked"; return; }
                order.Cargo.SedationRemaining = Mathf.Max(0, settings.wakeAfterDropSeconds);
                order.Cargo.StaffStatus = "delivery.status.delivered";
                order.Cargo = null; actor.Goal = null;
                SetPhase(order, CreatureDeliveryPhase.Returning, "delivery.status.returning"); order.RetryAfter = 0;
            }
            creatures.RefreshExternal(actor);
        }
        private void TickReturning(CreatureDelivery order, float dt)
        {
            var actor = order.Carrier; if (actor == null) return;
            if (!buildings.Contains(order.Home)) { creatures.RemoveExternal(actor); orders.Remove(order); return; }
            var home = order.Home.Footprint.AccessCell;
            if (actor.Cell == home && actor.Route.Count == 0 && AtNode(actor))
            { creatures.RemoveExternal(actor); orders.Remove(order); return; }
            if (order.RetryAfter <= 0)
            {
                order.RetryAfter = Mathf.Max(.05f, settings.retrySeconds);
                order.StatusId = SetGoal(actor, home) ? "delivery.status.returning" : "delivery.status.return_blocked";
            }
            Move(actor, dt); creatures.RefreshExternal(actor);
        }
        private bool SetGoal(CreatureAgent actor, Vector2Int target)
        {
            if (actor.Goal == target && actor.Route.Count > 0) return true;
            bool moving = actor.Route.Count > 0 && navigation.CanCross(actor.Cell, actor.Route[0]);
            var route = navigation.FindPath(moving ? actor.Route[0] : actor.Cell, target);
            if (route.Count == 0) return false;
            actor.Route.Clear(); actor.Goal = target;
            if (!moving && route.Count == 1 && !AtNode(actor)) actor.Route.Add(actor.Cell);
            for (int i = moving ? 0 : 1; i < route.Count; i++) actor.Route.Add(route[i]);
            return true;
        }
        private bool AtNode(CreatureAgent actor) => (actor.transform.position - grid.ActorPosition(actor.Cell, actor.Definition.bodyScale.y)).sqrMagnitude < .0001f;
        private void Move(CreatureAgent actor, float dt)
        {
            if (actor.Route.Count == 0) return;
            var next = actor.Route[0];
            if (next != actor.Cell && !navigation.CanCross(actor.Cell, next))
            {
                actor.Route.Clear(); actor.Goal = null;
                actor.transform.position = grid.ActorPosition(actor.Cell, actor.Definition.bodyScale.y); return;
            }
            Vector3 goal = grid.ActorPosition(next, actor.Definition.bodyScale.y), direction = goal - actor.transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > .001f) actor.transform.rotation = Quaternion.LookRotation(direction);
            actor.transform.position = Vector3.MoveTowards(actor.transform.position, goal, Mathf.Max(.1f, settings.walkSpeed)*(actor.DrivingTransport!=null?actor.DrivingTransport.SpeedMultiplier:1) * dt);
            if (grid.Terrain != null) actor.transform.position = grid.ProjectToGround(actor.transform.position, actor.Definition.bodyScale.y);
            if ((actor.transform.position - goal).sqrMagnitude < .0001f) { actor.Cell = next; actor.Route.RemoveAt(0); }
            actor.Activity = CreatureActivity.Wandering;
        }
        public void Dispose()
        {
            if (disposed) return; disposed = true;
            foreach (var order in orders)
            {
                if (order.Cargo != null) creatures.CancelCarry(order.Cargo);
                if (order.Carrier != null) creatures.RemoveExternal(order.Carrier);
            }
            orders.Clear(); UnityEngine.Object.Destroy(courierProfile);
        }
    }
}
