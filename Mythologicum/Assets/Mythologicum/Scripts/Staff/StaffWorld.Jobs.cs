using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class StaffWorld
    {
        private sealed class ShotEffect { public GameObject Object; public float Remaining; }
        private readonly List<ShotEffect> shots = new List<ShotEffect>();
        private Material shotMaterial;
        private sealed class WorkApproachQuery
        {
            public CreatureAgent Target;
            public FenceEdge? Fence;
            public float Range, RetryAfter;
            public bool ClearShot;
            public int GridRevision, FenceRevision;
            public Vector2Int? Goal;
        }
        private readonly Dictionary<StaffAgent, WorkApproachQuery> workApproaches = new Dictionary<StaffAgent, WorkApproachQuery>();
        private float workQueryTime;
        // Counts expensive searches separately from inexpensive checks of an existing approach.
        private int rangedSearchCount, fenceApproachSearchCount;

        private void Assign(StaffAgent worker)
        {
            if (worker.Role == StaffRole.Researcher)
            {
                if (Progression?.ActiveProject(worker.Home) != null)
                {
                    SetGoal(worker, worker.Home.Footprint.AccessCell);
                    SetStatus(worker, StaffTask.TechnologyResearch, "staff.status.returning_to_the_laboratory"); return;
                }
                CreatureDefinition species = ResearchTarget(worker.Home);
                if (species == null)
                    foreach (CreatureAgent creature in creatures.Agents)
                        if (ValidCreature(creature) && SetResearchTarget(worker.Home, creature.Definition))
                        { species = creature.Definition; break; }
                if (species != null && Research.Progress(species) < 100f)
                    foreach (CreatureAgent creature in creatures.Agents)
                        if (ValidCreature(creature) && creature.Definition == species && RangedPosition(worker, creature, tuning.studyRange).HasValue)
                        { worker.Target = creature; SetStatus(worker, StaffTask.Researching, "staff.status.travelling_to_observe", species.displayName); return; }
                ReturnHome(worker, species == null ? "staff.status.choose_a_species_to_research" : Research.Progress(species) >= 100f
                    ? "staff.status.research_complete_choose_another_species" : "staff.status.no_visible_reachable_specimen_to_study");
                return;
            }
            if (worker.Role == StaffRole.Mercenary)
            {
                CreatureAgent target = null;
                foreach (CreatureAgent creature in creatures.Agents)
                    if (ValidCreature(creature) && creature.RetirementRequested && creature.CarriedBy == null)
                    { target = creature; break; }
                if (target == null)
                    foreach (CreatureAgent creature in creatures.Agents)
                        if (ValidCreature(creature) && !creature.IsSedated && IsExposed(creature)
                            && creatures.CanSee(worker.Actor, creature, tuning.perceptionRange))
                        { target = creature; break; }
                if (target != null) { JoinGroup(worker, target); return; }
                Patrol(worker); return;
            }
            foreach (CreatureAgent creature in creatures.Agents)
                if (ValidCreature(creature) && creature.SedationRequested && !creature.RetirementRequested && !Claimed(creature,worker))
                { worker.Target = creature; SetStatus(worker, StaffTask.Sedating, "staff.status.responding_to_a_sedation_request"); return; }
            foreach (CreatureAgent creature in creatures.Agents)
                if (ValidCreature(creature) && creature.MoveRequestedDestination.HasValue && creature.IsSedated
                    && !creature.RetirementRequested && !Claimed(creature,worker))
                { worker.Target = creature; SetStatus(worker, StaffTask.FetchingCreature, "staff.status.going_to_collect", creature.Definition.displayName); return; }
            foreach (CreatureAgent creature in creatures.Agents)
                if (ValidCreature(creature) && creature.Health.Current < creature.Health.Maximum && !creature.RetirementRequested
                    && !Claimed(creature,worker) && RangedPosition(worker, creature, tuning.shootingRange).HasValue)
                { worker.Target = creature; SetStatus(worker, StaffTask.Healing, "staff.status.going_to_treat", creature.Definition.displayName); return; }
            if (TryAssignWaterRefill(worker)) return;
            foreach (ParkBuildingRecord feeder in Buildings.Records)
            {
                if (!feeder.Footprint.Definition.IsCreatureDispenser || !creatures.CanOfferBuilding(feeder.Footprint.Definition)
                    || feeder.FeedStock > tuning.feederRestockThreshold) continue;
                bool reserved = false; foreach (StaffAgent other in workers) if (other.Feeder == feeder) reserved = true;
                if (reserved || !SetGoal(worker, feeder.Footprint.AccessCell)) continue;
                worker.Feeder = feeder; SetStatus(worker, StaffTask.Restocking, "staff.status.taking_feeder_supplies", feeder.Footprint.Definition.displayName); return;
            }
            foreach (FenceEdge edge in fences.Edges)
            {
                if (fences.HealthAt(edge) >= fences.MaximumHealthAt(edge)) continue;
                bool reserved = false; foreach (StaffAgent other in workers) if (other.Fence.HasValue && other.Fence.Value.Equals(edge)) reserved = true;
                if (reserved) continue;
                Vector2Int? approach = FenceApproach(worker,edge);
                if (!approach.HasValue) continue;
                if (!SetGoal(worker,approach.Value)) { RetryWorkApproach(worker); continue; }
                worker.Fence = edge; SetStatus(worker, StaffTask.Repairing, "staff.status.going_to_repair_a_damaged_fence"); return;
            }
            ReturnHome(worker, "staff.status.no_care_tasks_waiting");
        }

        private void Work(StaffAgent worker, float dt)
        {
            if (WorkWaterRefill(worker, dt)) return;
            if (worker.Task == StaffTask.TechnologyResearch)
            {
                var project = Progression?.ActiveProject(worker.Home);
                if (project == null) { ClearJob(worker); return; }
                if (!SetGoal(worker,worker.Home.Footprint.AccessCell)) { Block(worker,"staff.status.laboratory_cannot_be_reached"); return; }
                if (AtNode(worker) && worker.Actor.Route.Count == 0)
                {
                    worker.SetLocalizedStatus("staff.status.developing", project.Definition.name);
                    Progression.AdvanceResearch(worker.Home, dt * tuning.technologyWorkPerSecond * Efficiency);
                }
            }
            else if (worker.Task == StaffTask.Researching)
            {
                if (!ValidCreature(worker.Target) || worker.Target.Definition != ResearchTarget(worker.Home)
                    || Research.Progress(worker.Target.Definition) >= 100f) { ClearJob(worker); return; }
                if (ApproachRanged(worker,worker.Target,tuning.studyRange))
                {
                    Research.Study(worker.Target.Definition, tuning.researchPerSecond * dt * Efficiency);
                    worker.SetLocalizedStatus("staff.status.studying", worker.Target.Definition.displayName);
                }
            }
            else if (worker.Task == StaffTask.Regrouping || worker.Task == StaffTask.Hunting || worker.Task == StaffTask.Retiring)
                MercenaryWork(worker);
            else if (worker.Task == StaffTask.Sedating)
            {
                if (!ValidCreature(worker.Target) || worker.Target.IsSedated)
                { if (worker.Target != null) worker.Target.SedationRequested = false; ClearJob(worker); return; }
                if (ApproachRanged(worker,worker.Target,tuning.shootingRange) && ShootSedative(worker, worker.Target))
                { worker.Target.SedationRequested = false; worker.Target.StaffStatus = "staff.status.sedated_ready_to_move"; ClearJob(worker); }
            }
            else if (worker.Task == StaffTask.FetchingCreature || worker.Task == StaffTask.CarryingCreature||worker.Task==StaffTask.LoadingCreature||worker.Task==StaffTask.UnloadingCreature)
                MoveCreature(worker,dt);
            else if (worker.Task == StaffTask.Healing)
            {
                CreatureAgent target = worker.Target;
                if (!ValidCreature(target) || target.RetirementRequested || target.Health.Current >= target.Health.Maximum)
                { ClearJob(worker); return; }
                if (!target.IsSedated && target.Definition.threat > worker.Actor.Definition.threat)
                {
                    worker.Status = "staff.status.sedating_a_dangerous_patient_before_treatment";
                    if (ApproachRanged(worker,target,tuning.shootingRange)) ShootSedative(worker,target);
                    return;
                }
                if (ApproachHandsOn(worker,target))
                { target.Health.Restore(tuning.healPerSecond * dt * Efficiency); worker.SetLocalizedStatus("staff.status.treating", target.Definition.displayName); }
            }
            else if (worker.Task == StaffTask.Repairing)
            {
                if (!worker.Fence.HasValue || !fences.HasFence(worker.Fence.Value)
                    || fences.HealthAt(worker.Fence.Value) >= fences.MaximumHealthAt(worker.Fence.Value)) { ClearJob(worker); return; }
                Vector2Int? approach = FenceApproach(worker,worker.Fence.Value);
                if (!approach.HasValue || !SetGoal(worker,approach.Value))
                { if (approach.HasValue) RetryWorkApproach(worker); Block(worker,"staff.status.fence_cannot_be_reached_add_staff_access"); return; }
                if (AtNode(worker) && worker.Actor.Route.Count == 0)
                { fences.TryRepair(worker.Fence.Value, tuning.repairPerSecond * dt * Efficiency); worker.Status = "staff.status.repairing_fence"; }
            }
            else if (worker.Task == StaffTask.Restocking)
            {
                var feeder = worker.Feeder;
                if (feeder == null || !Buildings.Contains(feeder) || feeder.FeedStock >= feeder.Footprint.Definition.feederCapacity)
                { ClearJob(worker); return; }
                if (!SetGoal(worker,feeder.Footprint.AccessCell)) { Block(worker,"staff.status.feeder_cannot_be_reached_add_a_staff_gate"); return; }
                if (AtNode(worker) && worker.Actor.Route.Count == 0)
                {
                    worker.SetLocalizedStatus("staff.status.restocking_feeder", feeder.Footprint.Definition.displayName); worker.ActionTimer += dt;
                    if (worker.ActionTimer >= tuning.restockSeconds)
                    {
                        float cost = feeder.Footprint.Definition.restockCost;
                        if (economy.TrySpend(cost, ParkTransactionCategory.Supplies)) { feeder.RecordOperatingExpense(cost); feeder.RestockFeed(); ClearJob(worker); }
                        else worker.Status = "staff.status.waiting_for_funds_to_buy_feeder_supplies";
                    }
                }
            }
        }

        private void MoveCreature(StaffAgent worker,float dt)
        {
            CreatureAgent target = worker.Target;
            if (!ValidCreature(target) || !target.IsSedated || !target.MoveRequestedDestination.HasValue)
            { if (target != null) target.MoveRequestedDestination = null; ClearJob(worker); return; }
            if (target.CarriedBy == null)
            {
                if (!ApproachHandsOn(worker,target)) return;
                // Pickup must finish on the creature's actual tile, including travel through any staff gate.
                if (worker.Actor.Cell != target.Cell || !AtNode(worker)) { SetGoal(worker,target.Cell); return; }
                if (!creatures.BeginCarry(target,worker.Actor)) { Block(worker,"staff.status.cannot_safely_collect_this_creature"); return; }
                SetStatus(worker, StaffTask.CarryingCreature, "staff.status.carrying", target.Definition.displayName);
            }
            if (target.CarriedBy != worker.Actor) { ClearJob(worker); return; }
            if(!creatures.AssembleTransport(target,dt))
            {worker.Actor.Route.Clear();worker.Actor.Goal=null;SetStatus(worker,StaffTask.LoadingCreature,target.TransportRig.IsTank?"transport.loading_tank":"transport.loading_cage");return;}
            SetStatus(worker,StaffTask.CarryingCreature,"staff.status.carrying",target.Definition.displayName);
            Vector2Int destination = target.MoveRequestedDestination.Value;
            if (!SetGoal(worker,destination)) { Block(worker,"staff.status.drop_off_cannot_be_reached_restore_staff_access"); return; }
            target.StaffStatus = "staff.status.being_carried_to_the_selected_location";
            if (worker.Actor.Cell == destination && AtNode(worker) && worker.Actor.Route.Count == 0)
            {
                if(!creatures.UnpackTransport(target,dt))
                {SetStatus(worker,StaffTask.UnloadingCreature,"transport.unpacking");return;}
                if (creatures.DropCarried(target,destination))
                { target.MoveRequestedDestination = null; target.StaffStatus = "staff.status.moved_resting_under_sedation"; ClearJob(worker); }
                else worker.Status = "staff.status.drop_off_occupied_waiting_for_clear_ground";
            }
        }

        private bool IsExposed(CreatureAgent target)
        {
            if (target.Definition.pettable && AuthorizedPettingCreature?.Invoke(target) == true) return false;
            if (target.Definition.Aquatic.canSwim && Buildings.Entrance != null)
            {foreach(var entry in Buildings.Entrances)if(entry.IsOpen&&creatures.CanApproach(target,entry.Footprint.AccessCell))return true;return false;}
            foreach (Vector2Int cell in GroundRegion(target.Cell)) if (Buildings.IsPathConnected(cell)&&!grid.Highwalks.Contains(cell)) return true;
            return false;
        }
        private HashSet<Vector2Int> GroundRegion(Vector2Int start)
        {
            if (!groundRegions.TryGetValue(start,out var region))
            {
                region = new HashSet<Vector2Int>(groundNavigation.Reachable(start,grid.Width * grid.Depth));
                foreach (Vector2Int cell in region) groundRegions[cell] = region;
            }
            return region;
        }
        private void JoinGroup(StaffAgent leader, CreatureAgent target)
        {
            float required = target.IsSedated ? 1 : Mathf.Max(1,target.Definition.threat);
            var group = new List<StaffAgent>();
            float strength=0;
            foreach (StaffAgent other in workers)
                if (MobileMercenary(other) && other.Target == target) {group.Add(other);strength+=Strength(other);}
            if (!group.Contains(leader)) {group.Add(leader);strength+=Strength(leader);}
            foreach (StaffAgent other in workers)
            {
                if (strength >= required) break;
                if (MobileMercenary(other) && other.Target == null && !group.Contains(other)) {group.Add(other);strength+=Strength(other);}
            }
            Vector2Int meeting = group[0].MeetingPoint ?? MeetingPoint(leader,target);
            foreach (StaffAgent member in group)
            {
                member.Target = target; member.MeetingPoint = meeting;
                SetStatus(member,StaffTask.Regrouping,"staff.status.regrouping", group.Count, Mathf.Max(group.Count,Mathf.CeilToInt(required/Mathf.Max(1,strength/group.Count))));
            }
        }
        private Vector2Int MeetingPoint(StaffAgent worker, CreatureAgent target)
        {
            Vector2Int best = worker.Home.Footprint.AccessCell; int score = int.MaxValue;
            foreach (Vector2Int cell in ReachableWorkCells(worker.Actor.Cell, false, worker))
            {
                if (!Buildings.IsPathConnected(cell) || Distance(grid.CellCenter(cell),target.transform.position) < tuning.shootingRange + tuning.regroupSafetyMargin) continue;
                int distance = ConstructionRouteGraph.CellDistance(worker.Actor.Cell,cell);
                if (distance < score) { score = distance; best = cell; }
            }
            return best;
        }
        private void MercenaryWork(StaffAgent worker)
        {
            CreatureAgent target = worker.Target;
            if (!ValidCreature(target) || target.CarriedBy != null
                || (!target.RetirementRequested && (target.IsSedated || !IsExposed(target))))
            { ClearJob(worker); return; }
            float required = target.IsSedated ? 1 : Mathf.Max(1,target.Definition.threat),strength=0;
            var group = new List<StaffAgent>();
            foreach (StaffAgent other in workers)
                if (MobileMercenary(other) && other.Target == target) {group.Add(other);strength+=Strength(other);}
            if (strength < required)
            { JoinGroup(worker,target); SetGoal(worker,worker.MeetingPoint.Value); return; }
            bool assembled = true;
            foreach (StaffAgent other in group)
                if (!other.MeetingPoint.HasValue || Distance(other.Actor.transform.position,grid.CellCenter(worker.MeetingPoint.Value)) > tuning.regroupDistance) assembled = false;
            bool hunting = worker.Task == StaffTask.Hunting || worker.Task == StaffTask.Retiring;
            if (!assembled && !hunting) { SetGoal(worker,worker.MeetingPoint.Value); return; }
            foreach (StaffAgent other in group)
                SetStatus(other,target.RetirementRequested ? StaffTask.Retiring : StaffTask.Hunting,
                    target.RetirementRequested ? "staff.status.responding_to_retirement_order" : "staff.status.hunting_an_escaped_creature");
            if (ApproachRanged(worker,target,Range(worker),true) && worker.ShotTimer <= 0f)
            {
                Shoot(worker,target,false); creatures.ApplyDamage(target,Damage(worker));
                if (!target.Alive) target.RetirementRequested = false;
            }
        }

        private Vector2Int? FindRangedPosition(StaffAgent worker, CreatureAgent target, float range, bool clearShot = false)
        {
            rangedSearchCount++;
            Vector2Int? best = null; float score = float.MaxValue;
            foreach (Vector2Int cell in ReachableWorkCells(worker.Actor.Cell, false, worker))
            {
                float distance = ConstructionRouteGraph.CellDistance(worker.Actor.Cell,cell) + (grid.ContentAt(cell) == BuildCellContent.Path ? 0f : tuning.offPathApproachPenalty);
                // Equal scores retain the original BFS winner. Avoid sight tests for
                // candidates that cannot beat it, including nonfinite tuning values.
                if (!(distance < score)) continue;
                if (Distance(grid.CellCenter(cell),target.transform.position) > range || !navigation.HasLineOfSight(cell,target.Cell)) continue;
                if (clearShot && !navigation.HasClearShot(cell,target.Cell)) continue;
                score = distance; best = cell;
            }
            return best;
        }

        private WorkApproachQuery WorkApproach(StaffAgent worker, CreatureAgent target, FenceEdge? fence, float range, bool clearShot)
        {
            // Invalidate before creating the query: the first reachability search
            // after a construction edit must not clear the query it is filling.
            RefreshRoutes();
            if (workApproaches.TryGetValue(worker, out var query) && query.Target == target
                && System.Nullable.Equals(query.Fence, fence) && query.Range.Equals(range) && query.ClearShot == clearShot
                && query.GridRevision == grid.Revision && query.FenceRevision == fences.Revision) return query;
            query = new WorkApproachQuery { Target = target, Fence = fence, Range = range, ClearShot = clearShot,
                GridRevision = grid.Revision, FenceRevision = fences.Revision };
            workApproaches[worker] = query; return query;
        }

        private void RetryWorkApproach(StaffAgent worker)
        {
            if (!workApproaches.TryGetValue(worker, out var query)) return;
            query.Goal = null;
            query.RetryAfter = workQueryTime + Mathf.Max(.05f, tuning.decisionInterval);
        }

        private Vector2Int? RangedPosition(StaffAgent worker, CreatureAgent target, float range, bool clearShot = false)
        {
            var query = WorkApproach(worker, target, null, range, clearShot);
            if (query.Goal.HasValue)
            {
                var goal = query.Goal.Value;
                // Keep travelling to a valid approach while the specimen moves. Actual observation or
                // firing is still checked at the employee's current position on every frame.
                if (NavigationFor(worker).IsWalkable(goal) && Distance(grid.CellCenter(goal), target.transform.position) <= range
                    && navigation.HasLineOfSight(goal, target.Cell) && (!clearShot || navigation.HasClearShot(goal, target.Cell))) return goal;
            }
            if (workQueryTime < query.RetryAfter) return null;
            query.Goal = FindRangedPosition(worker, target, range, clearShot);
            query.RetryAfter = workQueryTime + Mathf.Max(.05f, tuning.decisionInterval);
            return query.Goal;
        }
        private bool ApproachRanged(StaffAgent worker, CreatureAgent target, float range, bool clearShot = false)
        {
            if (Distance(worker.Actor.transform.position,target.transform.position) <= range && creatures.CanSee(worker.Actor,target,range)
                && (!clearShot || navigation.HasClearShot(worker.Actor.Cell,target.Cell)))
            {
                if (!AtNode(worker)) { FinishSegment(worker); return false; }
                workApproaches.Remove(worker);
                worker.Actor.Route.Clear(); worker.Actor.Goal = null; return true;
            }
            Vector2Int? goal = RangedPosition(worker,target,range,clearShot);
            if (!goal.HasValue || !SetGoal(worker,goal.Value))
            {
                if (goal.HasValue) RetryWorkApproach(worker);
                Block(worker,clearShot ? "staff.status.shot_blocked_add_a_staff_gate_or_clear_the_approach" : "staff.status.no_clear_approach_or_line_of_sight"); return false;
            }
            return false;
        }
        private bool ApproachHandsOn(StaffAgent worker, CreatureAgent target)
        {
            if(worker.Task==StaffTask.Healing)return ApproachTreatmentSpot(worker,target);
            if (!SetGoal(worker,target.Cell)) { Block(worker,"staff.status.hands_on_access_blocked_add_a_staff_gate"); return false; }
            return worker.Actor.Route.Count == 0 && AtNode(worker) && Distance(worker.Actor.transform.position,target.transform.position) <= tuning.handsOnRange;
        }
        private Vector2Int? FenceApproach(StaffAgent worker, FenceEdge edge)
        {
            var query = WorkApproach(worker, null, edge, 0, false);
            if (query.Goal.HasValue && NavigationFor(worker).IsWalkable(query.Goal.Value)) return query.Goal;
            if (workQueryTime < query.RetryAfter) return null;
            fenceApproachSearchCount++;
            var a = NavigationFor(worker).FindPath(worker.Actor.Cell,edge.CellA);
            var b = NavigationFor(worker).FindPath(worker.Actor.Cell,edge.CellB);
            query.Goal = a.Count == 0 && b.Count == 0 ? (Vector2Int?)null
                : a.Count > 0 && (b.Count == 0 || a.Count <= b.Count) ? edge.CellA : edge.CellB;
            query.RetryAfter = workQueryTime + Mathf.Max(.05f, tuning.decisionInterval);
            return query.Goal;
        }
        private bool ShootSedative(StaffAgent worker, CreatureAgent target)
        {
            if (worker.ShotTimer > 0f) return false;
            if (!creatures.Sedate(target,tuning.sedationSeconds)) { worker.Status = "staff.status.waiting_for_a_safe_sedation_shot"; return false; }
            Shoot(worker,target,true); return true;
        }
        private void Shoot(StaffAgent worker, CreatureAgent target, bool sedative)
        {
            worker.ShotTimer = Mathf.Max(.1f,sedative?tuning.shotInterval:Weapon(worker.MercenaryType)?.shotInterval??tuning.shotInterval);
            Vector3 direction = target.transform.position - worker.Actor.transform.position; direction.y = 0f;
            if (direction.sqrMagnitude > .001f) worker.Actor.transform.rotation = Quaternion.LookRotation(direction);
            if (shotMaterial == null) shotMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            var effect = new GameObject(sedative ? "Sedation dart" : "Mercenary shot");
            var line = effect.AddComponent<LineRenderer>(); line.sharedMaterial = shotMaterial;
            line.positionCount = 2; line.startWidth = line.endWidth = .045f;
            line.startColor = line.endColor = sedative ? Color.cyan : Color.yellow;
            line.SetPosition(0,worker.Actor.transform.position + Vector3.up * .3f); line.SetPosition(1,target.transform.position);
            shots.Add(new ShotEffect { Object = effect, Remaining = .15f });
        }
        private void TickShots(float dt)
        { for (int i=shots.Count-1;i>=0;i--) if ((shots[i].Remaining -= dt) <= 0f) { UnityEngine.Object.Destroy(shots[i].Object); shots.RemoveAt(i); } }
        private bool AtNode(StaffAgent worker) => Distance(worker.Actor.transform.position,StaffStopPosition(worker)) < .03f;
        private static void FinishSegment(StaffAgent worker)
        { if (worker.Actor.Route.Count > 1) worker.Actor.Route.RemoveRange(1,worker.Actor.Route.Count-1); worker.Actor.Goal = null; }
        private void Block(StaffAgent worker,string reason)
        {
            worker.Status = reason; worker.Actor.Route.Clear(); worker.Actor.Goal = null;
            if (worker.Target != null) worker.Target.StaffStatus = reason;
        }
        private void ReturnHome(StaffAgent worker,string reason)
        { SetGoal(worker,worker.Home.Footprint.AccessCell); SetStatus(worker,StaffTask.Returning,reason); }
        private void Patrol(StaffAgent worker)
        {
            if (worker.Actor.Route.Count > 0) { SetStatus(worker,StaffTask.Patrolling,"staff.status.patrolling_visitor_paths"); return; }
            var paths = ReachableWorkCells(worker.Actor.Cell,true);
            if (paths.Count == 0) { SetGoal(worker,worker.Home.Footprint.AccessCell); SetStatus(worker,StaffTask.Returning,"staff.status.returning_to_visitor_paths"); return; }
            SetGoal(worker,paths[UnityEngine.Random.Range(0,paths.Count)],true);
            SetStatus(worker,StaffTask.Patrolling,"staff.status.patrolling_visitor_paths");
        }
        private CreatureAgent WorkerDanger(StaffAgent worker)
        {
            if(worker.Role==StaffRole.Zookeeper && worker.Actor.PredatorDeterrent) return null;
            CreatureAgent best = null; float distance = float.MaxValue;
            foreach (CreatureAgent target in creatures.Agents)
            {
                if (!ValidCreature(target) || target.IsSedated || target.Definition.threat <= worker.Actor.Definition.threat
                    || !creatures.CanSee(worker.Actor,target,tuning.threatFleeRange)) continue;
                // Staff gates provide access but an intact fence still separates a patient from its observer.
                var region = GroundRegion(worker.Actor.Cell);
                if (!region.Contains(target.Cell)
                    && !(target.Definition.Aquatic.canSwim && creatures.CanApproach(target,worker.Actor.Cell))) continue;
                float current = Distance(worker.Actor.transform.position,target.transform.position);
                if (current < distance) { distance = current; best = target; }
            }
            return best;
        }
        private void Flee(StaffAgent worker, CreatureAgent danger)
        {
            Vector2Int best = worker.Actor.Cell; float distance = -1f;
            foreach (Vector2Int cell in ReachableWorkCells(worker.Actor.Cell, false, worker))
            {
                float score = Distance(grid.CellCenter(cell),danger.transform.position)
                    - ConstructionRouteGraph.CellDistance(worker.Actor.Cell,cell) * tuning.fleeingTravelPenalty;
                if (score > distance) { distance = score; best = cell; }
            }
            SetGoal(worker,best); SetStatus(worker,StaffTask.Fleeing,"staff.status.retreating_from_a_dangerous_creature");
        }
    }
}
