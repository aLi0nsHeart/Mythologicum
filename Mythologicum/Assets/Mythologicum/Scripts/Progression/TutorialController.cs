using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Mythologicum
{
    [Serializable] public sealed class TutorialSave
    {
        public string step;
        public bool finished, briefingDismissed, hasCameraBaseline, hasRelocationOrigin, hasRelocationDestination;
        public Vector3 cameraFocus, relocationOrigin;
        public float cameraHeading, cameraZoom;
        public Vector2Int relocationDestination;
        public List<string> completed = new List<string>();
        public TutorialSave Copy() { var copy = (TutorialSave)MemberwiseClone(); copy.completed = new List<string>(completed); return copy; }
    }

    /// <summary>One tutorial director; gameplay checks live in the park adapter, presentation owns no simulation logic.</summary>
    public sealed class TutorialController : MonoBehaviour
    {
        public static bool NewGameRequested { get; set; }
        public TutorialSave State { get; private set; }
        public TutorialDefinition Definition { get; private set; }
        public TutorialPresentation View { get; private set; }
        private TutorialStep[] steps;
        public TutorialStep Current => steps.FirstOrDefault(s => s.id == State.step);
        private BuildModeController park;
        private float nextCheck;
        private int language = -1;
        private int controlsRevision = -1;
        public static TutorialController Attach(BuildModeController park, TutorialSave saved)
        {
            var definition = TutorialDefinition.Current;
            if (definition == null || definition.steps == null || definition.steps.Length == 0)
                throw new InvalidOperationException(Loc.Text("tutorial.missing_definition"));
            Validate(saved);
            var director = park.gameObject.AddComponent<TutorialController>();
            director.park = park; director.Definition = definition;
            director.steps = definition.steps.Where(step => string.IsNullOrEmpty(step.species) ||
                park.IsActiveSpecies(step.species)).ToArray();
            director.State = saved?.Copy() ?? new TutorialSave { step = definition.steps[0].id };
            if (director.Current == null && !director.State.finished)
            {
                int previous = Array.FindIndex(definition.steps, s => s.id == director.State.step);
                var next = definition.steps.Skip(previous+1).FirstOrDefault(s =>
                    director.steps.Contains(s) && !director.State.completed.Contains(s.id));
                director.State.finished = next == null;
                director.State.step = next?.id ?? "";
                director.State.briefingDismissed = false;
            }
            director.View = TutorialPresentation.Create(SceneTransition.GameplayCanvas, definition, director.Continue, director.Review, director.RequestEnd);
            director.Refresh(); return director;
        }
        public static void Validate(TutorialSave saved)
        {
            if (saved == null) return;
            if (saved.step == null || saved.step.Length > 128 || saved.completed == null || saved.completed.Count > 256
                || saved.completed.Any(id => string.IsNullOrEmpty(id) || id.Length > 128)
                || saved.completed.Distinct(StringComparer.Ordinal).Count() != saved.completed.Count
                || !Finite(saved.cameraHeading) || !Finite(saved.cameraZoom) || !Finite(saved.cameraFocus)
                || !Finite(saved.relocationOrigin)) throw new InvalidDataException(Loc.Text("tutorial.invalid_save"));
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        private void Update()
        {
            if (park == null || !park.IsReady || SceneTransition.IsLoading) return;
            View.SetVisible(!State.finished && !park.ManagementOpen && !GameSaveMenu.IsOpen);
            if (State.finished || GameSaveMenu.IsOpen) return;
            if (!State.hasCameraBaseline) {
                var camera = park.GetComponent<IsometricCameraController>();
                State.cameraFocus = camera.SavedFocus; State.cameraHeading = camera.SavedYaw; State.cameraZoom = camera.SavedZoom; State.hasCameraBaseline = true;
            }
            if (language != Loc.Revision || controlsRevision != GameInput.Revision) Refresh();
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + Mathf.Max(.1f, Definition.checkInterval);
            if (State.briefingDismissed && Current != null && park.TutorialGoalMet(Current, State, Definition)) Advance();
        }
        public void Continue()
        {
            if (State.finished || Current == null) return;
            State.briefingDismissed = true;
            if (Current.goal == TutorialGoal.Briefing) Advance(); else Refresh();
        }
        public void Review() { if (State.finished) return; State.briefingDismissed = false; Refresh(); }
        private void Advance()
        {
            if (!State.completed.Contains(State.step)) State.completed.Add(State.step);
            int index = Array.FindIndex(steps, s => s.id == State.step) + 1;
            if (index >= steps.Length) { Finish(); return; }
            State.step = steps[index].id; State.briefingDismissed = false; Refresh();
        }
        private void Refresh()
        {
            ApplyGuidance();
            language = Loc.Revision;
            controlsRevision = GameInput.Revision;
            if (View != null && Current != null) View.Show(Current, !State.briefingDismissed,
                steps.Count(s => State.completed.Contains(s.id)), steps.Length);
            View?.SetVisible(!State.finished && !park.ManagementOpen && !GameSaveMenu.IsOpen);
            if (View != null) View.gameObject.SetActive(!State.finished);
            if (State.finished) enabled = false;
        }
        private void Finish()
        {
            State.finished = true; ApplyGuidance(); View.SetVisible(false); View.gameObject.SetActive(false); enabled = false;
        }
        private void ApplyGuidance()
        {
            park.Personnel.SetTutorialProtection(!State.finished);
            if (State.finished) { park.Progression.GuidedChoices = null; return; }
            var step = Current;
            bool expeditions = step != null && (step.goal == TutorialGoal.LaunchExpedition
                || step.goal == TutorialGoal.AcquireCreature || step.goal == TutorialGoal.DeliverCreature);
            var assignment = expeditions ? steps.LastOrDefault(s => s.goal == TutorialGoal.LaunchExpedition && s.species == step.species) : null;
            park.Progression.GuidedChoices = new GuidedProgressionChoices {
                Technology = step?.goal == TutorialGoal.ResearchTechnology ? step.technology : null,
                StudySpecies = step?.goal == TutorialGoal.AssignCreatureStudy ? step.species : null,
                Region = assignment?.region, Difficulty = expeditions ? Definition.expeditionDifficulty : null,
                MaximumTeams = Mathf.Max(1, Definition.maximumExpeditionTeams)
            };
        }
        private void RequestEnd()
        {
            if (View.GetComponentInChildren<ConfirmationDialog>() != null) return;
            ConfirmationDialog prompt = null;
            prompt = ConfirmationDialog.Create(View.transform, "End tutorial confirmation", "tutorial.end_question",
                () => { Destroy(prompt.gameObject); Finish(); },
                () => Destroy(prompt.gameObject));
        }
        public TutorialSave Capture() => State.Copy();
        private void OnDestroy() { if (View != null) Destroy(View.gameObject); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetSession() => NewGameRequested = false;
    }
}
