using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Shared perception, feeding and movement; no enclosure ownership or species-specific AI branches.</summary>
    public sealed partial class CreatureWorld
    {
        private static class Profiles
        {
            internal static readonly ProfilerMarker RegionSearch = new ProfilerMarker("Mythologicum.CreatureRegionSearch");
            internal static readonly ProfilerMarker Needs = new ProfilerMarker("Mythologicum.CreatureNeeds");
            internal static readonly ProfilerMarker BlockedFence = new ProfilerMarker("Mythologicum.CreatureBlockedFenceSearch");
            internal static readonly ProfilerMarker Route = new ProfilerMarker("Mythologicum.CreatureRouteSearch");
        }
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly ParkBuildingNetwork buildings;
        private readonly GameObject root;
        private readonly Material material;
        private readonly CreatureNavigation navigation;
        private readonly CreatureNavigation climbingNavigation;
        private readonly EnvironmentGrid environment;
        private readonly List<CreatureAgent> agents = new List<CreatureAgent>();
        private readonly Dictionary<Vector2Int, bool> clearance = new Dictionary<Vector2Int, bool>();
        private readonly Dictionary<Vector2Int, HashSet<Vector2Int>> reachableRegions = new Dictionary<Vector2Int, HashSet<Vector2Int>>();
        private readonly Dictionary<Vector2Int, HashSet<Vector2Int>> climbingRegions = new Dictionary<Vector2Int, HashSet<Vector2Int>>();
        private readonly Dictionary<ParkBuildingRecord, float> dispenserTimers = new Dictionary<ParkBuildingRecord, float>();
        private readonly HashSet<ParkBuildingRecord> activeDispensers = new HashSet<ParkBuildingRecord>();
        private readonly List<ParkBuildingRecord> obsoleteDispensers = new List<ParkBuildingRecord>();
        private readonly MaterialPropertyBlock bodyProperties = new MaterialPropertyBlock();
        private readonly Dictionary<CreatureAgent,bool> capturedAnimatorStates = new Dictionary<CreatureAgent,bool>();
        private readonly CreatureDefinition defaultGoat, defaultFish;
        private readonly CreatureSimulationDefinition simulation;
        private readonly CreatureNavigationGeometry movementGeometry;
        private readonly CreatureNavMeshPathfinder movementNavigation;
        private readonly ICreaturePathfinder pathfinder;
        private readonly CreatureAirNavigation airNavigation;
        private readonly CreatureWaterNavigation waterNavigation;
        private int gridRevision = -1, fenceRevision = -1;
        private float time;
        public int PopulationLimit { get; set; }
        internal bool RestoringSave { get; set; }
        public int Population { get { int count = 0; foreach (var agent in agents) if (agent.Alive) count++; return count; } }
        /// <summary>Animals and staff share this quota; visitor admission has its own displayed capacity.</summary>
        public int NonVisitorPopulation { get { int count = 0; foreach (var agent in agents)
            if (agent.Alive && !(agent.ExternallyControlled && UsesVisitorAdmission(agent.Definition))) count++; return count; } }
        private static bool UsesVisitorAdmission(CreatureDefinition definition) => definition != null
            && (definition.tags & CreatureTags.Visitor) != 0 && (definition.tags & CreatureTags.Staff) == 0;
        /// <summary>Player-facing collection size, excluding feeder prey and humans.</summary>
        public int ParkCreatureCount { get { int count = 0; foreach (var agent in agents) if (agent != null && agent.CountsTowardsParkTotal) count++; return count; } }
        public IReadOnlyList<CreatureAgent> Agents => agents;
        public float SimulationTime => time;

        public CreatureWorld(SquareBuildGrid grid, FenceLayout fences, ParkBuildingNetwork buildings,
            Camera camera, Material material, CreatureDefinition[] profiles, EnvironmentGrid environment = null,
            CreatureSimulationDefinition simulationSettings = null, ICreaturePathfinder pathfinder = null)
        {
            this.grid = grid; this.fences = fences; this.buildings = buildings;
            this.material = material;
            this.environment = environment ?? new EnvironmentGrid(grid);
            simulation = simulationSettings != null ? simulationSettings : CreatureSimulationDefinition.Current;
            movementGeometry = new CreatureNavigationGeometry(grid, fences, FlightCrossingAllowed,
                () => flightContainmentRevision?.Invoke() ?? 0, MaximumFlightAltitude, cell => flightCeiling?.Invoke(cell) ?? float.PositiveInfinity);
            movementNavigation = pathfinder == null ? new CreatureNavMeshPathfinder(movementGeometry, simulation) : null;
            airNavigation = new CreatureAirNavigation(grid, this.environment, movementGeometry, cell => flightCeiling?.Invoke(cell) ?? float.PositiveInfinity);
            waterNavigation = new CreatureWaterNavigation(grid, movementGeometry, movementNavigation ?? pathfinder);
            this.pathfinder = pathfinder ?? new CreaturePathfinderRouter(movementNavigation, airNavigation, waterNavigation);
            PopulationLimit = simulation.populationLimit;
            root = new GameObject("Creatures");
#if UNITY_EDITOR
            root.AddComponent<CreatureMotionDebug>().Initialize(this, camera, simulation);
#endif
            navigation = new CreatureNavigation(grid, fences, IsPhysicallyClear);
            climbingNavigation = new CreatureNavigation(grid, fences, IsPhysicallyClear, true);
            foreach (CreatureDefinition profile in profiles)
            {
                if ((profile.tags & CreatureTags.Goat) != 0) defaultGoat = profile;
                if ((profile.tags & CreatureTags.Fish) != 0) defaultFish = profile;
            }
        }

        private bool IsPhysicallyClear(Vector2Int cell)
        {
            if (clearance.TryGetValue(cell, out bool clear)) return clear;
            clear = !Physics.CheckBox(grid.CellCenter(cell) + Vector3.up * 0.65f,
                new Vector3(grid.CellSize * 0.3f, 0.6f, grid.CellSize * 0.3f), Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            clearance[cell] = clear;
            return clear;
        }

        private void RefreshNavigation()
        {
            movementNavigation?.Tick();
            if (movementNavigation == null) movementGeometry.Refresh();
            if (gridRevision == grid.Revision && fenceRevision == fences.Revision) return;
            Physics.SyncTransforms();
            clearance.Clear();
            reachableRegions.Clear();
            climbingRegions.Clear();
            abilityRegions.Clear();
            cliffHabitat.Clear();
            gridRevision = grid.Revision; fenceRevision = fences.Revision;
            // Habitat caches use authored cells; physical movement validates world segments independently.
            foreach (CreatureAgent agent in agents) GroundActor(agent);
        }

        public bool CanSpawn(Vector2Int cell) => CanSpawn(null, cell);
        public bool CanSpawn(CreatureDefinition definition, Vector2Int cell)
            => CanSpawn(definition, cell, false);

        /// <summary>Editor testing ignores population limits but retains habitat and spacing rules.</summary>
        public bool CanSpawnForTesting(CreatureDefinition definition, Vector2Int cell)
            => DeveloperMode.Enabled && definition != null && definition.manuallyPlaceable && CanSpawn(definition, cell, true);

        private bool CanSpawn(CreatureDefinition definition, Vector2Int cell, bool ignorePopulationLimit)
        {
            RefreshNavigation();
            if ((!ignorePopulationLimit && NonVisitorPopulation >= PopulationLimit)
                || (definition == null ? !navigation.IsWalkable(cell) : !CanOccupy(definition, cell))) return false;
            Vector3 point = grid.CellCenter(cell);
            foreach (CreatureAgent other in agents)
                if (other.Alive && HorizontalDistance(other.transform.position, point) < grid.CellSize * simulation.placementSpacingTiles) return false;
            return true;
        }

        public bool IsClear(Vector2Int cell)
        {
            RefreshNavigation();
            return navigation.IsWalkable(cell);
        }

        private bool AquariumProtected(CreatureAgent target)=>target!=null&&target.ExternallyControlled&&!target.Definition.Aquatic.canSwim
            &&(grid.Tunnels.Contains(target.Cell)||target.AttractionHost?.Footprint.Definition.IsAquariumAttraction==true);

        public bool CanSee(CreatureAgent observer, CreatureAgent target, float range)
        {
            if (observer == null || target == null || !observer.Alive || !target.Alive || range < 0f) return false;
            if(target.SafetySheltered || target.PredatorDeterrent && observer.Definition.HuntsPrey) return false;
            if(observer.Definition.HuntsPrey && HighwalkProtected(target))return false;
            range *= weather?.SightMultiplier ?? 1;
            if (observer.CarriedBy != null || target.CarriedBy != null || AquariumProtected(target)) return false;
            if (observer.IsUnderground || target.IsUnderground || IsHiddenInShelter(observer) || IsHiddenInShelter(target)) return false;
            if (IsConcealedPredator(target) && !(target.Definition.Stalking.waitInCover && target.Activity == CreatureActivity.Ambushing
                && HorizontalDistance(observer.transform.position, target.transform.position) <= target.Definition.Stalking.hiddenDetectionRange)) return false;
            if (AquaticAmbushConceals(target,observer.transform.position)) return false;
            RefreshNavigation();
            return (SwimmingEnabled(observer) && waterNavigation.Deep(observer.transform.position)
                    || SwimmingEnabled(target) && waterNavigation.Deep(target.transform.position)
                    ? Vector3.Distance(observer.transform.position, target.transform.position) : HorizontalDistance(observer.transform.position, target.transform.position)) <= range
                && WorldLineClear(InteractionPosition(observer) + Vector3.up * (observer.Definition.bodyScale.y * .5f),
                    InteractionPosition(target) + Vector3.up * (target.Definition.bodyScale.y * .5f),
                    observer.AttractionHost?.Footprint.Definition.kind==BuildingKind.Watchtower?observer.AttractionHost:null);
        }

        /// <summary>Registers a visible, huntable actor whose decisions and movement belong to another controller.</summary>
        public CreatureAgent SpawnExternal(CreatureDefinition definition, Vector2Int cell, GameObject visualPrefab = null)
        {
            bool visitor = UsesVisitorAdmission(definition);
            if (!TrySpawnActor(definition, cell, null, visualPrefab, true, ignorePopulationLimit: visitor)) return null;
            CreatureAgent actor = agents[agents.Count - 1];
            return actor;
        }

        public void RefreshExternal(CreatureAgent actor)
        {
            if (actor != null && actor.ExternallyControlled && registeredActors.Contains(actor))
            {actor.DrivingTransport?.PoseCargo();RefreshVisual(actor);}
        }

        /// <summary>Removes an external actor at departure and safely cancels any outstanding predation references.</summary>
        public void RemoveExternal(CreatureAgent actor)
        {
            if (actor == null || !actor.ExternallyControlled || !registeredActors.Contains(actor)) return;
            RemoveActor(actor);
        }

        internal void SuspendCreature(CreatureAgent actor)
        {
            if (actor.CapturedBy != null)
            {
                ReleaseAerialCargo(actor.CapturedBy);
                if (actor.CapturedBy != null) ReleaseAquaticCapture(actor.CapturedBy);
            }
            ReleaseAerialCargo(actor);
            ReleaseAquaticCapture(actor);
            RemoveActor(actor);
        }

        private void RemoveActor(CreatureAgent actor)
        {
            EndTransport(actor);
            foreach (CreatureAgent carried in agents) if (carried.CarriedBy == actor) CancelCarry(carried);
            ReleaseClaim(actor);
            actor.Alive = false;
            actor.CapturedBy = null;
            foreach (CreatureAgent other in agents)
            {
                if (other.FlightState?.Cargo == actor && actor.Health != null && !actor.Health.Alive)
                { other.FlightState.Cargo = null; other.FlightState.MealReady = true; other.Prey = null; }
                if (other.Prey == actor)
                {
                    if (other.WaterHuntActive) StopAquaticHunt(other);
                    ReleaseClaim(other);
                    if (other.Activity == CreatureActivity.Attacking || other.Activity == CreatureActivity.Feeding)
                    {
                        other.Activity = CreatureActivity.Resting;
                        other.StateTimer = PauseDuration(other);
                    }
                    other.DecisionTimer = 0f;
                }
                if (other.Threat == actor) { other.Threat = null; other.DecisionTimer = 0f; }
                if (other.SocialPartner == actor) other.SocialPartner = null;
                if (other.CapturedBy == actor) other.CapturedBy = null;
            }
            agents.Remove(actor);
            UnregisterPerception(actor);
            actor.GetComponent<Collider>().enabled = false;
            actor.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(actor.gameObject);
        }

        public bool Occupies(BuildingFootprint footprint)
        {
            foreach (CreatureAgent agent in agents)
                if (agent.Alive && (footprint.Contains(agent.Cell)
                    || agent.WaterHuntActive && footprint.Contains(agent.WaterHuntReleaseCell)
                    || footprint.Contains(grid.WorldToCell(agent.transform.position)))) return true;
            return false;
        }

        public bool TrySpawn(CreatureDefinition definition, Vector2Int cell, ParkBuildingRecord dispenser = null,
            GameObject visualPrefab = null, int visualVariant = -1)
            => TrySpawnActor(definition, cell, dispenser, visualPrefab, false, visualVariant: visualVariant);

        /// <summary>Direct developer placement never reserves expedition stock or raises the normal population limit.</summary>
        public bool TrySpawnForTesting(CreatureDefinition definition, Vector2Int cell, int visualVariant = -1)
            => DeveloperMode.Enabled && definition != null && definition.manuallyPlaceable
                && TrySpawnActor(definition, cell, null, null, false, ignorePopulationLimit: true, visualVariant: visualVariant);

        private bool TrySpawnActor(CreatureDefinition definition, Vector2Int cell, ParkBuildingRecord dispenser,
            GameObject visualPrefab, bool externallyControlled, bool carriedSpawn = false, bool ignorePopulationLimit = false,
            int visualVariant = -1)
        {
            if (definition == null || (RestoringSave ? !grid.Contains(cell)
                : carriedSpawn ? !grid.Contains(cell) || NonVisitorPopulation >= PopulationLimit : !CanSpawn(definition, cell, ignorePopulationLimit))) return false;
            var go = new GameObject(Loc.InternalName(definition.displayName));
            go.name = Loc.InternalName(definition.displayName);
            go.transform.SetParent(root.transform);
            var collider = go.AddComponent<CapsuleCollider>();
            collider.isTrigger = true; collider.radius = Mathf.Max(definition.bodyScale.x, definition.bodyScale.z) * 0.5f;
            collider.height = Mathf.Max(definition.bodyScale.y * 2f, collider.radius * 2f);
            int count = definition.VisualVariantCount;
            if (visualVariant < 0 && count > 1) visualVariant = UnityEngine.Random.Range(0, count);
            if (visualVariant < 0 || visualVariant >= count || visualPrefab != null) visualVariant = 0;
            GameObject model = visualPrefab != null ? visualPrefab : definition.VisualFor(visualVariant);
            GameObject body = CreateVisual(go.transform, definition, model, out MeshRenderer renderer);
            CreatureAgent agent = go.AddComponent<CreatureAgent>();
            agent.Body = body.transform; agent.BodyRenderer = renderer;
            agent.HasVisualModel = model != null;
            agent.VisualVariant = visualVariant;
            if (definition.Aquatic.waterOnly && body.TryGetComponent(out SkinnedMeshRenderer swimmer)
                && swimmer.sharedMesh != null && swimmer.sharedMesh.GetBlendShapeIndex("SwimSin") == 0
                && swimmer.sharedMesh.GetBlendShapeIndex("SwimCos") == 1) agent.SwimRenderer = swimmer;
            agent.BodyAnimator = body.GetComponentInChildren<Animator>();
            if (agent.BodyAnimator != null) agent.BodyAnimator.applyRootMotion = false;
            agent.Definition = definition; agent.Vitals = new CreatureVitals(definition.StartingHunger,
                definition.Thirst.needsWater ? definition.Thirst.initialThirst : 0);
            agent.Energy = new CreatureEnergy(definition.initialEnergy);
            agent.Wellbeing = new CreatureWellbeing(definition.Behaviour.initialHappiness);
            agent.Health = new CreatureHealth(definition.maximumHealth);
            agent.ExternallyControlled = externallyControlled;
            agent.SetPersonality(!externallyControlled && !RestoringSave && definition.individualPersonalities
                && (definition.tags & CreatureTags.Fish) == 0 ? definition.PersonalityRules.Choose(UnityEngine.Random.value) : null);
            agent.Cell = cell; agent.SourceDispenser = dispenser;
            agent.Activity = CreatureActivity.Resting;
            agent.StateTimer = PauseDuration(agent);
            agent.DecisionTimer = UnityEngine.Random.Range(0f, definition.decisionInterval);
            go.transform.position = GroundPosition(agent, cell);
            agents.Add(agent);
            RegisterPerception(agent);
            // Inspection must work even when placement happens while paused. People
            // use their own needs system; restore refreshes all creatures together.
            if (!externallyControlled && !RestoringSave && !carriedSpawn) UpdateWellbeing(agent, 0f);
            return true;
        }

        public GameObject CreateVisual(Transform parent, CreatureDefinition definition, GameObject model, out MeshRenderer renderer)
        {
            GameObject body;
            renderer = null;
            if (model == null && CreaturePlaceholderVisual.TryCreate(parent, definition, material, out body, out renderer)) return body;

            if (model != null)
            {
                body = UnityEngine.Object.Instantiate(model, parent, false);
                body.transform.localScale = definition.visualScale;
                body.transform.localPosition = Vector3.down * definition.bodyScale.y;
                foreach (Collider visualCollider in body.GetComponentsInChildren<Collider>())
                    visualCollider.enabled = false;
            }
            else
            {
                body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Animated placeholder"; body.transform.SetParent(parent, false);
                body.transform.localScale = definition.bodyScale;
                body.GetComponent<Collider>().enabled = false;
                renderer = body.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", definition.color); properties.SetColor("_Color", definition.color);
                renderer.SetPropertyBlock(properties);
            }
            return body;
        }

        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            float dt = Mathf.Max(0f, deltaTime);
            time += dt;
            RefreshInteractions();
            foragePlants?.TickPlantFood(dt);
            TickPredatorIntents();
            RefreshNavigation();
            TickDispensers(dt);
            RefreshSpeakers();
            RefreshFlightNests();
            crowd.Rebuild(agents);
            // Consumption marks prey dead immediately; cleanup happens after this stable iteration.
            foreach (CreatureAgent agent in agents)
            {
                agent.Motion.ShorelineBlendRemaining = Mathf.Max(0, agent.Motion.ShorelineBlendRemaining - dt);
                if (agent.Motion.ShorelineBlendRemaining <= 0) agent.Motion.ShorelineVisualOffset = Vector3.zero;
                TickFlightMotion(agent, dt);
                ContinueNavigationRecovery(agent);
                agent.Motion.VisualImpactRemaining = Mathf.Max(0, agent.Motion.VisualImpactRemaining - dt);
                if (!agent.Alive || agent.IsSedated || agent.CarriedBy != null || agent.CapturedBy != null)
                { agent.Motion.CrowdRecovery.Reset(); agent.Motion.Velocity = Vector3.zero; agent.Motion.RequestedSpeed = 0; }
                if (!agent.Alive)
                { agent.CorpseTimer -= dt; RefreshVisual(agent); continue; }
                if (!agent.ExternallyControlled && !TickAquaticSurvival(agent,dt)) continue;
                TickSwimmingNeeds(agent, dt);
                if (!agent.Definition.needsFood && agent.Vitals.Hunger != 0f)
                    agent.Vitals.Restore(0f, agent.Vitals.Fear);
                if (!agent.ExternallyControlled)
                { agent.Vitals.TickThirst(dt * (weather?.ThirstMultiplier ?? 1), agent.Definition.Thirst); TickAquaticHydration(agent, dt); }
                if (TickStaffControl(agent, dt))
                {
                    if (!agent.ExternallyControlled) UpdateWellbeing(agent, dt);
                    continue;
                }
                if (agent.CapturedBy != null && agent.CapturedBy.Alive)
                {
                    agent.Vitals.Tick(dt, agent.Definition.HungerRate, agent.FearGain,
                        agent.FearRecovery, true);
                    agent.Energy.Tick(dt, agent.Definition.energyDrainPerSecond * (weather?.ExhaustionMultiplier ?? 1), agent.Definition.strenuousEnergyMultiplier,
                        false, agent.Definition.sleepRecoveryPerSecond);
                    if (!agent.ExternallyControlled) UpdateWellbeing(agent, dt);
                    RefreshVisual(agent); continue;
                }
                if (agent.ExternallyControlled) { RefreshVisual(agent); continue; }
                HearSpeakers(agent);
                agent.StateTimer -= dt;
                if (agent.Activity != CreatureActivity.Sleeping) agent.Exploration.Tick(dt);
                agent.DecisionTimer -= dt;
                agent.WanderTimer -= dt;
                bool traversing = TickPounce(agent, dt) || TickHuntingPerch(agent, dt) || TickAquaticHunt(agent, dt) || TickTraversal(agent, dt);
                if (traversing && agent.Activity != CreatureActivity.DraggingPrey && agent.Activity != CreatureActivity.Pouncing)
                { agent.Motion.Velocity = Vector3.zero; agent.Motion.RequestedSpeed = 0; }
                if (!traversing && agent.Motion.ImpactRemaining <= 0 && agent.DecisionTimer <= 0f)
                {
                    agent.DecisionTimer = agent.Definition.decisionInterval;
                    Think(agent);
                }
                CreatureDefinition definition = agent.Definition;
                agent.Vitals.Tick(dt, definition.HungerRate, agent.NoiseFearRate>0?agent.NoiseFearRate:agent.FearGain,
                    agent.FearRecovery * (IsShelterProtected(agent) ? definition.Shelter.fearRecoveryMultiplier : 1),
                    agent.NoiseFearRate>0 || agent.Threat != null && agent.Threat.Alive && !IsShelterProtected(agent));
                bool sleeping = agent.Activity == CreatureActivity.Sleeping
                    && HasSleepSite(agent);
                float energyMultiplier = agent.Activity == CreatureActivity.Socializing ? definition.socializingEnergyMultiplier
                    : agent.Activity == CreatureActivity.Hunting || agent.Activity == CreatureActivity.Fleeing
                        || agent.Activity == CreatureActivity.Attacking || agent.Activity == CreatureActivity.DraggingPrey
                        || agent.Activity == CreatureActivity.DrowningPrey || agent.Activity == CreatureActivity.ClimbingFence
                        || agent.Activity == CreatureActivity.ClimbingTree || agent.Activity == CreatureActivity.FailedClimb
                        || agent.Activity == CreatureActivity.FailedFlight
                        || agent.Activity == CreatureActivity.FailedPhase
                        || agent.Activity == CreatureActivity.Pouncing
                        || BurrowTraversal(agent.Activity)
                        || agent.Activity == CreatureActivity.AttackingFence || agent.Activity == CreatureActivity.PhasingFence
                        ? definition.strenuousEnergyMultiplier : 1f;
                if (FlightEnabled(agent) && agent.IsAirborne)
                    energyMultiplier = Mathf.Max(energyMultiplier, agent.Motion.Velocity.y > .1f ? definition.Flight.climbingEnergyMultiplier : definition.Flight.flightEnergyMultiplier);
                agent.Energy.Tick(dt, definition.energyDrainPerSecond * (weather?.ExhaustionMultiplier ?? 1), energyMultiplier, sleeping, definition.sleepRecoveryPerSecond);
                if (!traversing) { Move(agent, dt); Feed(agent, dt); TickDrinking(agent, dt); }
                UpdateWellbeing(agent, dt);
                TickEscape(agent, dt);
                CheckNavigationProgress(agent);
                RefreshVisual(agent);
            }
            for (int i = agents.Count - 1; i >= 0; i--)
                if (!agents[i].Alive && agents[i].CorpseTimer <= 0f)
                {
                    CreatureAgent dead = agents[i]; agents.RemoveAt(i);
                    UnregisterPerception(dead);
                    capturedAnimatorStates.Remove(dead);
                    UnityEngine.Object.Destroy(dead.gameObject);
                }
        }

        private void Think(CreatureAgent agent)
        {
            CreatureDefinition definition = agent.Definition;
            if (TrySeekDryLand(agent)) return;
            if (agent.SwimmingState?.Surfacing == true) return;
            agent.Threat = ClosestVisible(agent, definition.fearedTags);
            if (agent.Threat != null) { agent.LastDanger = agent.Threat.transform.position; agent.HasDanger = true; }
            bool stillUnsafe = agent.HasDanger && HorizontalDistance(agent.transform.position, agent.LastDanger) < definition.fleeSafeDistance;
            if (agent.NoiseFearRate>0 || agent.Threat != null || (stillUnsafe && agent.Vitals.Fear > 0f && agent.Vitals.Fear >= definition.fleeThreshold))
            {
                if (agent.Motion.Recovering) FinishSegment(agent);
                ReleaseClaim(agent);
                if (TrySeekFearShelter(agent)) return;
                if (Mathf.Abs(agent.Elevation) > 0.01f) { BeginTreeTraversal(agent, false); return; }
                agent.SleepTree = null;
                agent.Activity = CreatureActivity.Fleeing; agent.GrazeTimer = 0f;
                Flee(agent);
                return;
            }
            if (agent.Activity == CreatureActivity.Attacking || agent.Activity == CreatureActivity.Feeding) return;
            if (agent.Motion.Recovering) return;
            if (agent.FlightState != null && (agent.FlightState.HuntPhase != AerialHuntPhase.None || agent.FlightState.BuildingNest.HasValue)) return;
            if (agent.Activity == CreatureActivity.Scaring && TickScare(agent)) return;
            if ((agent.Vitals.Thirst >= definition.Thirst.criticalThirst || HasWaterJourney(agent)) && TrySeekWater(agent)) return;
            if (agent.Energy.Energy <= definition.sleepThreshold) agent.WantsSleep = true;
            if (agent.Activity == CreatureActivity.Sleeping || agent.WantsSleep)
            {
                // A failed shelter search must not indefinitely suppress eating, drinking or escape.
                // Finish real sleep/traversal; an awake starving animal can secure food first.
                if (agent.Activity != CreatureActivity.Sleeping && !agent.InBurrow && Mathf.Abs(agent.Elevation) <= .01f
                    && agent.Vitals.Hunger >= definition.Behaviour.urgentHunger && TrySeekFood(agent)) return;
                if (TrySleepForNeeds(agent)) return;
            }
            if (TrySeekWater(agent)) return;
            if (agent.EscapeIntent && Escape(agent)) return;
            if (agent.Activity == CreatureActivity.Fleeing)
            { FinishSegment(agent); agent.Activity = CreatureActivity.Resting; agent.StateTimer = PauseDuration(agent); }
            if (!stillUnsafe || agent.Vitals.Fear < definition.fleeThreshold) agent.HasDanger = false;
            if (agent.Activity == CreatureActivity.Socializing) {
                if (ContinueSocializing(agent)) return;
                EndSocializing(agent);
            }
            if (TrySeekFood(agent)) return;
            if (!definition.needsFood || agent.Vitals.Hunger < definition.huntThreshold) ReleaseClaim(agent);
            agent.GrazeTimer = 0f;
            if (agent.MovementWaypointCount > 0) { agent.Activity = CreatureActivity.Wandering; return; }
            if (agent.Activity != CreatureActivity.Resting)
            { agent.Activity = CreatureActivity.Resting; agent.StateTimer = PauseDuration(agent); }
            if (agent.StateTimer > 0f) return;
            if (definition.minimumCompanions > 0 && TryBeginSocializing(agent)) return;
            if (TryPreferWater(agent)) return;
            if (TryCliffRest(agent) || TryWanderWorld(agent, false))
                agent.Activity = CreatureActivity.Wandering;
            else agent.StateTimer = PauseDuration(agent);
        }

        private float PauseDuration(CreatureAgent agent) => UnityEngine.Random.Range(agent.Definition.pauseMinSeconds,
            Mathf.Max(agent.Definition.pauseMinSeconds, agent.Definition.pauseMaxSeconds))
            * Mathf.Lerp(1f, agent.Definition.Behaviour.agitatedPauseMultiplier, agent.Wellbeing.Agitation);

        private void TickEscape(CreatureAgent agent, float dt)
        {
            agent.EscapeCheckTimer -= dt;
            if (agent.EscapeCheckTimer <= 0f)
            {
                agent.EscapeCheckTimer = agent.Definition.Behaviour.crowdingCheckSeconds;
                var ground = StrictRegion(agent);
                float required = 0f;
                foreach (CreatureAgent other in agents)
                    if (other.Alive && !other.ExternallyControlled && ground.Contains(other.Cell))
                        required += Mathf.Max(0f, other.Definition.minimumSpace);
                agent.Crowding = CreatureEscape.Overcrowding(ground.Count * grid.CellSize * grid.CellSize, required);
            }
            CreatureDefinition data = agent.Definition;
            agent.EscapeChancePerMinute = CreatureEscape.Chance(agent.Vitals.Hunger, agent.Wellbeing.Agitation,
                agent.Crowding, data.randomEscapeChance * agent.EscapePressure, data.hungryEscapeChance * agent.EscapePressure,
                data.agitatedEscapeChance * agent.EscapePressure, data.crowdedEscapeChance * agent.EscapePressure,
                data.Behaviour.escapeHungerStart, data.Behaviour.maximumEscapeChance);
            if (agent.EscapeIntent || time < agent.EscapeAfter || agent.Elevation > .01f
                || agent.Activity == CreatureActivity.Sleeping
                || agent.Activity == CreatureActivity.SeekingSleep && SleepAttemptHasProgress(agent)
                || agent.Activity == CreatureActivity.ClimbingTree || agent.Activity == CreatureActivity.DescendingTree
                || agent.Activity == CreatureActivity.ClimbingFence || agent.Activity == CreatureActivity.FailedClimb
                || agent.Activity == CreatureActivity.FailedFlight
                || agent.Activity == CreatureActivity.FailedPhase
                || BurrowTraversal(agent.Activity)
                || agent.Activity == CreatureActivity.AttackingFence || agent.Activity == CreatureActivity.PhasingFence
                || agent.Activity == CreatureActivity.EnteringGrave || agent.Activity == CreatureActivity.LeavingGrave
                || agent.Activity == CreatureActivity.Scaring
                || agent.Activity == CreatureActivity.Attacking || agent.Activity == CreatureActivity.Feeding
                || agent.Activity == CreatureActivity.DraggingPrey || agent.Activity == CreatureActivity.DrowningPrey
                || agent.Activity == CreatureActivity.Fleeing) return;
            if (UnityEngine.Random.value >= CreatureEscape.Probability(agent.EscapeChancePerMinute, dt)) return;
            agent.EscapeIntent = true; agent.EscapeUntil = time + data.Behaviour.escapeAttemptSeconds;
            agent.EscapeGoal = null; agent.EscapeBarrier = null;
            agent.EscapeStatus = "creature.escape.seeking_a_way_out"; agent.DecisionTimer = 0f;
        }

        private void EndEscape(CreatureAgent agent, string reason)
        {
            agent.EscapeIntent = false; agent.EscapeGoal = null; agent.EscapeBarrier = null;
            agent.AttemptFence = null; agent.AttackedFence = null;
            agent.EscapeAfter = time + Mathf.Max(1f, agent.Definition.escapeRetrySeconds);
            agent.AttemptAfter = Mathf.Max(agent.AttemptAfter, agent.EscapeAfter);
            agent.EscapeStatus = reason; FinishSegment(agent);
        }

        private bool Escape(CreatureAgent agent)
        {
            ReleaseClaim(agent);
            if (time >= agent.EscapeUntil)
            { EndEscape(agent, "creature.escape.attempt_ended_resting_before_retry"); return false; }
            if (agent.EscapeGoal.HasValue)
            {
                if (agent.Cell == agent.EscapeGoal.Value && agent.MovementWaypointCount == 0)
                {
                    FenceEdge? barrier = agent.EscapeBarrier;
                    if (barrier.HasValue && fences.HasFence(barrier.Value))
                    {
                        FenceEdge edge = barrier.Value;
                        Vector2Int far = agent.Cell == edge.CellA ? edge.CellB : edge.CellA;
                        BeginBarrierAttempt(agent, edge, far); return true;
                    }
                    EndEscape(agent, "creature.escape.reached_new_ground");
                    return false;
                }
                if (SetGoal(agent, agent.EscapeGoal.Value))
                { agent.Activity = CreatureActivity.Escaping; return true; }
                EndEscape(agent, "creature.escape.escape_route_blocked"); return false;
            }
            var ground = StrictRegion(agent);
            Vector2Int? goal = null; FenceEdge? obstruction = null;
            float best = float.MaxValue;
            // Explore physical barriers, independent of enclosure identity. Goats cannot acquire climbing abilities.
            foreach (FenceEdge edge in fences.Edges)
            {
                bool a = ground.Contains(edge.CellA), b = ground.Contains(edge.CellB);
                if (a == b) continue;
                Vector2Int near = a ? edge.CellA : edge.CellB, far = a ? edge.CellB : edge.CellA;
                if (!StrictNavigation(agent).IsWalkable(far)) continue;
                bool cross = Navigation(agent).CanCross(near, far);
                float distance = ConstructionRouteGraph.CellDistance(agent.Cell, near) + (cross ? 0f : grid.Width * grid.Depth);
                if (distance >= best) continue;
                best = distance; goal = cross ? far : near; obstruction = edge;
            }
            if (!goal.HasValue)
            {
                // With a gap or no fence, seek room away from the current group using ordinary ground travel.
                int distance = 0;
                foreach (Vector2Int cell in StrictNavigation(agent).Reachable(agent.Cell, agent.Definition.Behaviour.escapeSearchSteps))
                {
                    int candidate = ConstructionRouteGraph.CellDistance(agent.Cell, cell);
                    if (candidate > distance) { distance = candidate; goal = cell; }
                }
            }
            if (!goal.HasValue || !SetGoal(agent, goal.Value))
            { EndEscape(agent, "creature.escape.no_usable_escape_route"); return false; }
            agent.EscapeGoal = goal; agent.EscapeBarrier = obstruction;
            agent.Activity = CreatureActivity.Escaping; return true;
        }

        private void FinishSegment(CreatureAgent agent)
        {
            // A world-space actor can stop exactly where it is. Finishing an
            // entire NavMesh corridor corner could carry it many metres past a cancelled intention.
            agent.ClearMovementPath();
            agent.Goal = null;
        }

        private bool CanClimbForNeeds(CreatureAgent agent) => agent.Definition.canClimbWoodenFences
            && time >= agent.AttemptAfter
            && (agent.EscapeIntent || agent.Exploration.WillClimb(agent.Definition.settlingSeconds, agent.Vitals.Hunger,
                agent.Energy.Energy, agent.Activity == CreatureActivity.Fleeing,
                agent.Definition.Behaviour.urgentHunger, agent.Definition.Behaviour.urgentEnergy));
        private CreatureNavigation Navigation(CreatureAgent agent) => AbilityNavigation(agent);

        private static FenceEdge CrossingEdge(Vector2Int from, Vector2Int to) => from.x != to.x
            ? new FenceEdge(new Vector2Int(Math.Max(from.x, to.x), from.y), false)
            : new FenceEdge(new Vector2Int(from.x, Math.Max(from.y, to.y)), true);

        private void SeekSleep(CreatureAgent agent)
        {
            if (agent.Definition.Shelter.mode == CreatureShelterMode.StonePerch) { SeekStonePerch(agent); return; }
            if (SeekFlightRest(agent)) return;
            if (TryLandBeforeSleep(agent)) return;
            if (agent.Definition.shelter != null && agent.Definition.shelter.mode != CreatureShelterMode.Legacy)
            { SeekShelterSleep(agent); return; }
            // Preserve the original fallback for older, flag-based profiles.
            ReleaseClaim(agent);
            if (agent.Definition.requiresBurrowForSleep) { SeekBurrowSleep(agent); return; }
            if (agent.Activity == CreatureActivity.Sleeping)
            {
                if (agent.Energy.Energy >= agent.Definition.wakeThreshold)
                {
                    agent.WantsSleep = false;
                    if (Mathf.Abs(agent.Elevation) > 0.01f) BeginTreeTraversal(agent, false);
                    else { agent.SleepTree = null; agent.Activity = CreatureActivity.Resting; agent.StateTimer = PauseDuration(agent); }
                }
                else if (!HasSleepSite(agent))
                    BeginTreeTraversal(agent, false);
                return;
            }
            if (TrySeekShadeSleep(agent)) return;
            if (!agent.Definition.requiresTreeForSleep && !agent.Definition.requiresGravestoneForSleep)
            {
                FinishSegment(agent);
                agent.Activity = agent.MovementWaypointCount > 0 ? CreatureActivity.SeekingSleep : CreatureActivity.Sleeping;
                return;
            }

            HashSet<Vector2Int> accessible = AbilityRegion(agent);
            HashSet<Vector2Int> local = ReachableRegion(agent.Cell);
            Vector2Int? tree = null;
            float closest = float.MaxValue;
            foreach (Vector2Int cell in accessible)
            {
                if (SleepSitesAt(agent, cell) == 0) continue;
                bool reserved = false;
                foreach (CreatureAgent other in agents)
                    if (other != agent && other.Alive && other.SleepTree == cell) { reserved = true; break; }
                if (reserved) continue;
                float distance = ConstructionRouteGraph.CellDistance(agent.Cell, cell) + (local.Contains(cell) ? 0f : grid.Width * grid.Depth);
                if (distance < closest) { closest = distance; tree = cell; }
            }
            if (!tree.HasValue)
            {
                agent.SleepTree = null; FinishSegment(agent);
                agent.Activity = CreatureActivity.SeekingSleep;
                return; // Missing a suitable sleep site never restores energy.
            }
            agent.SleepTree = tree;
            agent.Activity = CreatureActivity.SeekingSleep;
            if (AtResource(agent,tree.Value) && agent.MovementWaypointCount == 0) BeginTreeTraversal(agent, true);
            else SetGoal(agent, tree.Value);
        }

        private void BeginTreeTraversal(CreatureAgent agent, bool upward)
        {
            if (upward && TryLandForTreeTraversal(agent)) return;
            agent.ClearMovementPath(); agent.Goal = null;
            agent.Activity = agent.Definition.Shelter.mode == CreatureShelterMode.Gravestone
                ? (upward ? CreatureActivity.EnteringGrave : CreatureActivity.LeavingGrave)
                : (upward ? CreatureActivity.ClimbingTree : CreatureActivity.DescendingTree);
            agent.TraversalStartElevation = agent.Elevation;
            agent.TraversalDuration = Mathf.Max(0.1f, agent.Definition.treeClimbSeconds);
            agent.StateTimer = agent.TraversalDuration;
            if (upward) agent.Energy.Spend(agent.Definition.climbEnergyCost);
        }

        private void BeginFenceClimb(CreatureAgent agent, Vector2Int next)
        {
            agent.TraversalFrom = agent.Cell; agent.TraversalTo = next;
            agent.Activity = CreatureActivity.ClimbingFence;
            agent.TraversalDuration = Mathf.Max(0.1f, agent.Definition.fenceClimbSeconds);
            agent.StateTimer = agent.TraversalDuration;
            agent.Energy.Spend(agent.Definition.climbEnergyCost);
            BeginPassageFacing(agent);
        }

        private void BeginFailedClimb(CreatureAgent agent)
        {
            bool phase = CanPhase(agent);
            agent.ClearMovementPath(); agent.Goal = null;
            agent.Activity = phase ? CreatureActivity.FailedPhase : CreatureActivity.FailedClimb;
            agent.TraversalDuration = Mathf.Max(0.1f, agent.Definition.failedClimbSeconds);
            agent.StateTimer = agent.TraversalDuration;
            agent.AttemptAfter = time + agent.TraversalDuration + agent.Definition.climbRetrySeconds;
            agent.Energy.Spend(agent.Definition.climbEnergyCost);
            if (agent.AttemptFence.HasValue)
            {
                Vector3 direction = fences.Center(agent.AttemptFence.Value) - agent.transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0f) agent.transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        private bool TickTraversal(CreatureAgent agent, float dt)
        {
            if (agent.Motion.ActivePassage?.IsCliff == true) return TickCliffTraversal(agent, dt);
            if (TrySlideFromCliff(agent)) return true;
            if (TickSpecialTraversal(agent)) return true;
            CreatureActivity activity = agent.Activity;
            if (activity != CreatureActivity.ClimbingTree && activity != CreatureActivity.DescendingTree
                && activity != CreatureActivity.ClimbingFence && activity != CreatureActivity.FailedClimb
                && activity != CreatureActivity.FailedFlight
                && activity != CreatureActivity.FailedPhase) return false;
            float progress = 1f - Mathf.Clamp01(agent.StateTimer / Mathf.Max(0.1f, agent.TraversalDuration));
            if (activity == CreatureActivity.ClimbingTree || activity == CreatureActivity.DescendingTree)
            {
                if (activity == CreatureActivity.ClimbingTree
                    && (!agent.SleepTree.HasValue || environment.TreesAt(agent.SleepTree.Value) == 0))
                { BeginTreeTraversal(agent, false); return true; }
                agent.Elevation = Mathf.Lerp(agent.TraversalStartElevation,
                    activity == CreatureActivity.ClimbingTree ? agent.Definition.Shelter.treeHeight : 0f, Mathf.SmoothStep(0f, 1f, progress));
                agent.transform.position = ProjectAquaticPosition(agent, agent.transform.position) + Vector3.up * agent.Elevation;
                if (agent.StateTimer <= 0f)
                {
                    agent.Activity = activity == CreatureActivity.ClimbingTree ? CreatureActivity.Sleeping : CreatureActivity.Resting;
                    if (activity == CreatureActivity.DescendingTree) agent.SleepTree = null;
                    agent.StateTimer = PauseDuration(agent); agent.DecisionTimer = 0f;
                }
                return true;
            }
            if (activity == CreatureActivity.ClimbingFence)
            {
                FenceEdge edge = CrossingEdge(agent.TraversalFrom, agent.TraversalTo);
                // Upgrading a fence during a crossing must not let the animal slip through the spikes.
                if ((fences.HasFence(edge) && !fences.CanClimb(edge)) || !Navigation(agent).IsWalkable(agent.TraversalTo))
                {
                    agent.transform.position = PassageStart(agent);
                    agent.AttemptFence = edge; BeginFailedClimb(agent); return true;
                }
                BlendPassageFacing(agent, progress);
                float eased = Mathf.SmoothStep(0, 1, progress);
                float height = FenceConstruction.HeightFor(fences.KindAt(edge)) + agent.Definition.Locomotion.fenceClimbClearance;
                agent.transform.position = Vector3.Lerp(PassageStart(agent), PassageEnd(agent), eased)
                    + Vector3.up * (Mathf.Sin(eased * Mathf.PI) * height);
                if(grid.Terrain!=null)agent.transform.position=grid.ProjectToGround(agent.transform.position,
                    agent.Definition.bodyScale.y+Mathf.Sin(eased*Mathf.PI)*height);
                if (agent.StateTimer <= 0f)
                {
                    CompleteWorldPassage(agent);
                    agent.Activity = agent.WantsSleep ? CreatureActivity.SeekingSleep
                        : agent.Prey != null && agent.Prey.Alive ? CreatureActivity.Hunting : CreatureActivity.Wandering;
                    agent.DecisionTimer = 0f;
                    if (agent.EscapeIntent) EndEscape(agent, "creature.escape.reached_new_ground");
                }
                return true;
            }
            // A rejected attempt is visual only: logical position stays on the safe side of the fence.
            if (agent.StateTimer <= 0f)
            {
                if (agent.AttemptFence.HasValue && fences.HasFence(agent.AttemptFence.Value) && CanAttackFences(agent))
                    BeginFenceAttack(agent, agent.AttemptFence.Value);
                else FinishFenceAttempt(agent, "creature.escape.blocked_by_a_fence");
            }
            return true;
        }

        private bool TryBlockedFence(CreatureAgent agent, List<CreatureAgent> candidates)
        {
            if ((!CanClimbForNeeds(agent) && !CanAttackFences(agent) && !CanPhase(agent) && !CanBurrow(agent) && !CanAttemptFlightEscape(agent)) || candidates.Count == 0 || time < agent.AttemptAfter) return false;
            using var profile = Profiles.BlockedFence.Auto();
            HashSet<Vector2Int> region = AbilityRegion(agent);
            FenceEdge? best = null;
            Vector2Int approach = agent.Cell;
            float score = float.MaxValue;
            foreach (FenceEdge edge in fences.Edges)
            {
                if (Navigation(agent).CanCross(edge.CellA, edge.CellB)) continue;
                bool a = region.Contains(edge.CellA), b = region.Contains(edge.CellB);
                if (a == b) continue;
                Vector2Int near = a ? edge.CellA : edge.CellB, far = a ? edge.CellB : edge.CellA;
                if (!climbingNavigation.IsWalkable(far)) continue;
                // Adjacent segments often share the same far-side region. Reuse
                // its connectivity instead of flooding the whole map per edge.
                HashSet<Vector2Int> beyond = AbilityRegion(agent, far);
                foreach (CreatureAgent candidate in candidates)
                {
                    if (candidate.CapturedBy != null || !beyond.Contains(candidate.Cell)) continue;
                    float distance = ConstructionRouteGraph.CellDistance(agent.Cell, near)
                        + ConstructionRouteGraph.CellDistance(far, candidate.Cell);
                    if (distance < score) { score = distance; best = edge; approach = near; }
                }
            }
            if (!best.HasValue || !SetGoal(agent, approach)) return false;
            agent.AttemptFence = best;
            agent.Activity = CreatureActivity.Searching;
            if (agent.MovementWaypointCount == 0)
            {
                Vector2Int far = agent.Cell == best.Value.CellA ? best.Value.CellB : best.Value.CellA;
                BeginBarrierAttempt(agent, best.Value, far);
            }
            return true;
        }

        private bool Hunt(CreatureAgent agent)
        {
            if (UsesAquaticHunt(agent) && agent.Definition.Aquatic.ambushFromWater) return HuntAquatic(agent);
            if (TryLurePrey(agent)) return true;
            if (agent.Definition.Stalking.enabled) return HuntStalking(agent);
            return HuntDirect(agent);
        }

        private bool HuntDirect(CreatureAgent agent)
        {
            if (UsesAquaticHunt(agent)) return HuntAquatic(agent);
            CreatureAgent prey = agent.Prey;
            if (prey != null && prey.CarriedBy != null) { ReleaseClaim(agent); prey = null; }
            if (prey != null && prey.Alive && (prey.CapturedBy == null || prey.CapturedBy == agent))
            {
                bool visible = CanSee(agent, prey, agent.Definition.visionRange);
                if (visible) { agent.PreyLastSeen = time; agent.LastSeenPreyCell = PursuitCell(prey); agent.LastSeenPreyPosition = PursuitPosition(prey); }
                if (time - agent.PreyLastSeen <= agent.Definition.preyMemorySeconds && agent.LastSeenPreyCell.HasValue
                    && SetGoal(agent, agent.LastSeenPreyPosition ?? grid.CellCenter(agent.LastSeenPreyCell.Value)))
                { agent.Activity = visible ? CreatureActivity.Hunting : CreatureActivity.Searching; return true; }
            }
            if (agent.Prey != null) FinishSegment(agent);
            ReleaseClaim(agent);
            var candidates = Visible(agent, agent.Definition.EdiblePreyTags, agent.Definition.visionRange);
            HashSet<Vector2Int> local = ReachableRegion(agent.Cell);
            candidates.Sort((a, b) =>
            {
                int preference = local.Contains(b.Cell).CompareTo(local.Contains(a.Cell));
                return preference != 0 ? preference : (a.transform.position - agent.transform.position).sqrMagnitude
                    .CompareTo((b.transform.position - agent.transform.position).sqrMagnitude);
            });
            foreach (CreatureAgent candidate in candidates)
                if (candidate.CapturedBy == null && SetGoal(agent, PursuitPosition(candidate)))
                {
                    agent.AttemptFence = null;
                    agent.Prey = candidate; agent.PreyLastSeen = time; agent.LastSeenPreyCell = PursuitCell(candidate); agent.LastSeenPreyPosition = PursuitPosition(candidate);
                    agent.Activity = CreatureActivity.Hunting; return true;
                }
            return TryBlockedFence(agent, candidates);
        }

        private Vector2Int PursuitCell(CreatureAgent prey) => grid.WorldToCell(PursuitPosition(prey));

        private void ReleaseClaim(CreatureAgent agent)
        {
            ReleaseAerialCargo(agent);
            ClearStalking(agent); CancelLureFor(agent);
            ReleaseAquaticCapture(agent);
            if (agent.Prey != null && agent.Prey.CapturedBy == agent) agent.Prey.CapturedBy = null;
            agent.Prey = null; agent.LastSeenPreyCell = null; agent.LastSeenPreyPosition = null;
        }

        public void RefreshWellbeing()
        {
            RefreshNavigation();
            foreach (var agent in agents)
                if (agent.Alive && !agent.ExternallyControlled)
                { agent.NeedsTimer = 0f; UpdateWellbeing(agent, 0f); }
        }

        private void UpdateWellbeing(CreatureAgent agent, float dt)
        {
            CreatureDefinition definition = agent.Definition;
            agent.NeedsTimer -= dt;
            if (agent.NeedsTimer <= 0f)
            {
                using var profile = Profiles.Needs.Auto();
                agent.NeedsTimer = NextHabitatCheck(agent);
                HashSet<Vector2Int> accessible = StrictRegion(agent);
                agent.AccessibleArea = accessible.Count * grid.CellSize * grid.CellSize;
                int trees = 0, graves = 0, ground = 0;
                Array.Clear(agent.NearbyBiomeFractions, 0, agent.NearbyBiomeFractions.Length);
                TryLocalSampleBounds(grid, agent.transform.position, definition.environmentRadius, out var minimum, out var maximum);
                for (int z = minimum.y; z <= maximum.y; z++)
                for (int x = minimum.x; x <= maximum.x; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (accessible.Contains(cell) && HorizontalDistance(grid.CellCenter(cell), agent.transform.position) <= definition.environmentRadius)
                    {
                        trees += environment.TreesAt(cell);
                        graves += environment.GravestonesAt(cell);
                        if (grid.ContentAt(cell) == BuildCellContent.Empty)
                        { agent.NearbyBiomeFractions[(int)grid.Habitat.BiomeAt(cell)]++; ground++; }
                    }
                }
                if (ground > 0) for (int i = 0; i < agent.NearbyBiomeFractions.Length; i++) agent.NearbyBiomeFractions[i] /= ground;
                agent.NearbyTrees = trees;
                agent.NearbyGravestones = graves;
                agent.BiomeSatisfaction = definition.Habitat.Evaluate(agent.NearbyBiomeFractions);
                agent.ShelterSatisfaction = ShelterSatisfaction(agent);
                agent.WaterSatisfaction = WaterSatisfaction(agent);
                if (definition.minimumOpenGroundFraction > 0f) agent.NearbyOpenGroundFraction = MeasureOpenGround(agent, accessible);
                int companions = 0;
                foreach (CreatureAgent other in speciesActors[definition])
                    if (other != agent && other.Alive && other.Definition == definition && accessible.Contains(other.Cell)
                        && HorizontalDistance(other.transform.position, agent.transform.position) <= definition.herdRange) companions++;
                agent.Companions = companions;
            }
            agent.Wellbeing.Update(CreatureWellbeing.Evaluate(agent.Vitals.Hunger, agent.Vitals.Fear,
                agent.AccessibleArea, agent.NearbyTrees, agent.Companions, definition.minimumSpace, definition.requiredTrees,
                definition.minimumCompanions, definition.maximumCompanions, definition.Behaviour,
                agent.NearbyGravestones, definition.requiredGravestones, agent.NearbyOpenGroundFraction, definition.minimumOpenGroundFraction,
                agent.Vitals.Thirst, definition.Thirst.needsWater, definition.Habitat.HasPreferences ? agent.BiomeSatisfaction : -1,
                definition.FishesFromAir ? agent.ShelterSatisfaction
                    : definition.Shelter.requiredForSleep ? Mathf.Min(agent.ShelterSatisfaction, agent.WaterSatisfaction)
                    : definition.Aquatic.canSwim && definition.Aquatic.preferredWaterArea > 0 ? agent.WaterSatisfaction : -1,
                agent.Energy.Energy, definition.needsFood, needsRest: true,
                herdDissatisfaction: CreaturePersonalityDefinition.Multiplier(agent.Personality.herdDissatisfaction),
                fishingWaterScore: definition.FishesFromAir ? agent.WaterSatisfaction : -1f), dt,
                definition.happinessChangePerSecond, definition.happinessThreshold, definition.Behaviour);
        }

        private List<CreatureAgent> Visible(CreatureAgent observer, CreatureTags tags, float range)
        {
            var result = new List<CreatureAgent>();
            if (tags == CreatureTags.None) return result;
            foreach (CreatureAgent other in agents)
                if (other != observer && (other.Definition.tags & tags) != 0
                    && CanSee(observer, other, range)) result.Add(other);
            return result;
        }

        private HashSet<Vector2Int> ReachableRegion(Vector2Int start, bool climbing = false)
        {
            var cache = climbing ? climbingRegions : reachableRegions;
            if (cache.TryGetValue(start, out var known)) return known;
            using var profile = Profiles.RegionSearch.Auto();
            var region = new HashSet<Vector2Int>((climbing ? climbingNavigation : navigation).Reachable(start, grid.Width * grid.Depth));
            foreach (Vector2Int cell in region) cache[cell] = region;
            return region;
        }

        private CreatureAgent ClosestVisible(CreatureAgent observer, CreatureTags tags)
        {
            return FindThreat(observer, Mathf.Min(observer.Definition.visionRange, observer.Definition.fearRange));
        }

        private void Feed(CreatureAgent agent, float dt)
        {
            if (FeedFlyingHunter(agent, dt)) return;
            if (FeedAquaticHunter(agent)) return;
            if (agent.Threat != null || agent.Activity == CreatureActivity.Fleeing) return;
            CreatureAgent prey = agent.Prey;
            if (agent.Activity == CreatureActivity.Attacking)
            {
                if (prey == null || !prey.Alive || prey.CapturedBy != agent || !CanInteract(agent, prey))
                { ReleaseClaim(agent); agent.Activity = CreatureActivity.Resting; agent.StateTimer = PauseDuration(agent); return; }
                if (agent.StateTimer > 0f) return;
                TriggerFlightAttack(agent, prey);
                prey.Health.Damage(agent.Definition.damage);
                prey.CapturedBy = null;
                if (prey.Health.Alive)
                {
                    prey.DecisionTimer = 0f; prey.LastDanger = agent.transform.position; prey.HasDanger = true;
                    prey.Vitals.Tick(agent.Definition.Behaviour.attackFearSeconds, 0f, prey.FearGain, 0f, true);
                    ReleaseClaim(agent); agent.Activity = CreatureActivity.Resting;
                    agent.StateTimer = PauseDuration(agent); agent.DecisionTimer = agent.Definition.decisionInterval;
                    return;
                }
                ReleaseClaim(prey); prey.Alive = false; prey.Activity = CreatureActivity.Dying;
                prey.ClearMovementPath(); prey.Goal = null;
                prey.CorpseTimer = agent.Definition.feedingSeconds + simulation.corpseAfterFeedingSeconds;
                prey.GetComponent<Collider>().enabled = false;
                agent.Activity = CreatureActivity.Feeding; agent.StateTimer = agent.Definition.feedingSeconds;
                return;
            }
            if (agent.Activity == CreatureActivity.Feeding)
            {
                if (agent.StateTimer > 0f) return;
                agent.Vitals.Eat(agent.Definition.foodRelief);
                ReleaseClaim(agent); agent.Activity = CreatureActivity.Resting;
                agent.StateTimer = PauseDuration(agent); agent.DecisionTimer = 0f;
                return;
            }
            if (agent.Activity == CreatureActivity.Hunting && agent.Definition.damage > 0f && !agent.Definition.feedsOnFear && prey != null && prey.Alive
                && prey.CapturedBy == null && CanInteract(agent, prey))
            {
                prey.CapturedBy = agent; prey.GrazeTimer = 0f;
                // Physical contact starts a grapple. Leaving cruising momentum
                // active here would carry the attacker out of its own attack range.
                agent.Motion.Velocity = prey.Motion.Velocity = Vector3.zero;
                agent.ClearMovementPath(); agent.Goal = null;
                agent.Activity = CreatureActivity.Attacking; agent.StateTimer = agent.Definition.attackSeconds;
                return;
            }
            if (agent.Activity != CreatureActivity.Grazing || agent.Vitals.Hunger < agent.Definition.huntThreshold) return;
            agent.GrazeTimer += dt;
            if (agent.GrazeTimer >= agent.Definition.grazeSeconds)
            {
                var source=Interactions.TryGet(agent,InteractionKind.Grazing,time,out var feedingSpot)?feedingSpot.Source:agent.Cell;
                if (foragePlants?.TryEatPlant(source) == true) agent.Vitals.Eat(agent.Definition.foodRelief);
                Interactions.Release(agent,InteractionKind.Grazing);
                agent.GrazeTimer = 0f; agent.Activity = CreatureActivity.Resting;
                agent.StateTimer = PauseDuration(agent); agent.DecisionTimer = 0f;
            }
        }

        private bool CanInteract(CreatureAgent agent, CreatureAgent target) =>
            HorizontalDistance(agent.transform.position, target.transform.position) <= agent.Definition.interactionRange
            && target.CarriedBy == null && agent.CarriedBy == null && !AquariumProtected(target)
            && FlightCanInteract(agent, target)
            && (!(SwimmingEnabled(agent) && waterNavigation.Deep(agent.transform.position)
                    || SwimmingEnabled(target) && waterNavigation.Deep(target.transform.position))
                || Vector3.Distance(agent.transform.position, target.transform.position) <= agent.Definition.interactionRange)
            && ElevatedContactAllowed(agent,target)
            && target.Activity != CreatureActivity.ClimbingFence && agent.Activity != CreatureActivity.ClimbingFence
            && target.Activity != CreatureActivity.PhasingFence && agent.Activity != CreatureActivity.PhasingFence
            && !target.IsUnderground && !agent.IsUnderground && !IsHiddenInShelter(target) && !IsHiddenInShelter(agent)
            && !movementGeometry.FirstFence(agent.transform.position, target.transform.position, out _, out _)
            && WorldLineClear(InteractionPosition(agent), InteractionPosition(target));
        private Vector3 InteractionPosition(CreatureAgent actor)
        {
            Vector3 point = actor.transform.position;
            // Swamp submersion is a visual pose beneath the terrain, not a solid
            // wall between the waiting predator and prey at the water's edge.
            if (IsSwimming(actor) && !grid.Habitat.IsWater(grid.WorldToCell(point)))
                point.y = Mathf.Max(point.y, grid.GroundHeight(point) + .1f);
            return point;
        }

        private void RefreshVisual(CreatureAgent agent)
        {
            // Root facing also applies to imported models, which use another animation branch.
            if(agent.Activity==CreatureActivity.Socializing&&agent.SocialPartner!=null) {
                var facing=agent.SocialPartner.transform.position-agent.transform.position;facing.y=0;
                if(facing.sqrMagnitude>.001f)agent.transform.rotation=Quaternion.LookRotation(facing);
            }
            if(agent.DrivingTransport!=null&&agent.DrivingTransport.AssemblyProgress>=1&&!agent.DrivingTransport.Unpacking)agent.Activity=CreatureActivity.Resting;
            var motion = agent.Motion;
            if (motion.ImpactVisualApplied)
            { agent.Body.localScale = motion.OriginalVisualScale; motion.ImpactVisualApplied = false; }
            Animate(agent); AnimateFlight(agent); AnimateSwimming(agent); AnimatePredatorIntent(agent);
            AnimateShoreline(agent);
            agent.DrivingTransport?.PoseDriver();
            if (agent.Alive && !agent.IsSedated && agent.CarriedBy == null && motion.VisualImpactRemaining > 0)
            {
                float phase = motion.VisualImpactRemaining / Mathf.Max(.05f, agent.Definition.Locomotion.splatRecoverySeconds);
                float squash = agent.Definition.Locomotion.splatSquash * Mathf.Sin(phase * Mathf.PI * .5f);
                motion.OriginalVisualScale = agent.Body.localScale; motion.ImpactVisualApplied = true;
                agent.Body.localScale = Vector3.Scale(motion.OriginalVisualScale, new Vector3(1 + squash, 1 + squash * .3f, 1 - squash));
                agent.Body.localPosition += agent.transform.InverseTransformDirection(motion.ImpactNormal) * (squash * .4f);
            }
        }

        private void Animate(CreatureAgent agent)
        {
            bool hiddenInGrave = agent.Alive && IsHiddenInShelter(agent);
            if (agent.Body.gameObject.activeSelf == hiddenInGrave) agent.Body.gameObject.SetActive(!hiddenInGrave);
            if (hiddenInGrave) return;
            if (AnimateScare(agent)) return;
            if (AnimateBurrow(agent)) return;
            if (agent.HasVisualModel)
            {
                AnimateModel(agent);
                if (agent.Activity == CreatureActivity.FailedPhase)
                {
                    float progress = 1f - Mathf.Clamp01(agent.StateTimer / Mathf.Max(.1f, agent.TraversalDuration));
                    float recoil = Mathf.Sin(progress * Mathf.PI);
                    agent.Body.localPosition += Vector3.forward * (recoil * .35f);
                    agent.Body.localRotation = Quaternion.Euler(0f, 0f, recoil * -10f);
                }
                return;
            }
            float wave = Mathf.Sin(time * 9f);
            Vector3 offset = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            if (!agent.Alive) rotation = Quaternion.Euler(0f, 0f, 85f);
            else if (agent.CapturedBy != null) rotation = Quaternion.Euler(wave * 12f, 0f, wave * 8f);
            else if (agent.Activity == CreatureActivity.Attacking || agent.Activity == CreatureActivity.AttackingFence || agent.Activity == CreatureActivity.Scaring)
            {
                rotation = Quaternion.Euler(25f + wave * 15f, 0f, 0f);
                offset = Vector3.forward * (0.15f + 0.1f * wave);
            }
            else if (agent.Activity == CreatureActivity.Feeding || agent.Activity == CreatureActivity.Grazing || agent.Activity == CreatureActivity.Drinking)
                rotation = Quaternion.Euler(18f + wave * 12f, 0f, 0f);
            else if (agent.ExternallyControlled && agent.Activity == CreatureActivity.Resting
                && agent.ExternalResting)
            {
                offset = Vector3.down * 0.3f;
                rotation = Quaternion.Euler(-12f + Mathf.Sin(time * 2f) * 2f, 0f, 0f);
            }
            else if (agent.Activity == CreatureActivity.Sleeping || agent.IsSedated)
            {
                rotation = Quaternion.Euler(0f, 0f, 75f);
                offset = new Vector3(agent.Elevation > 0f ? 0.55f : 0f,
                    -agent.Definition.bodyScale.y * 0.45f + Mathf.Sin(time * 2f) * 0.025f, 0f);
            }
            else if (agent.Activity == CreatureActivity.ClimbingTree || agent.Activity == CreatureActivity.DescendingTree)
            {
                rotation = Quaternion.Euler(-25f + wave * 10f, 0f, wave * 6f);
                offset = new Vector3(0.5f, 0f, 0f);
            }
            else if (agent.Motion.ActivePassage?.Passage == CreaturePassage.ScaleCliff
                || agent.Activity == CreatureActivity.ClimbingFence||agent.Activity==CreatureActivity.ClimbingHighwalk||agent.Activity==CreatureActivity.DescendingHighwalk)
                rotation = Quaternion.Euler(-25f + wave * 14f, 0f, 0f);
            else if (agent.Activity == CreatureActivity.FailedClimb || agent.Activity == CreatureActivity.FailedFlight)
            {
                float progress = 1f - Mathf.Clamp01(agent.StateTimer / Mathf.Max(0.1f, agent.TraversalDuration));
                float reach = Mathf.Sin(progress * Mathf.PI);
                offset = Vector3.up * (reach * 0.8f) + Vector3.forward * (reach * 0.25f);
                rotation = Quaternion.Euler(-reach * 40f, 0f, wave * 8f);
            }
            else if (agent.Activity == CreatureActivity.FailedPhase)
            {
                float progress = 1f - Mathf.Clamp01(agent.StateTimer / Mathf.Max(.1f, agent.TraversalDuration));
                float recoil = Mathf.Sin(progress * Mathf.PI);
                offset = Vector3.forward * (recoil * .35f);
                rotation = Quaternion.Euler(0f, 0f, recoil * -10f);
            }
            else if (agent.Activity == CreatureActivity.Socializing)
            {
                if (agent.SocialPartner != null)
                {
                    Vector3 direction = agent.SocialPartner.transform.position - agent.transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.001f) agent.transform.rotation = Quaternion.LookRotation(direction);
                }
                rotation = Quaternion.Euler(0f, wave * 12f, 0f);
                offset = Vector3.up * Mathf.Abs(wave) * 0.06f;
            }
            else if (LocomotionVisible(agent)) offset = Vector3.up * Mathf.Abs(wave) * 0.06f;
            if (!agent.Alive) offset = Vector3.down * agent.Definition.bodyScale.y * 0.5f;
            agent.Body.localPosition = offset; agent.Body.localRotation = rotation;
            Color color = Color.Lerp(agent.Definition.color, new Color(0.9f, 0.15f, 0.1f), agent.Wellbeing.Agitation * 0.7f);
            // Unity copies the block into the renderer. Reuse its scratch storage for
            // every actor rather than allocating a native block on every animation tick.
            bodyProperties.SetColor("_BaseColor", color); bodyProperties.SetColor("_Color", color);
            agent.BodyRenderer.SetPropertyBlock(bodyProperties);
        }

        private static bool LocomotionVisible(CreatureAgent agent) => agent.ExternallyControlled
            ? agent.MovementWaypointCount > 0 : agent.Motion.Speed > agent.Definition.Locomotion.stoppedSpeed;

        private void AnimateModel(CreatureAgent agent)
        {
            // The model's origin is at its feet; the simulation origin is at body height.
            agent.Body.localPosition = Vector3.down * agent.Definition.bodyScale.y;
            agent.Body.localRotation = Quaternion.identity;
            if (agent.SwimRenderer != null && agent.Alive && !agent.IsSedated)
            {
                // The paired shapes move a wave along the body using the simulation clock.
                float phase = time * agent.Definition.Aquatic.swimCycleRate + (agent.GetInstanceID() % 127) * .17f;
                // One quick tail lash, ending back on the normal swim cycle.
                if (agent.Activity == CreatureActivity.Attacking && agent.Definition.attackSeconds > 0f)
                    phase += Mathf.SmoothStep(0f, 2f * Mathf.PI, 1f - agent.StateTimer / agent.Definition.attackSeconds);
                float amplitude = agent.Activity == CreatureActivity.Sleeping ? 24f : 100f;
                agent.SwimRenderer.SetBlendShapeWeight(0, Mathf.Sin(phase) * amplitude);
                agent.SwimRenderer.SetBlendShapeWeight(1, Mathf.Cos(phase) * amplitude);
            }
            if (agent.CapturedBy != null && agent.CapturedBy.Definition.Aquatic.dragPreyToWater)
            {
                if (agent.BodyAnimator != null)
                {
                    if (!capturedAnimatorStates.ContainsKey(agent)) capturedAnimatorStates.Add(agent,agent.BodyAnimator.enabled);
                    agent.BodyAnimator.enabled=false;
                }
                agent.Body.localRotation=Quaternion.Euler(Mathf.Sin(time*9)*10,0,65+Mathf.Sin(time*7)*10);
                agent.Body.localPosition+=Vector3.up*.15f;
                return;
            }
            if (capturedAnimatorStates.TryGetValue(agent,out bool wasEnabled))
            {
                if (agent.BodyAnimator != null) agent.BodyAnimator.enabled=wasEnabled;
                capturedAnimatorStates.Remove(agent);
            }
            if (agent.BodyAnimator == null) return;
            // Only interrupt locomotion on rigs with a hit reaction. Loading an injured
            // animal starts with no previous health sample and plays its normal pose.
            if (agent.Health.Current < agent.LastVisualHealth && agent.Alive && !agent.IsSedated
                && agent.BodyAnimator.HasState(0, ActorAnimationHashes.Hit))
                agent.HitAnimationUntil = time + .38f;
            agent.LastVisualHealth = agent.Health.Current;
            string state = !agent.Alive ? "death"
                : agent.Activity == CreatureActivity.Sleeping || agent.IsSedated ? "stand_to_sit"
                : agent.HitAnimationUntil > time ? "hit"
                : agent.Activity == CreatureActivity.Scaring ? "scare"
                : agent.Activity == CreatureActivity.PhasingFence && agent.BodyAnimator.HasState(0, ActorAnimationHashes.Cast) ? "cast"
                : agent.Activity == CreatureActivity.Grazing || agent.Activity == CreatureActivity.Feeding || agent.Activity == CreatureActivity.Drinking ? "eating"
                : agent.Activity == CreatureActivity.Attacking || agent.Activity == CreatureActivity.AttackingFence ? "attack"
                : agent.DrivingTransport!=null ? "idle"
                : agent.IsAirborne && agent.BodyAnimator.HasState(0, ActorAnimationHashes.Fly) ? AirborneAnimation(agent)
                : LocomotionVisible(agent) || agent.AttractionWalking ? (agent.Activity == CreatureActivity.Fleeing
                    || agent.Activity == CreatureActivity.Hunting ? "run_forward" : "walk_forward")
                : "idle";
            if (!agent.Alive && !agent.BodyAnimator.HasState(0, ActorAnimationHashes.Death))
            {
                // Human packs without a death clip must not keep walking after capture.
                agent.BodyAnimator.enabled = false;
                agent.Body.localRotation = Quaternion.Euler(0f, 0f, 85f);
                agent.Body.localPosition += Vector3.up * 0.15f;
                return;
            }
            int stateHash = ActorAnimationHashes.For(state);
            if (!agent.BodyAnimator.HasState(0, stateHash))
            {
                if (agent.IsSedated)
                {
                    agent.Body.localRotation = Quaternion.Euler(0f, 0f, 75f);
                    agent.Body.localPosition += Vector3.up * .15f;
                }
                if (agent.Activity == CreatureActivity.AttackingFence || agent.Activity == CreatureActivity.Attacking
                    || agent.Activity == CreatureActivity.Scaring)
                {
                    float duration = agent.Activity == CreatureActivity.Scaring ? agent.Definition.scareSeconds : agent.Definition.attackSeconds;
                    float progress = 1f - Mathf.Clamp01(agent.StateTimer / Mathf.Max(.1f, duration));
                    agent.Body.localRotation = Quaternion.Euler(Mathf.Sin(progress * Mathf.PI) * 25f, 0f, 0f);
                }
                state = "idle";
                stateHash = ActorAnimationHashes.Idle;
                if (!agent.BodyAnimator.HasState(0, stateHash)) return;
            }
            if (state == agent.AnimationState) return;
            agent.BodyAnimator.CrossFadeInFixedTime(stateHash, 0.15f, 0);
            agent.AnimationState = state;
        }

        internal CreatureDefinition ReleasedSpecies(BuildingDefinition building)
        {
            if (building.kind == BuildingKind.AquaticFeedingPlatform)
            {
                var fish = AquariumAttractionDefinition.Current.feedingFish;
                return fish != null ? fish : defaultFish;
            }
            if (building.dispensedCreature != null) return building.dispensedCreature;
            return building.requiresWater ? defaultFish : defaultGoat;
        }

        internal bool CanOfferBuilding(BuildingDefinition building) =>
            !building.IsCreatureDispenser && building.kind != BuildingKind.AquaticFeedingPlatform ||
            ReleasedSpecies(building)?.active == true;

        private CreatureNavigation DispenserNavigation(CreatureDefinition definition) => !definition.Aquatic.canSwim ? navigation
            : new CreatureNavigation(grid, fences, IsAquaticPhysicallyClear, canSwim: true, waterOnly: definition.Aquatic.waterOnly);

        private void TickDispensers(float dt)
        {
            activeDispensers.Clear();
            foreach (ParkBuildingRecord building in buildings.Records)
            {
                BuildingDefinition definition = building.Footprint.Definition;
                if (!definition.IsCreatureDispenser || !CanOfferBuilding(definition)) continue;
                activeDispensers.Add(building);
                if (!dispenserTimers.TryGetValue(building, out float remaining)) remaining = definition.dispenseInterval;
                // Respect each building's operating state; dispensers do not require park paths.
                if (building.IsOpen && building.FeedStock > 0) remaining -= dt;
                if (remaining <= 0f && building.FeedStock > 0)
                {
                    CreatureDefinition goat = ReleasedSpecies(definition);
                    var region = definition.kind == BuildingKind.GoatDispenser ? DispenserRegion(building.Footprint.Anchor) : null;
                    int living = LivingDispenserStock(building, goat, region);
                    if (living < definition.maximumDispensed && goat != null)
                        foreach (Vector2Int cell in DispenserReleaseCells(building, goat, region))
                            if (TrySpawn(goat, cell, building)) { building.ConsumeFeed(); break; }
                    remaining = definition.dispenseInterval;
                }
                dispenserTimers[building] = remaining;
            }
            obsoleteDispensers.Clear();
            foreach (ParkBuildingRecord record in dispenserTimers.Keys) if (!activeDispensers.Contains(record)) obsoleteDispensers.Add(record);
            foreach (ParkBuildingRecord record in obsoleteDispensers) dispenserTimers.Remove(record);
        }

        private Vector3 GroundPosition(CreatureAgent agent, Vector2Int cell) =>
            ProjectAquaticPosition(agent,grid.Scenery.ResourcePosition(grid,cell));
        private bool AtResource(CreatureAgent actor,Vector2Int cell)=>actor.Cell==cell&&(!grid.Scenery.HasCornerAt(cell)
            ||HorizontalDistance(actor.transform.position,GroundPosition(actor,cell))<=Mathf.Max(.12f,simulation.navigationArrivalDistance*2));
        private void GroundActor(CreatureAgent actor)
        {
            if (actor.Motion.ActivePassage?.IsCliff == true) return;
            if (SwimmingEnabled(actor) && actor.SwimmingState?.Initialized == true && !SwimmingControlled(actor) && waterNavigation.Deep(actor.transform.position))
            { actor.transform.position = waterNavigation.Project(actor.Definition, actor.transform.position); actor.Cell = grid.WorldToCell(actor.transform.position); return; }
            if (FlightEnabled(actor) && actor.IsAirborne && !FlightControlled(actor)) { actor.Cell = grid.WorldToCell(actor.transform.position); return; }
            if(actor.AttractionPoseControlled||actor.CarriedBy!=null||actor.CapturedBy!=null||actor.Activity==CreatureActivity.ClimbingFence||actor.Activity==CreatureActivity.PhasingFence
                || actor.Activity == CreatureActivity.BurrowingFence)return;
            actor.transform.position=ProjectAquaticPosition(actor,actor.transform.position)+Vector3.up*actor.Elevation;
        }
        public void RefreshGroundPositions(){foreach(var actor in agents)GroundActor(actor);}
        private static float HorizontalDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public void Dispose()
        {
            movementNavigation?.Dispose();
            DisposeFlight();
            if (root != null) UnityEngine.Object.Destroy(root);
        }
    }
}
