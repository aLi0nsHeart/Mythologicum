using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public enum CreatureTravelMedium { Ground, Amphibious, Water, Air }
    [Flags] public enum CreaturePassage { None = 0, Climb = 1, Phase = 2, Burrow = 4, Break = 8, Drop = 16, ScaleCliff = 32 }
    public enum CreaturePathResult { Complete, Pending, Unreachable }

    /// <summary>Navigation capabilities in metres; no construction coordinates or behaviour state.</summary>
    public readonly struct CreatureTravelProfile : IEquatable<CreatureTravelProfile>
    {
        public readonly CreatureTravelMedium Medium;
        public readonly float Radius, MinimumWaterDepth;
        public readonly CreatureDefinition Species;
        // Only this tree's upper crown is accessible for nesting and takeoff.
        public readonly Vector3? NestBase;
        public CreatureTravelProfile(CreatureTravelMedium medium, float radius, float minimumWaterDepth,
            CreatureDefinition species = null, Vector3? nestBase = null)
        { Medium = medium; Radius = radius; MinimumWaterDepth = minimumWaterDepth; Species = species; NestBase = nestBase; }
        public bool Equals(CreatureTravelProfile other) => Medium == other.Medium && Radius == other.Radius
            && MinimumWaterDepth == other.MinimumWaterDepth && Species == other.Species && NestBase.Equals(other.NestBase);
        public override bool Equals(object obj) => obj is CreatureTravelProfile other && Equals(other);
        public override int GetHashCode() => ((int)Medium * 397 ^ Radius.GetHashCode()) * 397
            ^ MinimumWaterDepth.GetHashCode() ^ (Species == null ? 0 : Species.GetInstanceID()) ^ NestBase.GetHashCode();
    }

    /// <summary>A physical passage with world-space entry and exit. The world adapter owns its opaque identity.</summary>
    public sealed class CreaturePassageLink
    {
        public object Identity { get; }
        public Vector3 Entry { get; }
        public Vector3 Exit { get; }
        public CreaturePassage Passage { get; }
        public bool IsCliff => Passage == CreaturePassage.Drop || Passage == CreaturePassage.ScaleCliff;
        public CreaturePassageLink(object identity, Vector3 entry, Vector3 exit, CreaturePassage passage)
        { Identity = identity; Entry = entry; Exit = exit; Passage = passage; }
    }
    public readonly struct CreatureWaypoint
    {
        public readonly Vector3 Position;
        public readonly CreaturePassageLink Passage;
        public CreatureWaypoint(Vector3 position, CreaturePassageLink passage = null)
        { Position = position; Passage = passage; }
    }

    /// <summary>World-space route with a cursor. Advancing never shifts the remaining list.</summary>
    public sealed class CreatureMotionPath
    {
        private readonly List<CreatureWaypoint> points = new List<CreatureWaypoint>();
        private int cursor;
        public int Count => points.Count - cursor;
        public CreatureWaypoint this[int index] => points[cursor + index];
        public void Clear() { points.Clear(); cursor = 0; }
        public void Replace(IReadOnlyList<CreatureWaypoint> route)
        { Clear(); for (int i = 0; i < route.Count; i++) points.Add(route[i]); }
        public void Append(IReadOnlyList<CreatureWaypoint> route)
        { for (int i = 1; i < route.Count; i++) points.Add(route[i]); }
        public void Advance()
        { if (Count > 0) cursor++; if (cursor == points.Count) Clear(); }
    }
    public sealed class CreatureMotion
    {
        internal float AvoidanceAfter;
        internal Vector3 AvoidanceCorrection;
        internal Vector3 ShorelineVisualOffset;
        internal float ShorelineBlendRemaining;
        internal Quaternion TraversalFacingStart;
        public Vector3 Velocity { get; internal set; }
        public float Speed => Velocity.magnitude;
        public Vector3 SteeringTarget { get; internal set; }
        public float DesiredSpeed { get; internal set; }
        internal float RequestedSpeed;
        internal float ImpactRemaining, VisualImpactRemaining;
        internal Vector3 ImpactNormal, OriginalVisualScale;
        internal bool ImpactVisualApplied;
        internal int WanderContinuations;
        internal bool ContinuationChecked;
        internal CreatureAgent TrackedPrey;
        internal bool PursuitActive;
        internal float PursuitAfter;
        internal bool ProgressObserved, Recovering, AwaitingSurface;
        internal float ProgressCheckAt, ProgressAt, ProgressRemaining;
        internal Vector3 ProgressPosition;
        internal Vector3? ProgressGoal, LastRequestedGoal, RecoveryGoal;
        internal Vector2Int RecoveryResource;
        internal bool RecoveryWalkingOnly;
        internal float RecoveryUntil;
        internal float RecoveryBestRemaining;
        public int RecoveryAttempts { get; internal set; }
        public readonly ActorRecovery CrowdRecovery = new ActorRecovery();
        internal CreatureOverlapEscape OverlapEscape;
        internal readonly List<Vector3> BlockedGoals = new List<Vector3>();
        internal readonly List<float> BlockedUntil = new List<float>();
        public readonly CreatureMotionPath Path = new CreatureMotionPath();
        public Vector3? Destination { get; internal set; }
        public CreaturePathResult Result { get; internal set; }
        public int Revision { get; internal set; } = -1;
        public float ReplanAfter { get; internal set; }
        public CreaturePassage Permissions { get; internal set; }
        public bool RequestWalkingOnly { get; internal set; }
        public Vector3 TraversalStart, TraversalEnd;
        internal float CliffTime, CliffDuration;
        internal int CliffTerrainRevision, CliffFenceRevision;
        public CreaturePassageLink ActivePassage { get; internal set; }
        public void Clear()
        { Path.Clear(); Destination = null; ActivePassage = null; PursuitActive = false; TrackedPrey = null;
            // CrowdRecovery observes actual movement across replans/retargets. The
            // owning mover resets it on idle, sedation or scripted pose control.
            OverlapEscape = null;
            AvoidanceAfter = 0; AvoidanceCorrection = Vector3.zero;
            Recovering = ProgressObserved = false; LastRequestedGoal = RecoveryGoal = null; RecoveryAttempts = 0; }
    }

    public interface ICreaturePathfinder
    {
        int Revision { get; }
        CreaturePathResult FindPath(CreatureTravelProfile profile, Vector3 start, Vector3 destination,
            CreaturePassage permissions, List<CreatureWaypoint> result);
        bool CanTravel(CreatureTravelProfile profile, Vector3 from, Vector3 to);
    }
}
