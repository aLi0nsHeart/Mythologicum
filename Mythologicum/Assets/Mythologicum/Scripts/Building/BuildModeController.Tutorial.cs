using System.Linq;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        public TutorialController Tutorial { get; private set; }
        private TutorialSave loadingTutorial;
        private bool startingTutorial;

        internal bool TutorialGoalMet(TutorialStep step, TutorialSave state, TutorialDefinition settings)
        {
            var camera = GetComponent<IsometricCameraController>();
            var animals = creatureWorld.Agents.Where(a => a != null && a.Alive && !a.ExternallyControlled
                && (string.IsNullOrEmpty(step.species) || a.Definition.name == step.species));
            switch (step.goal)
            {
                case TutorialGoal.Briefing: return true;
                case TutorialGoal.MoveCamera: return state.hasCameraBaseline && Vector3.Distance(camera.SavedFocus, state.cameraFocus) >= settings.cameraMoveDistance;
                case TutorialGoal.RotateCamera: return state.hasCameraBaseline && Mathf.Abs(Mathf.DeltaAngle(state.cameraHeading, camera.SavedYaw)) >= settings.cameraRotateDegrees;
                case TutorialGoal.ZoomCamera: return state.hasCameraBaseline && Mathf.Abs(camera.SavedZoom - state.cameraZoom) >= settings.cameraZoomDistance;
                case TutorialGoal.PlaceBuilding: return buildingConstruction.Network.Records.Count(b => b.Footprint.Definition.kind == step.building) >= step.quantity;
                case TutorialGoal.OpenBuilding: return buildingConstruction.Network.Records.Count(b => b.IsOpen && b.Footprint.Definition.kind == step.building) >= step.quantity;
                case TutorialGoal.HireStaff: return staffWorld.Staff.Count(w => w.Actor.Alive && w.Role == step.role) >= step.quantity;
                case TutorialGoal.ResearchTechnology: return Progression.Completed(step.technology);
                case TutorialGoal.AssignCreatureStudy: return buildingConstruction.Network.Records.Any(b => b.IsOpen && b.HiredCount > 0
                    && b.Footprint.Definition.kind == BuildingKind.ResearchCentre && staffWorld.ResearchTarget(b)?.name == step.species);
                case TutorialGoal.PrepareEnclosure: return enclosureMap.Records.Any(e => TutorialEnclosureReady(e, step, settings));
                case TutorialGoal.AddStaffAccess: return enclosureMap.Records.Any(e => TutorialEnclosureReady(e, step, settings) && e.HasStaffAccess);
                case TutorialGoal.AddHabitat: return enclosureMap.Records.Any(e => TutorialHabitatReady(e, step, settings));
                case TutorialGoal.LaunchExpedition: return Progression.Missions.Any(m => m.region == step.region) || Progression.Stock(step.species) > 0
                    || Deliveries.Deliveries.Any(d => d.Definition.name == step.species) || animals.Any();
                case TutorialGoal.AcquireCreature: return Progression.Stock(step.species) > 0 || Deliveries.Deliveries.Any(d => d.Definition.name == step.species) || animals.Any();
                case TutorialGoal.DeliverCreature: return animals.Count(a => a.CarriedBy == null && TutorialHabitatReady(enclosureMap.At(a.Cell), step, settings)) >= step.quantity;
                case TutorialGoal.InspectCreature: return creatureInspection.Selected != null && creatureInspection.InfoRoot.activeInHierarchy
                    && (string.IsNullOrEmpty(step.species) || creatureInspection.Selected.Definition.name == step.species);
                case TutorialGoal.InspectVisitor: return visitorPresentation.InfoRoot.activeInHierarchy;
                case TutorialGoal.ReadEncyclopedia: return encyclopedia.IsOpen && encyclopedia.SelectedSpecies != null
                    && (string.IsNullOrEmpty(step.species) || encyclopedia.SelectedSpecies.name == step.species);
                case TutorialGoal.SedateCreature:
                    var sedated = animals.FirstOrDefault(a => a.IsSedated && a.CarriedBy == null);
                    if (sedated == null) return false;
                    state.relocationOrigin = sedated.transform.position; state.hasRelocationOrigin = true; return true;
                case TutorialGoal.OrderRelocation:
                    var moving = animals.FirstOrDefault(a => a.MoveRequestedDestination.HasValue
                        && TutorialHabitatReady(enclosureMap.At(a.MoveRequestedDestination.Value), step, settings)
                        && (!state.hasRelocationOrigin || a.MoveRequestedDestination.Value != grid.WorldToCell(state.relocationOrigin)));
                    if (moving == null) return false;
                    if (!state.hasRelocationOrigin) { state.relocationOrigin = moving.transform.position; state.hasRelocationOrigin = true; }
                    state.relocationDestination = moving.MoveRequestedDestination.Value; state.hasRelocationDestination = true; return true;
                case TutorialGoal.FinishRelocation: return state.hasRelocationDestination && animals.Any(a => a.CarriedBy == null && a.TransportRig == null
                    && !a.MoveRequestedDestination.HasValue && a.Cell == state.relocationDestination);
                case TutorialGoal.OpenManagement: return parkManagement.IsOpen;
                default: return false;
            }
        }
        private bool TutorialEnclosureReady(EnclosureRecord enclosure, TutorialStep step, TutorialDefinition settings)
        {
            if (enclosure == null || !enclosure.IsSecured || enclosure.Environment.Area < settings.minimumEnclosureArea) return false;
            var species = Species(step.species);
            if (species == null || !species.canClimbWoodenFences) return true;
            foreach (var edge in fences.Layout.Edges)
                if (enclosure.Cells.Contains(edge.CellA) != enclosure.Cells.Contains(edge.CellB))
                    if (fences.Layout.CanClimb(edge)) return false;
            return true;
        }
        private bool TutorialHabitatReady(EnclosureRecord enclosure, TutorialStep step, TutorialDefinition settings)
        {
            var species = Species(step.species);
            return species != null && TutorialEnclosureReady(enclosure, step, settings) && enclosure.HasStaffAccess
                && enclosure.Environment.OpenArea >= species.minimumSpace && enclosure.Environment.TreeCount >= species.requiredTrees
                && waterTroughs.Records.Any(t => t.Stock > 0 && enclosure.Cells.Contains(t.Cell))
                && buildingConstruction.Network.Records.Any(b => b.Footprint.Definition.kind == BuildingKind.GoatDispenser
                    && b.IsOpen && enclosure.Cells.Contains(b.Footprint.Anchor));
        }
    }
}
