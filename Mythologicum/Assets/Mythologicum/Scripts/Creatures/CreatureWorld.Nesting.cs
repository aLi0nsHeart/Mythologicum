using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private readonly System.Collections.Generic.List<Vector2Int> unsupportedFlightNests = new System.Collections.Generic.List<Vector2Int>();
        private readonly System.Collections.Generic.HashSet<Vector2Int> claimedFlightNestSites = new System.Collections.Generic.HashSet<Vector2Int>();
        private int flightNestEnvironmentRevision = -1, flightNestRegistryRevision = -1;
        private void RefreshFlightNests()
        {
            if (flightNestEnvironmentRevision == environment.Revision && flightNestRegistryRevision == ShelterRegistry.Revision) return;
            unsupportedFlightNests.Clear();
            foreach (var cell in ShelterRegistry.Cells)
                if (ShelterRegistry.Contains(cell, ConstructedShelterKind.Nest) && ShelterRegistry.HeightAt(cell) > 0 && environment.TreesAt(cell) == 0) unsupportedFlightNests.Add(cell);
            foreach (var cell in unsupportedFlightNests)
            {
                if (shelterConstruction != null) shelterConstruction.TryRemove(cell); else ShelterRegistry.TryRemove(cell);
                foreach (var actor in agents) if (actor.FlightState?.Nest == cell)
                { actor.FlightState.Nest = null; actor.FlightState.Landed = false; actor.DecisionTimer = 0; }
            }
            flightNestEnvironmentRevision = environment.Revision; flightNestRegistryRevision = ShelterRegistry.Revision;
        }
        public void PrepareAerialSnapshot()
        {
            RefreshFlightNests();
            foreach (var actor in agents)
            {
                var state = actor.FlightState;
                if (state == null || state.HuntPhase == AerialHuntPhase.None || !state.CarryHome || HasFlightNest(actor)) continue;
                state.CarryHome = false; state.HuntLanding = FlightBase(actor.Definition, actor.transform.position);
            }
        }
        private Vector3 NestPosition(CreatureAgent actor, Vector2Int cell)
        {
            Vector3 point = grid.Scenery.ResourcePosition(grid,cell);
            point.y = airNavigation.Floor(actor.Definition, point) + ShelterRegistry.HeightAt(cell);
            return point;
        }
        private bool HasFlightNest(CreatureAgent actor) => actor.FlightState?.Nest is Vector2Int cell && ShelterRegistry.Contains(cell, ConstructedShelterKind.Nest);
        public Vector2Int? CaptureFlightNest(CreatureAgent actor) => HasFlightNest(actor) ? actor.FlightState.Nest : null;
        public bool RestoreFlightNest(CreatureAgent actor, Vector2Int cell, bool sleeping)
        {
            if (!FlightEnabled(actor) || !ShelterRegistry.Contains(cell, ConstructedShelterKind.Nest)) return false;
            var state = FlightState(actor); state.Nest = cell;
            state.Landed = Vector3.Distance(actor.transform.position, NestPosition(actor, cell)) <= actor.Definition.Flight.arrivalDistance;
            if (sleeping) { actor.transform.position = NestPosition(actor, cell); actor.Activity = CreatureActivity.Sleeping; actor.WantsSleep = true; state.Landed = true; state.Landing = true; }
            return true;
        }
        private bool FindNestSite(CreatureAgent actor, out Vector2Int site, out float height)
        {
            site = default; height = 0; float best = float.MaxValue; var settings = actor.Definition.Flight;
            claimedFlightNestSites.Clear();
            foreach (var other in agents)
            {
                if (other == actor || !other.Alive || other.FlightState == null) continue;
                if (other.FlightState.Nest.HasValue) claimedFlightNestSites.Add(other.FlightState.Nest.Value);
                if (other.FlightState.BuildingNest.HasValue) claimedFlightNestSites.Add(other.FlightState.BuildingNest.Value);
            }
            TryLocalSampleBounds(grid, actor.transform.position, settings.nestSearchRadius, out var min, out var max);
            for (int z = min.y; z <= max.y; z++) for (int x = min.x; x <= max.x; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!grid.IsAvailable(cell) || !grid.GroundWalkable(cell) || ShelterRegistry.Occupies(cell) || claimedFlightNestSites.Contains(cell)
                    || environment.GravestonesAt(cell) > 0 || environment.ScarecrowsAt(cell) > 0
                    || shelterConstruction != null && !shelterConstruction.CanPlaceNest(cell)) continue;
                Vector3 point = grid.Scenery.ResourcePosition(grid,cell); float tree = environment.TreeHeightAt(cell);
                if (settings.requiresTreeNest && tree <= 0) continue;
                float cliff = 0;
                foreach (var direction in ShelterDirections)
                    if (grid.Contains(cell + direction)) cliff = Mathf.Max(cliff, point.y - grid.CellCenter(cell + direction).y);
                float distance = HorizontalDistance(actor.transform.position, point);
                if (distance > settings.nestSearchRadius) continue;
                float score = distance - (tree > 0 ? settings.treePreference : 0) - cliff * settings.cliffPreference;
                if (score >= best) continue;
                point.y = airNavigation.Floor(actor.Definition, point) + tree;
                if (!airNavigation.PointClear(TravelProfile(actor), point)
                    || airNavigation.Find(TravelProfile(actor), actor.transform.position, point, movementScratch) != CreaturePathResult.Complete) continue;
                best = score; site = cell; height = tree;
            }
            return best < float.MaxValue;
        }
        private bool TickAerialNeeds(CreatureAgent actor, float dt)
        {
            var state = FlightState(actor); var settings = actor.Definition.Flight;
            if (state.Nest.HasValue && !HasFlightNest(actor)) state.Nest = null;
            if (state.HuntPhase != AerialHuntPhase.None) return false;
            if (state.BuildingNest.HasValue)
            {
                var cell = state.BuildingNest.Value;
                float height = environment.TreeHeightAt(cell);
                if (settings.requiresTreeNest && height <= 0)
                {
                    state.BuildingNest = null; state.Landing = false;
                    actor.ClearMovementPath(); actor.Goal = null;
                    actor.Activity = CreatureActivity.Resting; actor.DecisionTimer = 0;
                    return false;
                }
                Vector3 point = grid.Scenery.ResourcePosition(grid,cell); point.y = airNavigation.Floor(actor.Definition, point) + height;
                actor.Activity = CreatureActivity.BuildingNest;
                if (Vector3.Distance(actor.transform.position, point) > settings.arrivalDistance)
                {
                    if (actor.Motion.Path.Count == 0 && !PlanAir(actor, point, true)) state.BuildingNest = null;
                    return false;
                }
                actor.Motion.Velocity = Vector3.zero;
                actor.transform.position = point; state.Landed = true;
                state.BuildRemaining -= dt;
                if (state.BuildRemaining <= 0)
                {
                    bool built = shelterConstruction != null ? shelterConstruction.TryEnsureNest(cell, height)
                        : ShelterRegistry.TryAdd(cell, ConstructedShelterKind.Nest, height);
                    if (built) state.Nest = cell;
                    state.BuildingNest = null; state.Landing = true; actor.Activity = CreatureActivity.Resting; actor.DecisionTimer = 0;
                }
                return true;
            }
            if (settings.buildsNest && !state.Nest.HasValue && actor.Prey == null && actor.Motion.Path.Count == 0
                && (actor.Activity == CreatureActivity.Resting || actor.Activity == CreatureActivity.SeekingSleep) && time >= state.NestAfter)
            {
                state.NestAfter = time + settings.nestSearchRetrySeconds;
                if (FindNestSite(actor, out var cell, out float height))
                {
                    state.BuildingNest = cell; state.BuildRemaining = settings.nestBuildSeconds;
                    Vector3 point = grid.Scenery.ResourcePosition(grid,cell); point.y = airNavigation.Floor(actor.Definition, point) + height;
                    actor.Activity = CreatureActivity.BuildingNest; PlanAir(actor, point, true);
                }
            }
            return false;
        }
        private bool SeekFlightRest(CreatureAgent actor)
        {
            if (!FlightEnabled(actor) || !actor.Definition.Flight.buildsNest) return false;
            var state = FlightState(actor);
            if (!HasFlightNest(actor))
            {
                actor.Activity = CreatureActivity.SeekingSleep;
                state.LandingForSleep = !actor.Definition.Flight.requiresTreeNest;
                if (actor.Definition.Flight.requiresTreeNest)
                {
                    // Leave the flight motor free to find a tree and build before sleeping.
                    actor.SleepTree = actor.ShelterCell = null;
                    return true;
                }
                return false;
            }
            var point = NestPosition(actor, state.Nest.Value);
            if (Vector3.Distance(actor.transform.position, point) <= actor.Definition.Flight.arrivalDistance && actor.Motion.Speed < .3f)
            {
                actor.transform.position = point; actor.Activity = CreatureActivity.Sleeping; actor.WantsSleep = true;
                actor.Motion.Velocity = Vector3.zero; actor.ClearMovementPath(); state.Landed = true;
                if (actor.Energy.Energy >= actor.Definition.wakeThreshold)
                { actor.WantsSleep = false; actor.Activity = CreatureActivity.Resting; actor.StateTimer = PauseDuration(actor); state.LandingForSleep = false; }
            }
            else { actor.Activity = CreatureActivity.SeekingSleep; state.LandingForSleep = true; PlanAir(actor, point, true); }
            return true;
        }
    }
}
