using System;
using UnityEngine;

namespace Mythologicum
{
    public enum AerialHuntPhase { None, Capture, Returning, Eating }
    [Serializable] public sealed class AerialHuntSave
    {
        public AerialHuntPhase phase;
        public bool carryHome, mealReady;
        public float remaining;
        public Vector3 landing;
    }
    public sealed partial class CreatureWorld
    {
        private bool FeedFlyingHunter(CreatureAgent actor, float dt)
        {
            if (!FlightEnabled(actor) || !actor.Definition.Flight.swoopHunting || !actor.Definition.HuntsPrey) return false;
            var state = FlightState(actor); var prey = state.Cargo;
            if (state.HuntPhase == AerialHuntPhase.None)
            {
                prey = actor.Prey;
                if (actor.Activity != CreatureActivity.Hunting || prey == null || !prey.Alive || prey.CapturedBy != null
                    || actor.Definition.damage <= 0 || !CanInteract(actor, prey)) return true;
                ReleaseClaim(prey);
                state.Cargo = prey; prey.CapturedBy = actor; prey.Motion.Velocity = Vector3.zero; prey.ClearMovementPath();
                state.HuntPhase = AerialHuntPhase.Capture; state.HuntRemaining = actor.Definition.attackSeconds;
                var size = prey.Definition.bodyScale;
                state.CarryHome = HasFlightNest(actor) && !prey.Definition.Aquatic.waterOnly
                    && size.x * size.y * size.z <= actor.Definition.Flight.maximumCarryVolume
                    && UnityEngine.Random.value < actor.Definition.Flight.carryPreyChance;
                state.HuntLanding = state.CarryHome ? NestPosition(actor, state.Nest.Value) : FlightBase(actor.Definition, prey.transform.position);
                actor.Activity = CreatureActivity.Swooping;
                FollowAerialCargo(actor); return true;
            }
            if (!state.MealReady && (prey == null || prey.CapturedBy != actor))
            { ReleaseAerialCargo(actor); return true; }
            if (state.HuntPhase == AerialHuntPhase.Capture)
            {
                state.HuntRemaining -= dt;
                if (state.HuntRemaining > 0) return true;
                StrikeAerialPrey(actor);
                // A live school must stay in the pond. A caught meal can be taken to the nest.
                if (state.MealReady && actor.Definition.FishesFromAir && HasFlightNest(actor)
                    && UnityEngine.Random.value < actor.Definition.Flight.carryPreyChance)
                {
                    state.CarryHome = true;
                    state.HuntLanding = NestPosition(actor, state.Nest.Value);
                }
                state.HuntPhase = AerialHuntPhase.Returning; actor.Activity = CreatureActivity.CarryingPrey;
                if (!PlanAir(actor, state.HuntLanding, true))
                {
                    state.CarryHome = false; state.HuntLanding = FlightBase(actor.Definition, actor.transform.position);
                    if (!PlanAir(actor, state.HuntLanding, true)) { ReleaseAerialCargo(actor); return true; }
                }
            }
            if (state.HuntPhase == AerialHuntPhase.Returning)
            {
                actor.Activity = CreatureActivity.CarryingPrey;
                if (state.CarryHome && !HasFlightNest(actor))
                {
                    state.CarryHome = false; state.HuntLanding = FlightBase(actor.Definition, actor.transform.position);
                    PlanAir(actor, state.HuntLanding, true);
                }
                if (Vector3.Distance(actor.transform.position, state.HuntLanding) > actor.Definition.Flight.arrivalDistance || actor.Motion.Speed > .3f) return true;
                state.HuntPhase = AerialHuntPhase.Eating; state.HuntRemaining = prey != null && prey.Alive ? actor.Definition.attackSeconds : actor.Definition.feedingSeconds;
                actor.Activity = CreatureActivity.Feeding;
            }
            if (state.HuntPhase == AerialHuntPhase.Eating)
            {
                actor.Activity = CreatureActivity.Feeding; state.HuntRemaining -= dt;
                if (state.HuntRemaining > 0) return true;
                if (prey != null && prey.Alive) { StrikeAerialPrey(actor); state.HuntRemaining = prey.Alive ? actor.Definition.attackSeconds : actor.Definition.feedingSeconds; return true; }
                actor.Vitals.Eat(actor.Definition.foodRelief);
                if (prey != null) { prey.CapturedBy = null; prey.CorpseTimer = simulation.corpseAfterFeedingSeconds; }
                state.Cargo = null; state.MealReady = false; state.HuntPhase = AerialHuntPhase.None; actor.Prey = null;
                actor.ClearMovementPath(); actor.Motion.Velocity = Vector3.zero;
                actor.Activity = CreatureActivity.Resting; actor.StateTimer = PauseDuration(actor); actor.DecisionTimer = 0;
            }
            return true;
        }
        private void StrikeAerialPrey(CreatureAgent actor)
        {
            var prey = actor.FlightState.Cargo;
            if (prey == null || !prey.Alive) return;
            if (Vector3.Distance(actor.transform.position, prey.transform.position) <= actor.Definition.Flight.lightningRange) TriggerFlightAttack(actor, prey);
            prey.Health.Damage(actor.Definition.damage);
            if (prey.Health.Alive) return;
            prey.Alive = false; prey.Activity = CreatureActivity.Dying; prey.ClearMovementPath();
            actor.FlightState.MealReady = true;
            prey.CorpseTimer = actor.Definition.Flight.carryingCarcassSeconds;
            var collider = prey.GetComponent<Collider>(); if (collider != null) collider.enabled = false;
        }
        private void FollowAerialCargo(CreatureAgent actor)
        {
            var prey = actor.FlightState?.Cargo;
            if (prey == null || prey.CapturedBy != actor) return;
            prey.transform.position = actor.transform.position - Vector3.up * Mathf.Min(.8f, actor.Definition.bodyScale.y * .6f);
            prey.Cell = grid.WorldToCell(prey.transform.position); prey.Motion.Velocity = Vector3.zero;
            if (!prey.Alive) prey.CorpseTimer = Mathf.Max(prey.CorpseTimer, actor.Definition.feedingSeconds + 1);
        }
        private void ReleaseAerialCargo(CreatureAgent actor)
        {
            var state = actor.FlightState;
            if (state == null || state.HuntPhase == AerialHuntPhase.None) return;
            var prey = state.Cargo;
            if (prey != null && prey.CapturedBy == actor)
            {
                prey.CapturedBy = null; prey.transform.position = ProjectAquaticPosition(prey, prey.transform.position);
                prey.Cell = grid.WorldToCell(prey.transform.position); prey.DecisionTimer = 0;
                if (prey.Alive) { prey.Activity = CreatureActivity.Fleeing; prey.LastDanger = actor.transform.position; prey.HasDanger = true; }
            }
            state.Cargo = null; state.MealReady = false; state.HuntPhase = AerialHuntPhase.None;
        }
        public AerialHuntSave CaptureAerialHunt(CreatureAgent actor)
        {
            var state = actor?.FlightState;
            return state == null || state.HuntPhase == AerialHuntPhase.None ? null : new AerialHuntSave
            { phase = state.HuntPhase, carryHome = state.CarryHome, mealReady = state.MealReady,
                remaining = Mathf.Max(0, state.HuntRemaining), landing = state.HuntLanding };
        }
        public bool RestoreAerialHunt(CreatureAgent actor, CreatureAgent prey, AerialHuntSave saved)
        {
            if (!FlightEnabled(actor) || saved == null || !actor.Definition.Flight.swoopHunting
                || !saved.mealReady && (prey == null || !prey.Alive || prey.CapturedBy != null)) return false;
            var state = FlightState(actor); state.Cargo = prey; actor.Prey = prey;
            state.HuntPhase = saved.phase; state.HuntRemaining = saved.remaining;
            state.HuntLanding = saved.landing; state.CarryHome = saved.carryHome; state.MealReady = saved.mealReady;
            if (prey != null) { prey.CapturedBy = actor; prey.ClearMovementPath(); FollowAerialCargo(actor); }
            actor.Activity = saved.phase == AerialHuntPhase.Eating ? CreatureActivity.Feeding : CreatureActivity.CarryingPrey;
            if (saved.phase == AerialHuntPhase.Eating) { actor.Motion.Velocity = Vector3.zero; state.Landed = true; state.Landing = true; }
            else if (saved.phase == AerialHuntPhase.Returning && !PlanAir(actor, saved.landing, true)) { ReleaseAerialCargo(actor); return false; }
            return true;
        }
    }
}
