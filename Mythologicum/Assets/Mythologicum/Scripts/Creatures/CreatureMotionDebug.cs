#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mythologicum
{
    /// <summary>Game-view movement preview. Entire implementation is absent from players.</summary>
    public sealed class CreatureMotionDebug : MonoBehaviour
    {
        private sealed class Display
        {
            internal LineRenderer Curve, Steering, Destination;
            internal readonly Vector3[] Points = new Vector3[21];
        }
        private readonly List<Display> displays = new List<Display>();
        private CreatureWorld world;
        private CreatureSimulationDefinition settings;
        private Camera view;
        private Material material;
        private float refreshAt;
        internal void Initialize(CreatureWorld owner, Camera camera, CreatureSimulationDefinition tuning)
        {
            world = owner; view = camera; settings = tuning;
            DeveloperMode.Changed += Changed; Changed(DeveloperMode.Enabled);
        }
        private void Changed(bool value)
        {
            enabled = value; refreshAt = 0;
            if (!value) foreach (var display in displays) Show(display, false);
        }
        private void LateUpdate()
        {
            if (world == null || !DeveloperMode.Enabled || Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + Mathf.Max(.05f, settings.movementDebugRefreshSeconds);
            int count = 0;
            foreach (var actor in world.Agents)
            {
                if (actor == null || !actor.Alive || actor.ExternallyControlled || actor.IsSedated || actor.CarriedBy != null
                    || actor.CapturedBy != null || actor.Motion.ActivePassage != null
                    || (actor.Motion.Path.Count == 0 && actor.Motion.Speed < .01f && !actor.PounceState.Active)) continue;
                if (view != null && (actor.transform.position - view.transform.position).sqrMagnitude > settings.movementDebugDistance * settings.movementDebugDistance) continue;
                if (count >= Mathf.Max(1, settings.movementDebugMaximumActors)) break;
                if (count == displays.Count) displays.Add(CreateDisplay());
                var display = displays[count++]; Show(display, true);
                int length = world.PredictMotion(actor, display.Points);
                display.Curve.positionCount = length;
                for (int i = 0; i < length; i++) display.Curve.SetPosition(i, display.Points[i] + Vector3.up * .12f);
                Mark(display.Steering, actor.Motion.SteeringTarget, .18f);
                display.Destination.enabled = actor.Motion.Destination.HasValue;
                if (actor.Motion.Destination.HasValue) Mark(display.Destination, actor.Definition.Flight.canFly ? actor.Motion.Destination.Value : world.ProjectAquaticPosition(actor, actor.Motion.Destination.Value),
                    Mathf.Max(.25f, actor.Definition.bodyScale.x * .5f));
            }
            for (int i = count; i < displays.Count; i++) Show(displays[i], false);
        }
        private Display CreateDisplay()
        {
            if (material == null)
            {
                material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
                material.hideFlags = HideFlags.HideAndDontSave;
            }
            return new Display { Curve = Line("Predicted movement", settings.movementDebugCurveColor),
                Steering = Line("Steering target", settings.movementDebugCurveColor),
                Destination = Line("Behaviour destination", settings.movementDebugGoalColor) };
        }
        private LineRenderer Line(string label, Color color)
        {
            var item = new GameObject(label) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(transform, false);
            var line = item.AddComponent<LineRenderer>(); line.sharedMaterial = material;
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = settings.movementDebugLineWidth;
            line.useWorldSpace = true; line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            line.numCapVertices = 2; return line;
        }
        private static void Mark(LineRenderer line, Vector3 center, float radius)
        {
            center.y += .15f; line.positionCount = 17;
            for (int i = 0; i < 17; i++)
            {
                float angle = i * Mathf.PI / 8;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
            }
        }
        private static void Show(Display display, bool visible)
        { display.Curve.enabled = display.Steering.enabled = display.Destination.enabled = visible; }
        private void OnDestroy()
        {
            DeveloperMode.Changed -= Changed;
            if (material != null) Destroy(material);
        }
    }
}
#endif
