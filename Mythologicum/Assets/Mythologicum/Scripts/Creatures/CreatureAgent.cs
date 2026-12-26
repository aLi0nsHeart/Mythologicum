using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public enum CreatureActivity { Wandering, Searching, Hunting, Fleeing, Grazing, Resting, Attacking, Feeding, Dying,
        SeekingSleep, ClimbingTree, Sleeping, DescendingTree, ClimbingFence, FailedClimb, Socializing, Escaping,
        AttackingFence, PhasingFence, Scaring, EnteringGrave, LeavingGrave, Sedated, Carried, FailedPhase,
        EnteringBurrow, LeavingBurrow, BurrowingFence, FailedBurrow, SeekingWater, Drinking, DraggingPrey, DrowningPrey,
        Stalking, Luring, FailedFlight, Ambushing, SeekingLand, Pouncing, Circling, BuildingNest, CarryingPrey, Swooping, Surfacing, ClimbingHighwalk, DescendingHighwalk }

    /// <summary>Individual runtime state. Species rules live in the shared profile asset.</summary>
    public sealed class CreatureAgent : MonoBehaviour
    {
        public CreatureDefinition Definition { get; internal set; }
        public string PersonalityId { get; private set; }
        public CreaturePersonalityTrait Personality { get; private set; } = CreaturePersonalityTrait.Neutral;
        internal void SetPersonality(string id)
        {
            PersonalityId = id;
            Personality = Definition != null && !ExternallyControlled && Definition.individualPersonalities
                && (Definition.tags & CreatureTags.Fish) == 0 ? Definition.PersonalityRules.Resolve(id) : CreaturePersonalityTrait.Neutral;
        }
        public float FearGain => Definition.fearGainPerSecond * CreaturePersonalityDefinition.Multiplier(Personality.fearGain);
        public float FearRecovery => Definition.fearRecoveryPerSecond * CreaturePersonalityDefinition.Multiplier(Personality.fearRecovery);
        public float EscapePressure => CreaturePersonalityDefinition.Multiplier(Personality.escapePressure);
        internal long PerceptionOrder;
        public string CaptureRegion { get; internal set; }
        public string Territory => CreatureTaxonomy.Territory(Definition,CaptureRegion);
        public CreatureVitals Vitals { get; internal set; }
        public Vector2Int Cell { get; internal set; }
        public CreatureActivity Activity { get; internal set; }
        public bool Alive { get; internal set; } = true;
        public bool CountsTowardsParkTotal => Alive && !ExternallyControlled && Health != null && Health.Alive
            && Definition != null && Definition.CountsTowardsParkTotal;
        public bool PredatorDeterrent {get; internal set;}
        public bool SafetySheltered {get; internal set;}
        internal float NoiseFearRate,NoiseRange;
        public CreatureWellbeing Wellbeing { get; internal set; } = new CreatureWellbeing();
        public float AccessibleArea { get; internal set; }
        public int NearbyTrees { get; internal set; }
        public int Companions { get; internal set; }
        public CreatureEnergy Energy { get; internal set; }
        public CreatureHealth Health { get; internal set; }
        public int NearbyGravestones { get; internal set; }
        public float NearbyOpenGroundFraction { get; internal set; }
        public readonly float[] NearbyBiomeFractions = new float[System.Enum.GetValues(typeof(HabitatBiome)).Length];
        public float BiomeSatisfaction { get; internal set; } = 100;
        public float ShelterSatisfaction { get; internal set; } = 100;
        public float ReachableWaterArea { get; internal set; }
        public float WaterSatisfaction { get; internal set; } = 100;
        public float ReachableDryLandArea { get; internal set; }
        public float AquariumExposure { get; internal set; }
        public float InvalidAquaticExposure { get; internal set; }
        internal float LandSearchAfter;
        internal Vector2Int? AmbushCell;
        internal float AmbushReadyAt, AmbushChaseUntil, AmbushRetryAt;
        internal float AmbushCoverSearchAfter;
        internal bool WaterHuntActive;
        internal Vector2Int WaterHuntWaterCell, WaterHuntReleaseCell;
        public bool InBurrow { get; internal set; }
        public bool IsUnderground => InBurrow || Activity == CreatureActivity.BurrowingFence;
        public bool IsSedated { get; internal set; }
        public float SedationRemaining { get; internal set; }
        public CreatureAgent CarriedBy { get; internal set; }
        public CreatureTransportRig TransportRig {get;internal set;}
        internal CreatureTransportRig DrivingTransport;
        public bool RetirementRequested { get; internal set; }
        public bool SedationRequested { get; internal set; }
        public Vector2Int? MoveRequestedDestination { get; internal set; }
        private readonly StatusMessage staffStatus = new StatusMessage();
        public string StaffStatus { get => staffStatus.Value; internal set => staffStatus.Set(value); }
        internal float ScareAfter;
        internal bool ScareSucceeded;
        internal Vector2Int? ScarecrowTarget;
        internal bool ScarePoseActive;
        internal Vector3 ScareBodyScale;
        internal FenceEdge? AttackedFence;
        internal int FenceStrikes;
        public float EscapeChancePerMinute { get; internal set; }
        public float Crowding { get; internal set; }
        private readonly StatusMessage escapeStatus = new StatusMessage("creature.escape.no_escape_intention");
        public string EscapeStatus { get => escapeStatus.Value; internal set => escapeStatus.Set(value); }
        internal void SetEscapeStatus(string id, params object[] arguments) => escapeStatus.Set(id, arguments);
        internal bool EscapeIntent;
        internal float EscapeUntil, EscapeAfter, EscapeCheckTimer;
        internal Vector2Int? EscapeGoal;
        internal FenceEdge? EscapeBarrier;
        internal readonly CreatureExploration Exploration = new CreatureExploration();
        internal bool ExternallyControlled;
        internal ParkBuildingRecord PettingHost;
        internal ParkBuildingRecord AttractionHost;
        internal bool AttractionPoseControlled;
        internal bool AttractionWalking;
        internal float AttractionScareRelief = -1f, AttractionScareCooldown;
        internal bool ExternalResting;
        // Visitors/staff are external controllers and retain their existing path network for now.
        // Autonomous creatures exclusively use Motion; Cell remains a derived habitat/placement lookup.
        internal readonly List<Vector2Int> Route = new List<Vector2Int>();
        public CreatureMotion Motion { get; } = new CreatureMotion();
        internal int MovementWaypointCount => ExternallyControlled ? Route.Count
            : Motion.Path.Count > 0 ? Motion.Path.Count : Motion.Result == CreaturePathResult.Pending && Motion.Destination.HasValue ? 1 : 0;
        internal void ClearMovementPath()
        {
            Motion.Clear();
            if (ExternallyControlled) Route.Clear();
        }
        internal Vector2Int? Goal;
        internal CreatureAgent Threat, Prey;
        internal float DecisionTimer, WanderTimer, GrazeTimer;
        internal float StateTimer, CorpseTimer, PreyLastSeen;
        internal float NeedsTimer;
        internal Vector2Int? LastSeenPreyCell;
        internal Vector3? LastSeenPreyPosition;
        internal Vector3 LastDanger;
        internal bool HasDanger;
        internal CreatureAgent CapturedBy;
        internal Transform Body;
        internal MeshRenderer BodyRenderer;
        internal bool HasVisualModel;
        public int VisualVariant { get; internal set; }
        internal SkinnedMeshRenderer SchoolRenderer;
        internal Animator BodyAnimator;
        internal string AnimationState;
        internal float LastVisualHealth, HitAnimationUntil;
        internal bool WantsSleep;
        internal float SleepRetryAfter;
        internal bool ShelterRetreat;
        internal Vector2Int? ShelterCell;
        public bool HasShelter { get; internal set; }
        internal Vector2Int? SleepTree;
        internal float Elevation, TraversalDuration, TraversalStartElevation, AttemptAfter;
        internal CreatureFlightRuntime FlightState;
        internal CreatureSwimmingRuntime SwimmingState;
        internal readonly CreaturePounceRuntime PounceState = new CreaturePounceRuntime();
        internal float HuntingPerchHeight, HuntingPerchTarget;
        internal float GroundCoverSearchAfter;
        public bool IsAirborne => FlightState != null && !FlightState.Landed && FlightState.Altitude > .05f;
        internal Vector2Int TraversalFrom, TraversalTo;
        internal FenceEdge? AttemptFence;
        internal CreatureAgent SocialPartner;
        internal Vector3 SocialPosition;

        internal ParkBuildingRecord SourceDispenser;
    }
}
