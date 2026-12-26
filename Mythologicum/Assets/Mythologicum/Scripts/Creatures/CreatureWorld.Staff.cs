using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private readonly HashSet<CreatureAgent> transportCargo = new HashSet<CreatureAgent>();
        private bool RegisteredLiving(CreatureAgent actor) => actor != null && actor.Alive
            && actor.Health != null && actor.Health.Alive && registeredActors.Contains(actor);

        /// <summary>Applies an external strike through the shared health/death pipeline.</summary>
        public float ApplyDamage(CreatureAgent actor, float amount)
        {
            if (!RegisteredLiving(actor) || actor.CarriedBy != null || actor.IsUnderground || actor.Elevation < -.01f) return 0f;
            float dealt = actor.Health.Damage(amount);
            if (dealt <= 0f) return 0f;
            if (!actor.Health.Alive)
            {
                CancelCarry(actor);
                ClearCombatLinks(actor);
                actor.Alive = false; actor.IsSedated = false; actor.SedationRemaining = 0f;
                actor.InBurrow = false; actor.Elevation = 0f;
                actor.transform.position = ProjectAquaticPosition(actor, actor.transform.position);
                actor.RetirementRequested = false; actor.SedationRequested = false; actor.MoveRequestedDestination = null;
                actor.ClearMovementPath(); actor.Goal = null; actor.AttackedFence = null;
                actor.Activity = CreatureActivity.Dying; actor.CorpseTimer = simulation.corpseSeconds;
                actor.StaffStatus = "creature.staff.deceased";
                Collider collider = actor.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
            }
            RefreshVisual(actor);
            return dealt;
        }

        /// <summary>Ground-level tranquilization. Sleeping in a tree or grave must finish before a keeper can reach it.</summary>
        public bool Sedate(CreatureAgent actor, float seconds = 90f)
        {
            if (!RegisteredLiving(actor) || actor.ExternallyControlled || actor.CarriedBy != null
                || Mathf.Abs(actor.Elevation) > .01f&&!actor.Definition.Aquatic.canSwim || actor.Activity == CreatureActivity.ClimbingFence
                || actor.Activity == CreatureActivity.PhasingFence || float.IsNaN(seconds)
                || actor.InBurrow || BurrowTraversal(actor.Activity)
                || float.IsInfinity(seconds) || seconds <= 0f) return false;
            ClearCombatLinks(actor);
            actor.IsSedated = true; actor.SedationRemaining = Mathf.Max(actor.SedationRemaining, seconds);
            actor.SedationRequested = false; actor.StaffStatus = "creature.staff.sedated";
            actor.ClearMovementPath(); actor.Goal = null; actor.AttackedFence = null; actor.AttemptFence = null;
            actor.EscapeIntent = false; actor.EscapeGoal = null; actor.EscapeBarrier = null;
            actor.HasDanger = false; actor.Threat = null; actor.SocialPartner = null;
            actor.WantsSleep = false; actor.SleepTree = null; actor.GrazeTimer = 0f;
            actor.Activity = CreatureActivity.Sedated; actor.DecisionTimer = 0f;
            RefreshVisual(actor);
            return true;
        }

        public bool CanRelocate(CreatureAgent actor, Vector2Int cell, CreatureAgent ignore = null)
        {
            if (!RegisteredLiving(actor)) return false;
            RefreshNavigation();
            if (!StrictNavigation(actor).IsWalkable(cell)) return false;
            Vector3 point = grid.CellCenter(cell);
            foreach (CreatureAgent other in agents)
                if (other != actor && other != ignore && other.Alive
                    && HorizontalDistance(other.transform.position, point) < grid.CellSize * simulation.placementSpacingTiles) return false;
            return true;
        }

        public bool BeginCarry(CreatureAgent actor, CreatureAgent carrier)
        {
            if (!RegisteredLiving(actor) || !RegisteredLiving(carrier) || actor == carrier || !actor.IsSedated
                || actor.CarriedBy != null || carrier.DrivingTransport!=null || Mathf.Abs(actor.Elevation) > .01f&&!actor.Definition.Aquatic.canSwim
                || HorizontalDistance(actor.transform.position, carrier.transform.position) > simulation.carryPickupRange
                || actor.Cell != carrier.Cell && !navigation.CanCross(carrier.Cell, actor.Cell)) return false;
            ClearCombatLinks(actor);
            actor.CarriedBy = carrier; actor.ClearMovementPath(); actor.Goal = null;
            actor.Activity = CreatureActivity.Carried; actor.StaffStatus = "creature.staff.being_carried_by_a_zookeeper";
            RefreshVisual(actor);
            actor.TransportRig=actor.gameObject.AddComponent<CreatureTransportRig>();actor.TransportRig.Initialize(actor,carrier,material);
            FollowCarrier(actor, carrier);
            RefreshVisual(actor);
            return true;
        }

        /// <summary>Creates only a held cargo actor, including aquatic species temporarily carried over dry land.</summary>
        public CreatureAgent SpawnCarried(CreatureDefinition definition, CreatureAgent carrier, int visualVariant = -1)
        {
            if (!RegisteredLiving(carrier) || !carrier.ExternallyControlled || definition == null
                || !TrySpawnActor(definition, carrier.Cell, null, null, false, true, visualVariant: visualVariant)) return null;
            var actor = agents[agents.Count - 1];
            actor.transform.position = carrier.transform.position;
            // The transport owner supplies its configured sedation lifetime before ticking.
            actor.IsSedated = true;
            if (!BeginCarry(actor, carrier)) { RemoveActor(actor); return null; }
            transportCargo.Add(actor); return actor;
        }

        internal bool ReturnTransportCargo(CreatureAgent actor)
        {
            if (actor == null || !transportCargo.Remove(actor) || !registeredActors.Contains(actor)) return false;
            EndTransport(actor);actor.CarriedBy = null; ClearCombatLinks(actor); RemoveActor(actor); return true;
        }

        internal void ReleaseTransportOwnership(CreatureAgent actor) => transportCargo.Remove(actor);

        internal void RefreshTransportCargoPose(CreatureAgent actor)
        {
            if (actor == null || !transportCargo.Contains(actor) || !RegisteredLiving(actor.CarriedBy)) return;
            FollowCarrier(actor, actor.CarriedBy); RefreshVisual(actor);
        }

        public bool DropCarried(CreatureAgent actor, Vector2Int cell, bool allowAdjacent = false)
        {
            if (!RegisteredLiving(actor) || actor.CarriedBy == null || !CanRelocate(actor, cell, actor.CarriedBy)) return false;
            // Staff movement, rather than this method, must bring the animal to its destination.
            if (actor.CarriedBy.Cell != cell)
            {
                Vector2Int from = actor.CarriedBy.Cell;
                if (!allowAdjacent || Mathf.Abs(from.x-cell.x)+Mathf.Abs(from.y-cell.y) != 1) return false;
                var edge = from.x != cell.x
                    ? new FenceEdge(new Vector2Int(Mathf.Max(from.x, cell.x), from.y), false)
                    : new FenceEdge(new Vector2Int(from.x, Mathf.Max(from.y, cell.y)), true);
                if (fences.HasFence(edge) && !fences.IsGate(edge)) return false;
            }
            transportCargo.Remove(actor);
            EndTransport(actor);
            actor.CarriedBy = null; actor.Cell = cell; actor.Elevation = 0f;
            actor.transform.position = GroundPosition(actor, cell);
            actor.Activity = CreatureActivity.Sedated; actor.MoveRequestedDestination = null;
            actor.StaffStatus = "creature.staff.moved_remains_sedated_until_the_tranquilizer_wears_off";
            RefreshVisual(actor);
            return true;
        }

        public void CancelCarry(CreatureAgent actor)
        {
            if (actor == null || actor.CarriedBy == null) return;
            CreatureAgent carrier = actor.CarriedBy;
            var drop=carrier.Cell;
            if(actor.Definition.Aquatic.waterOnly&&!actor.Definition.Aquatic.CanOccupy(grid,drop)&&actor.TransportRig!=null
                &&actor.Definition.Aquatic.CanOccupy(grid,actor.TransportRig.SourceCell))drop=actor.TransportRig.SourceCell;
            EndTransport(actor);transportCargo.Remove(actor);
            actor.Cell = drop; actor.CarriedBy = null; actor.Elevation = 0f;
            actor.transform.position = GroundPosition(actor,drop);
            actor.MoveRequestedDestination = null;
            actor.Cell = grid.WorldToCell(actor.transform.position);
            if (actor.Alive)
            {
                actor.Activity = actor.IsSedated ? CreatureActivity.Sedated : CreatureActivity.Resting;
                actor.StaffStatus = "creature.staff.transport_interrupted_animal_placed_on_the_ground";
            }
        }

        private void ClearCombatLinks(CreatureAgent actor)
        {
            ReleaseClaim(actor); actor.CapturedBy = null;
            foreach (CreatureAgent other in agents)
            {
                if (other.Prey == actor)
                {
                    ReleaseClaim(other);
                    if (other.Activity == CreatureActivity.Attacking || other.Activity == CreatureActivity.Feeding
                        || other.Activity == CreatureActivity.Scaring)
                    { other.Activity = CreatureActivity.Resting; other.StateTimer = PauseDuration(other); }
                    other.DecisionTimer = 0f;
                }
                if (other.CapturedBy == actor) { other.CapturedBy = null; other.DecisionTimer = 0f; }
            }
        }

        private void FollowCarrier(CreatureAgent actor, CreatureAgent carrier)
        {
            actor.Cell = carrier.Cell;
            if(actor.TransportRig!=null)actor.TransportRig.PoseCargo();
            else actor.transform.SetPositionAndRotation(carrier.transform.position,carrier.transform.rotation);
        }
        private void EndTransport(CreatureAgent actor)
        {if(actor.TransportRig!=null){var driver=actor.CarriedBy;actor.TransportRig.Release();actor.TransportRig=null;if(driver!=null)RefreshVisual(driver);}}
        public bool AssembleTransport(CreatureAgent actor,float dt)=>actor?.TransportRig!=null&&actor.TransportRig.AdvanceAssembly(dt);
        public bool UnpackTransport(CreatureAgent actor,float dt)=>actor?.TransportRig!=null&&actor.TransportRig.AdvanceUnpacking(dt);

        private bool TickStaffControl(CreatureAgent actor, float dt)
        {
            if (actor.CarriedBy != null)
            {
                if (actor.CarriedBy.Alive && registeredActors.Contains(actor.CarriedBy))
                {
                    FollowCarrier(actor, actor.CarriedBy);
                    actor.Activity = CreatureActivity.Carried;
                    actor.Vitals.Tick(dt, actor.Definition.HungerRate, 0f, actor.FearRecovery, false);
                    actor.Energy.Tick(dt, 0f, 1f, true, actor.Definition.sleepRecoveryPerSecond);
                    RefreshVisual(actor); return true;
                }
                CancelCarry(actor);
            }
            if (!actor.IsSedated) return false;
            actor.Activity = CreatureActivity.Sedated;
            actor.Vitals.Tick(dt, actor.Definition.HungerRate, 0f, actor.FearRecovery, false);
            actor.Energy.Tick(dt, 0f, 1f, true, actor.Definition.sleepRecoveryPerSecond);
            actor.SedationRemaining = Mathf.Max(0f, actor.SedationRemaining - dt);
            if (actor.SedationRemaining <= 0f)
            {
                actor.IsSedated = false; actor.MoveRequestedDestination = null; actor.SedationRequested = false;
                actor.StaffStatus = actor.RetirementRequested ? "creature.staff.retirement_requested" : "creature.staff.awake";
                actor.Activity = CreatureActivity.Resting; actor.DecisionTimer = 0f;
                actor.StateTimer = PauseDuration(actor); actor.NeedsTimer = 0f;
            }
            RefreshVisual(actor);
            return true;
        }
    }
}
