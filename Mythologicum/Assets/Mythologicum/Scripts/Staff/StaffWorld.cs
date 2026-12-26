using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Physical staff jobs. Requests and research belong to this session, not to enclosures.</summary>
    public sealed partial class StaffWorld : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly CreatureWorld creatures;
        private readonly ParkEconomy economy;
        private readonly PeopleDefinition people;
        private readonly StaffNavigation navigation;
        private readonly StaffNavigation swimmingNavigation;
        private bool swimmingEnabled;
        private int waterRevision = -1, floorRevision = -1;
        private StaffNavigation NavigationFor(StaffAgent worker) => worker?.Role != StaffRole.Zookeeper ? navigation : swimmingNavigation;
        private readonly Queue<Vector2Int> workPending;
        private HashSet<Vector2Int> workVisited;
        private readonly CreatureNavigation groundNavigation;
        private readonly Dictionary<int, CreatureDefinition> profiles = new Dictionary<int, CreatureDefinition>();
        private readonly List<StaffAgent> workers = new List<StaffAgent>();
        private readonly Dictionary<ParkBuildingRecord, CreatureDefinition> researchTargets = new Dictionary<ParkBuildingRecord, CreatureDefinition>();
        private readonly Dictionary<Vector2Int, HashSet<Vector2Int>> groundRegions = new Dictionary<Vector2Int, HashSet<Vector2Int>>();
        private readonly StaffDefinition tuning;
        private readonly bool ownsTuning;
        private int gridRevision = -1, fenceRevision = -1;
        public ParkBuildingNetwork Buildings { get; }
        public SpeciesResearch Research { get; }
        public IReadOnlyList<StaffAgent> Staff => workers;
        public ParkProgression Progression { get; set; }
        public Func<CreatureAgent, bool> AuthorizedPettingCreature { get; set; }
        private float Efficiency => Progression?.StaffEfficiency ?? 1f;
        public bool StartTechnology(ParkBuildingRecord home, string id)
        {
            if (Progression == null || !Progression.StartResearch(home, id)) return false;
            foreach (var worker in workers) if (worker.Home == home) { ClearJob(worker); worker.DecisionTimer = 0f; }
            return true;
        }

        public StaffWorld(SquareBuildGrid grid, FenceLayout fences, ParkBuildingNetwork buildings,
            CreatureWorld creatures, ParkEconomy economy, PeopleDefinition people, CreatureDefinition[] species, StaffDefinition tuning = null)
        {
            this.grid = grid; this.fences = fences; Buildings = buildings; this.creatures = creatures;
            this.economy = economy; this.people = people;
            this.tuning = tuning ?? Resources.Load<StaffDefinition>("Staff/DefaultStaff");
            if (this.tuning == null) { this.tuning = ScriptableObject.CreateInstance<StaffDefinition>(); ownsTuning = true; }
            navigation = new StaffNavigation(grid, fences, creatures.IsClear);
            swimmingNavigation = new StaffNavigation(grid, fences, creatures.IsStaffCellClear, () => swimmingEnabled);
            int capacity = checked(grid.Width * grid.Depth);
            workPending = new Queue<Vector2Int>(capacity);
            groundNavigation = new CreatureNavigation(grid, fences, creatures.IsClear);
            Research = new SpeciesResearch(species, this.tuning.discoveries);
        }

        public bool TutorialProtectionEnabled { get; private set; }
        public void SetTutorialProtection(bool enabled)
        {
            TutorialProtectionEnabled = enabled;
            RefreshKeeperProtection();
        }

        public bool TryHire(ParkBuildingRecord home, MercenaryType type = MercenaryType.Rifleman)
        {
            Buildings.Refresh();
            type = HireType(home,type);
            if (!string.IsNullOrEmpty(HireUnavailableReason(home,type))) return false;
            StaffRole role = RoleFor(home.Footprint.Definition.kind);
            CreatureAgent actor = null;
            foreach (Vector2Int cell in ReachableWorkCells(home.Footprint.AccessCell))
            {
                if (ConstructionRouteGraph.CellDistance(home.Footprint.AccessCell, cell) > tuning.hiringSpawnRadiusCells) continue;
                if (!creatures.CanSpawn(cell)) continue;
                GameObject model = people == null ? null : role == StaffRole.Mercenary ? people.police
                    : role == StaffRole.Researcher ? people.doctor : people.worker;
                actor = creatures.SpawnExternal(Profile(role,type), cell, model);
                if (actor != null) break;
            }
            if (actor == null) return false;
            float cost = HireCost(home,type);
            economy.TrySpend(cost, ParkTransactionCategory.Hiring); home.RecordExpense(cost); home.HiredCount++;
            var worker = actor.gameObject.AddComponent<StaffAgent>();
            worker.Actor = actor; worker.Home = home; worker.Role = role; worker.MercenaryType = type;
            workers.Add(worker); UseLocomotionController(actor); InitializeSpecialist(worker);
            return true;
        }

        public string HireUnavailableReason(ParkBuildingRecord home, MercenaryType type = MercenaryType.Rifleman)
        {
            if (home == null || !Buildings.Contains(home)) return Loc.Text("staff.hire.select_building");
            if (!home.Footprint.Definition.IsEmployeeBuilding) return Loc.Text("staff.hire.no_staff");
            if (!home.IsOpen) return Loc.Text("staff.hire.path_required");
            if (home.HiredCount >= home.Capacity) return Loc.Text("staff.hire.capacity");
            type = HireType(home,type);
            if (!HireTypeAvailable(home,type)) return Loc.Text("security.hire.research_required");
            if (!economy.CanAfford(HireCost(home,type))) return Loc.Text("staff.hire.funds");
            return "";
        }

        internal StaffAgent RestoreEmployee(ParkBuildingRecord home, Vector2Int cell, MercenaryType type = MercenaryType.Rifleman)
        {
            // Restoring existing personnel must not silently remove workers when the designer lowers the current hiring limit.
            if (!Buildings.Contains(home) || !home.Footprint.Definition.IsEmployeeBuilding || !grid.Contains(cell)) return null;
            StaffRole role = RoleFor(home.Footprint.Definition.kind);
            type = HireType(home,type);
            GameObject model = people == null ? null : role == StaffRole.Mercenary ? people.police : role == StaffRole.Researcher ? people.doctor : people.worker;
            var actor = creatures.SpawnExternal(Profile(role,type), cell, model);
            if (actor == null) return null;
            var worker = actor.gameObject.AddComponent<StaffAgent>();
            worker.Actor = actor; worker.Home = home; worker.Role = role; worker.MercenaryType = type;
            home.RestoreEmployeeCount(home.HiredCount + 1); workers.Add(worker); UseLocomotionController(actor); InitializeSpecialist(worker); return worker;
        }

        public bool Fire(ParkBuildingRecord home)
        {
            for (int i = workers.Count - 1; i >= 0; i--)
                if (workers[i].Home == home) { RemoveWorker(i); return true; }
            return false;
        }
        public CreatureDefinition ResearchTarget(ParkBuildingRecord home) => home != null
            && researchTargets.TryGetValue(home, out var species) && species != null && species.active ? species : null;
        public bool SetResearchTarget(ParkBuildingRecord home, CreatureDefinition species)
        {
            if (species == null || !species.active || Progression?.AllowsSpeciesStudy(species.name) == false) return false;
            if (home == null || !Buildings.Contains(home) || home.Footprint.Definition.kind != BuildingKind.ResearchCentre) return false;
            researchTargets[home] = species;
            foreach (StaffAgent worker in workers) if (worker.Home == home) ClearJob(worker);
            return true;
        }

        public bool RequestRetire(CreatureAgent target)
        {
            if (!ValidCreature(target)) return false;
            CancelJobsFor(target);
            target.RetirementRequested = true; target.SedationRequested = false; target.MoveRequestedDestination = null;
            target.StaffStatus = "staff.status.retirement_requested_waiting_for_mercenaries";
            return true;
        }
        public bool RequestSedate(CreatureAgent target)
        {
            if (!ValidCreature(target) || target.IsSedated || target.RetirementRequested) return false;
            target.SedationRequested = true; target.StaffStatus = "staff.status.sedation_requested_waiting_for_a_zookeeper";
            return true;
        }
        public bool RequestMove(CreatureAgent target, Vector2Int destination)
        {
            if (!CanMoveTo(target,destination)) return false;
            CancelJobsFor(target);
            target.MoveRequestedDestination = destination; target.StaffStatus = "staff.status.move_requested_waiting_for_a_zookeeper";
            return true;
        }
        public bool CanMoveTo(CreatureAgent target, Vector2Int destination) => ValidCreature(target) && target.IsSedated
            && target.CarriedBy == null && !target.RetirementRequested && creatures.CanRelocate(target,destination)
            && MoveRouteAvailable(target,destination);
        private bool MoveRouteAvailable(CreatureAgent target, Vector2Int destination)
        {
            RefreshRoutes();
            return (swimmingEnabled ? swimmingNavigation : navigation)
                .FindPath(target.Cell,destination).Count > 0;
        }
        internal void RestoreMove(StaffAgent worker,CreatureAgent target,Vector2Int destination)
        {worker.Target=target;target.MoveRequestedDestination=destination;SetStatus(worker,StaffTask.CarryingCreature,"staff.status.carrying",target.Definition.displayName);}

        public void Tick(float dt)
        {
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            workQueryTime += dt;
            Buildings.Refresh(); RefreshRoutes(); TickShots(dt);
            staffCrowd.Rebuild(creatures.Agents);
            RefreshKeeperProtection(); StaffWatchtowerGarrisons();
            for (int i = workers.Count - 1; i >= 0; i--)
            {
                StaffAgent worker = workers[i]; CreatureAgent actor = worker.Actor;
                if (actor == null || !actor.Alive || !Buildings.Contains(worker.Home)) { RemoveWorker(i); continue; }
                worker.DecisionTimer -= dt; worker.ShotTimer -= dt;
                if (actor.CapturedBy != null && actor.CapturedBy.Alive)
                { ClearJob(worker); ForgetLadder(worker); SetStatus(worker, StaffTask.Blocked, "staff.status.caught_by_a_creature"); continue; }
                if (!worker.Home.IsOpen)
                { ClearJob(worker); ContinueLadder(worker, dt); creatures.RefreshExternal(actor); SetStatus(worker, StaffTask.Blocked, "staff.status.workplace_disconnected_from_the_entrance"); continue; }
                if (worker.Home.Footprint.Definition.kind == BuildingKind.Watchtower)
                { TickWatchtower(worker); creatures.RefreshExternal(actor); continue; }
                CreatureAgent danger = WorkerDanger(worker);
                actor.Vitals.Tick(dt, 0f, tuning.fearGainPerSecond, tuning.fearRecoveryPerSecond, danger != null);
                actor.Energy.Tick(dt, 0f, 1f, false, 0f);
                if (ladderTravels.ContainsKey(worker))
                {
                    if (danger != null && worker.Role != StaffRole.Mercenary && worker.Task != StaffTask.Fleeing)
                    { ClearJob(worker); Flee(worker, danger); worker.DecisionTimer = tuning.fleeingDecisionInterval; }
                    ContinueLadder(worker, dt); creatures.RefreshExternal(actor); continue;
                }
                if (danger != null && worker.Role != StaffRole.Mercenary)
                {
                    if (worker.DecisionTimer <= 0f || worker.Task != StaffTask.Fleeing)
                    {
                        if (worker.Task != StaffTask.Fleeing) ClearJob(worker);
                        Flee(worker, danger); worker.DecisionTimer = tuning.fleeingDecisionInterval;
                    }
                }
                else
                {
                    if (worker.Task == StaffTask.Fleeing) ClearJob(worker);
                    if (worker.Target != null && !worker.Target.Alive) ClearJob(worker);
                    if (worker.Task == StaffTask.Idle || worker.Task == StaffTask.Blocked || worker.Task == StaffTask.Patrolling
                        || worker.Task == StaffTask.Returning)
                    {
                        if (worker.DecisionTimer <= 0f)
                        { Assign(worker); worker.DecisionTimer = tuning.decisionInterval; }
                    }
                    Work(worker, dt);
                }
                Move(worker, dt);
                creatures.RefreshExternal(actor);
            }
        }

        private static StaffRole RoleFor(BuildingKind kind) => kind == BuildingKind.ResearchCentre ? StaffRole.Researcher
            : kind == BuildingKind.MercenaryHQ || kind == BuildingKind.Watchtower ? StaffRole.Mercenary : StaffRole.Zookeeper;
        private CreatureDefinition Profile(StaffRole role, MercenaryType type = MercenaryType.Rifleman)
        {
            int key=(int)role*10+(int)type;
            if (profiles.TryGetValue(key, out var result)) return result;
            result = ScriptableObject.CreateInstance<CreatureDefinition>();
            result.displayName = "enum.StaffRole." + role; result.origin = "creature.origin.human"; result.diet = CreatureDiet.None;
            result.tags = CreatureTags.Staff | CreatureTags.Visitor;
            result.maximumHealth = tuning.maximumHealth; result.damage = role == StaffRole.Mercenary ? tuning.mercenaryDamage : 0f;
            result.threat = role == StaffRole.Mercenary ? tuning.mercenaryStrength : tuning.civilianThreat;
            if(role == StaffRole.Mercenary)
            {
                result.displayName="security.mercenary."+type;
                var weapon=Weapon(type);if(weapon!=null){result.damage=weapon.damage;result.threat=weapon.strength;}
            }
            result.hungerPerSecond = 0f; result.energyDrainPerSecond = 0f;
            result.minimumSpace = 0f; result.bodyScale = new Vector3(.5f,.85f,.5f);
            result.color = role == StaffRole.Mercenary ? new Color(.2f,.25f,.7f) : new Color(.9f,.8f,.3f);
            result.manuallyPlaceable = false;
            if (role == StaffRole.Zookeeper) { result.Aquatic.canSwim = true; result.Aquatic.swimInSwamp = false; result.Aquatic.preferWater = false; result.Aquatic.swimmingBodyOffset = tuning.swimmingBodyOffset; }
            profiles[key] = result; return result;
        }
        private void UseLocomotionController(CreatureAgent actor)
        {
            if (actor.BodyAnimator == null || people == null || people.civilians == null) return;
            bool female = actor.Body.name.IndexOf("Female", StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (GameObject civilian in people.civilians)
            {
                if (civilian == null) continue;
                if (civilian.name.IndexOf(female ? "_Female_" : "_Male_", StringComparison.OrdinalIgnoreCase) < 0) continue;
                Animator source = civilian.GetComponentInChildren<Animator>();
                if (source == null || source.runtimeAnimatorController == null) continue;
                actor.BodyAnimator.runtimeAnimatorController = source.runtimeAnimatorController;
                actor.BodyAnimator.applyRootMotion = false; return;
            }
        }
        private bool ValidCreature(CreatureAgent target) => target != null && target.Alive && !target.ExternallyControlled;
        internal void CancelJobsFor(CreatureAgent target)
        { foreach (StaffAgent worker in workers) if (worker.Target == target) ClearJob(worker); }
        private void RemoveWorker(int index)
        {
            StaffAgent worker = workers[index]; ClearJob(worker);
            ForgetLadder(worker);
            worker.Home.HiredCount = Mathf.Max(0, worker.Home.HiredCount - 1);
            worker.Home.SpecialistSalaryPerSecond = worker.Home.HiredCount==0?0:worker.Home.SpecialistSalaryPerSecond-SalaryExtra(worker);
            // Dead bodies remain in the shared world until feeding/death presentation finishes.
            if (worker.Actor != null && worker.Actor.Alive) creatures.RemoveExternal(worker.Actor);
            workers.RemoveAt(index);
        }
        private void ClearJob(StaffAgent worker)
        {
            creatures.Interactions.Release(worker.Actor,InteractionKind.Treatment);
            worker.HasCrowdGoal=false;worker.CrowdBlockedSeconds=0;
            workApproaches.Remove(worker);
            StopLadder(worker);
            if (worker.Target != null && worker.Target.CarriedBy == worker.Actor) creatures.CancelCarry(worker.Target);
            worker.Target = null; worker.Fence = null; worker.Feeder = null; worker.Destination = null; worker.MeetingPoint = null;
            worker.WaterTrough = null;
            worker.ActionTimer = 0f;
            if (worker.Actor != null)
            {
                worker.Actor.Route.Clear(); worker.Actor.Goal = null;
                worker.Actor.Motion.RequestedSpeed=0;
                if (!ladderTravels.ContainsKey(worker)) worker.Actor.Motion.Velocity = Vector3.zero;
            }
            SetStatus(worker, StaffTask.Idle, "staff.status.ready_for_work");
        }
        private static void SetStatus(StaffAgent worker, StaffTask task, string status, params object[] arguments)
        {
            worker.Task = task; worker.SetLocalizedStatus(status, arguments);
            if (worker.Actor != null)
            {
                worker.Actor.Activity = task == StaffTask.Fleeing ? CreatureActivity.Fleeing
                    : task == StaffTask.Hunting || task == StaffTask.Retiring ? CreatureActivity.Hunting : CreatureActivity.Wandering;
            }
        }
        private bool Claimed(CreatureAgent target, StaffAgent except)
        { foreach (StaffAgent other in workers) if (other != except && other.Target == target && other.Role == StaffRole.Zookeeper) return true; return false; }
        private void RefreshRoutes()
        {
            if (gridRevision == grid.Revision && fenceRevision == fences.Revision && waterRevision == grid.Habitat.WaterRevision
                && floorRevision == grid.Habitat.FloorRevision && swimmingEnabled == (Progression?.KeepersCanSwim == true)) return;
            waterRevision = grid.Habitat.WaterRevision; floorRevision = grid.Habitat.FloorRevision;
            swimmingEnabled = Progression?.KeepersCanSwim == true; workApproaches.Clear();
            InvalidateWorkReachability();
            gridRevision = grid.Revision; fenceRevision = fences.Revision; groundRegions.Clear();
            foreach (StaffAgent worker in workers)
            {
                worker.DecisionTimer = 0f;
                if (worker.Actor.Route.Count > 0 && worker.Actor.Route[0]!=worker.Actor.Cell && !NavigationFor(worker).CanCross(worker.Actor.Cell, worker.Actor.Route[0]))
                { StopLadder(worker); worker.Actor.Route.Clear(); worker.Actor.Goal = null;
                    if (!ladderTravels.ContainsKey(worker)) worker.Actor.transform.position = Position(worker.Actor, worker.Actor.Cell); }
            }
        }
        // Staff queries consume this list synchronously; no worker retains it.
        private List<Vector2Int> ReachableWorkCells(Vector2Int start, bool pathsOnly = false, StaffAgent worker = null)
        {
            RefreshRoutes();
            var result = WorkReachability(NavigationFor(worker), start, pathsOnly);
            workVisited = result.Visited;
            return result.Cells;
        }
        private bool SetGoal(StaffAgent worker, Vector2Int target, bool pathsOnly = false)
        {
            if (ladderTravels.TryGetValue(worker, out var travel))
            { travel.PendingGoal = target; travel.PendingPathsOnly = pathsOnly; return true; }
            CreatureAgent actor = worker.Actor;
            var navigation = NavigationFor(worker);
            if (actor.Goal == target && actor.Route.Count > 0) return true;
            bool moving = actor.Route.Count > 0 && navigation.CanCross(actor.Cell, actor.Route[0], pathsOnly);
            Vector2Int from = moving ? actor.Route[0] : actor.Cell;
            var route = navigation.FindPath(from, target, pathsOnly);
            if (route.Count == 0) return false;
            if(actor.Goal!=target) {worker.HasCrowdGoal=false;worker.CrowdBlockedSeconds=0;}
            actor.Route.Clear(); actor.Goal = target;
            for (int i = moving ? 0 : 1; i < route.Count; i++) actor.Route.Add(route[i]);
            if(actor.Route.Count==0&&!AtNode(worker))actor.Route.Add(target);
            return true;
        }
        private void Move(StaffAgent worker, float dt)
        {
            CreatureAgent actor = worker.Actor;
            if (ContinueLadder(worker, dt)) return;
            var navigation = NavigationFor(worker);
            if (actor.Route.Count == 0) { SettleStaff(worker,dt); return; }
            Vector2Int next = actor.Route[0];
            if (next!=actor.Cell&&!navigation.CanCross(actor.Cell, next)) { actor.Route.Clear(); actor.Goal = null; actor.Motion.Velocity = Vector3.zero; worker.DecisionTimer = 0f; return; }
            if (MoveOnLadder(worker, next, dt)) return;
            Vector3 goal = Position(actor,next), direction = goal - actor.transform.position; direction.y = 0f;
            if (direction.sqrMagnitude > .001f) actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation,
                Quaternion.LookRotation(direction), tuning.turningDegreesPerSecond * dt);
            float speed = worker.Task == StaffTask.Fleeing || worker.Task == StaffTask.Hunting || worker.Task == StaffTask.Retiring
                ? tuning.runSpeed : tuning.walkSpeed;
            if(actor.DrivingTransport!=null)speed*=actor.DrivingTransport.SpeedMultiplier;
            if (grid.Habitat.IsWater(actor.Cell) || grid.Habitat.IsWater(next)) speed = tuning.swimSpeed;
            var edge = actor.Cell.x != next.x ? new FenceEdge(new Vector2Int(Mathf.Max(actor.Cell.x,next.x),actor.Cell.y),false)
                : new FenceEdge(new Vector2Int(actor.Cell.x,Mathf.Max(actor.Cell.y,next.y)),true);
            if (fences.HasFence(edge) && fences.IsGate(edge)) speed *= tuning.gateSpeedMultiplier;
            if (actor.Route.Count == 1) speed = Mathf.Min(speed, Mathf.Sqrt(2 * Mathf.Max(.1f,tuning.travelBraking) * Vector3.Distance(actor.transform.position,goal)));
            // Contact slides reduce actual velocity. Do not restart acceleration from
            // that reduced value every frame, or a worker cannot build a useful sidestep.
            speed = Mathf.MoveTowards(actor.Motion.RequestedSpeed, speed, Mathf.Max(.1f, speed < actor.Motion.RequestedSpeed ? tuning.travelBraking : tuning.travelAcceleration) * dt);
            actor.Motion.RequestedSpeed=speed;
            MoveStaffInCrowd(worker,next,goal,Mathf.Max(.1f,speed),dt);
        }
        private Vector3 Position(CreatureAgent actor, Vector2Int cell) => grid.Highwalks.Contains(cell)?grid.Highwalks.Position(cell,actor.Definition.bodyScale.y):creatures.ProjectAquaticPosition(actor,grid.CellCenter(cell));
        private static float Distance(Vector3 a, Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;
        public void Dispose()
        {
            for (int i=workers.Count-1;i>=0;i--) RemoveWorker(i);
            foreach (var profile in profiles.Values) UnityEngine.Object.Destroy(profile);
            foreach (var shot in shots) if (shot.Object != null) UnityEngine.Object.Destroy(shot.Object);
            if (shotMaterial != null) UnityEngine.Object.Destroy(shotMaterial);
            if (ownsTuning) UnityEngine.Object.Destroy(tuning);
        }
    }
}
