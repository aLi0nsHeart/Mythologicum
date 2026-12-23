using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class CrowdAvoidanceSettings
    {
        public bool enabled = true;
        [Min(.05f)] public float refreshSeconds = .12f;
        [Min(.1f), Tooltip("Minimum local query distance in metres; large bodies and fast approaches automatically extend this.")]
        public float range = 3;
        [Range(0, 2)] public float strength = .8f;
        [Min(0)] public float padding = .12f;
        [Range(.05f, 2)] public float anticipationSeconds = .65f;
        [Range(8, 256), Tooltip("Hard cap on candidate bodies inspected per query, even in a dense crowd.")]
        public int candidateBudget = 96;
    }

    /// <summary>Reusable metre-space buckets, unrelated to construction tiles. No per-query allocations or physics searches.</summary>
    public sealed class CrowdAvoidance
    {
        private struct Body
        {
            internal CreatureAgent Actor;
            internal Vector3 Position, Velocity;
            internal float Radius;
            internal int Id;
        }
        private const float BucketSize = 4;
        private readonly Dictionary<Vector2Int, List<Body>> buckets = new Dictionary<Vector2Int, List<Body>>();
        private readonly Stack<List<Body>> pool = new Stack<List<Body>>();
        private float largestRadius;
        public int LastCandidates { get; private set; }
        public static float Radius(CreatureAgent actor)=>actor.DrivingTransport!=null?actor.DrivingTransport.AvoidanceRadius:PersonRadius(actor);
        public static float PersonRadius(CreatureAgent actor) => Mathf.Max(.12f,
            Mathf.Max(actor.Definition.bodyScale.x, actor.Definition.bodyScale.z) * .5f);
        private static Vector2Int Key(Vector3 point) => new Vector2Int(Mathf.FloorToInt(point.x / BucketSize), Mathf.FloorToInt(point.z / BucketSize));
        private static bool Included(CreatureAgent actor) => actor != null && actor.Alive && !actor.IsUnderground && !actor.SafetySheltered
            && actor.CapturedBy == null && actor.CarriedBy == null && !actor.AttractionPoseControlled;
        public void Rebuild(IReadOnlyList<CreatureAgent> actors)
        {
            foreach (var list in buckets.Values) { list.Clear(); pool.Push(list); }
            buckets.Clear(); largestRadius = 0;
            for (int i = 0; i < actors.Count; i++)
            {
                var actor = actors[i]; if (!Included(actor)) continue;
                var position = actor.transform.position; var key = Key(position);
                if (!buckets.TryGetValue(key, out var list)) buckets.Add(key, list = pool.Count > 0 ? pool.Pop() : new List<Body>());
                float radius = Radius(actor); largestRadius = Mathf.Max(largestRadius, radius);
                list.Add(new Body { Actor = actor, Position = position, Velocity = actor.Motion.Velocity, Radius = radius, Id = actor.GetInstanceID() });
            }
        }
        public Vector3 Correction(CreatureAgent actor, Vector3 velocity, CrowdAvoidanceSettings settings, bool volume, int passingSide=1,CreatureAgent ignore=null)
        {
            LastCandidates = 0;
            if (settings == null || !settings.enabled || settings.strength <= 0 || !Included(actor)) return Vector3.zero;
            Vector3 position = actor.transform.position;
            float radius = Radius(actor), range = Mathf.Max(settings.range,
                radius + largestRadius + settings.padding + velocity.magnitude * settings.anticipationSeconds * 2);
            // Visit the actor's bucket first, then expanding rings, so the budget favours nearby bodies.
            int rings = Mathf.CeilToInt(range / BucketSize); var center = Key(position);
            Vector3 correction = Vector3.zero;
            for (int ring = 0; ring <= rings; ring++)
            for (int x = -ring; x <= ring; x++)
            for (int z = -ring; z <= ring; z++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring || !buckets.TryGetValue(center + new Vector2Int(x, z), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (LastCandidates >= Mathf.Clamp(settings.candidateBudget, 8, 256)) return Vector3.ClampMagnitude(correction, 1) * settings.strength;
                    LastCandidates++;
                    var other = list[i];
                    if (other.Actor == actor || other.Actor==ignore || !Included(other.Actor) || actor.Prey == other.Actor || other.Actor.Prey == actor) continue;
                    Vector3 delta = position - other.Position;
                    float spacing = radius + other.Radius + Mathf.Max(0, settings.padding);
                    // Floors, tunnels, perches and different swimming depths are not the same crowd.
                    if (!volume && Mathf.Abs(delta.y) > Mathf.Max(.6f, spacing)) continue;
                    if (!volume) delta.y = 0;
                    if (delta.sqrMagnitude > range * range) continue;
                    Vector3 relative = velocity - other.Velocity; if (!volume) relative.y = 0;
                    float approach = relative.sqrMagnitude > .001f
                        ? Mathf.Clamp(-Vector3.Dot(delta, relative) / relative.sqrMagnitude, 0, settings.anticipationSeconds) : 0;
                    Vector3 closest = delta + relative * approach;
                    float distance = delta.magnitude, near = closest.magnitude;
                    if (distance < spacing)
                    {
                        Vector3 away = distance > .001f ? delta / distance
                            : (actor.GetInstanceID() < other.Id ? Vector3.right : Vector3.left);
                        correction += away * (1 - distance / spacing);
                    }
                    // Someone standing still should make space on contact, not orbit
                    // a passing pedestrian in anticipation of a possible collision.
                    if (velocity.sqrMagnitude < .0001f || approach <= .01f || near >= spacing) continue;
                    // Keep a consistent passing side; visitors may switch it after a stall.
                    var side = Vector3.Cross(Vector3.up, velocity.normalized)*(passingSide<0?-1:1);
                    if (side.sqrMagnitude < .01f) side = actor.GetInstanceID() < other.Id ? Vector3.right : Vector3.left;
                    // Begin a meaningful turn at the look-ahead boundary. A force that
                    // starts at zero leaves momentum-driven bodies reacting too late.
                    float urgency = .5f + .5f * (1 - approach / (settings.anticipationSeconds + .01f));
                    correction += side.normalized * (1 - near / spacing) * urgency;
                }
            }
            return Vector3.ClampMagnitude(correction, 1) * settings.strength;
        }
        public static Vector3 Direction(Vector3 direction, Vector3 correction)
            => direction.sqrMagnitude < .00001f ? direction : (direction.normalized + correction) * direction.magnitude;

        // Visitors have no momentum kernel. A short swept-disc slide supplies a final guard
        // against crossing bodies between steering refreshes, without changing their tile route.
        public Vector3 ConstrainStep(CreatureAgent actor, Vector3 from, Vector3 proposed, CrowdAvoidanceSettings settings,CreatureAgent ignore=null)
        {
            if (settings == null || !settings.enabled) return proposed;
            float radius = Radius(actor), range = radius + largestRadius + settings.padding;
            int rings = Mathf.CeilToInt(range / BucketSize), inspected = 0; var center = Key(from);
            for (int ring = 0; ring <= rings; ring++)
            for (int x = -ring; x <= ring; x++)
            for (int z = -ring; z <= ring; z++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring || !buckets.TryGetValue(center + new Vector2Int(x, z), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (inspected++ >= Mathf.Clamp(settings.candidateBudget, 8, 256)) return proposed;
                    var other = list[i];
                    if (other.Actor == actor || other.Actor==ignore || !Included(other.Actor) || actor.Prey == other.Actor || other.Actor.Prey == actor) continue;
                    Vector3 offset = from - other.Actor.transform.position;
                    float spacing = radius + other.Radius; // Soft padding belongs to steering, not hard contact.
                    if (Mathf.Abs(offset.y) > Mathf.Max(.6f, spacing)) continue;
                    offset.y = 0; Vector3 step = proposed - from; step.y = 0;
                    if (step.sqrMagnitude < .0000000001f) continue;
                    if(offset.sqrMagnitude<spacing*spacing) {
                        // Allow an existing overlap to separate without allowing an
                        // inward step to deepen it (for example after path-edge clamping).
                        if(offset.sqrMagnitude>.000001f&&Vector3.Dot(offset,step)<0) {
                            var outward=offset.normalized;var tangent=Vector3.ProjectOnPlane(step,outward);
                            proposed.x=from.x+tangent.x;proposed.z=from.z+tangent.z;
                        }
                        continue;
                    }
                    float dot = Vector3.Dot(offset, step), discriminant = dot * dot - step.sqrMagnitude * (offset.sqrMagnitude - spacing * spacing);
                    if (dot >= 0 || discriminant < 0) continue;
                    float hit = (-dot - Mathf.Sqrt(discriminant)) / step.sqrMagnitude;
                    if (hit < 0 || hit > 1) continue;
                    var normal = (offset + step * hit).normalized;
                    var slide = Vector3.ProjectOnPlane(step * (1 - hit), normal);
                    var delta = step * Mathf.Max(0, hit - .01f) + slide;
                    proposed.x = from.x + delta.x; proposed.z = from.z + delta.z;
                }
            }
            return proposed;
        }
    }
}
