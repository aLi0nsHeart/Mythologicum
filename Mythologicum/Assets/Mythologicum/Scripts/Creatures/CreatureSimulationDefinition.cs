using UnityEngine;

namespace Mythologicum
{
    /// <summary>Park-wide creature limits and shared food/transport tuning; species needs remain on CreatureDefinition.</summary>
    [CreateAssetMenu(menuName = "Mythologicum/Creature simulation settings", fileName = "SimulationSettings")]
    public sealed class CreatureSimulationDefinition : ScriptableObject
    {
        private static CreatureSimulationDefinition current;
        public static CreatureSimulationDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<CreatureSimulationDefinition>("Creatures/SimulationSettings");
                if (current == null)
                {
                    current = CreateInstance<CreatureSimulationDefinition>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }

        [Header("Population and placement")]
        [Min(1), Tooltip("Maximum number of living animals (including feeder prey), staff and delivery actors. Visitors use their separate admission capacity in DefaultVisitors.")]
        public int populationLimit = 100;
        [Min(0f), Tooltip("Minimum separation from another living actor when spawning or relocating, as a fraction of a grid tile.")]
        public float placementSpacingTiles = .7f;
        [Header("Shared interaction positions")]
        public InteractionSpotSettings interactionSpots=new InteractionSpotSettings();
        [Header("Stuck actor recovery (creatures, visitors and staff)")]
        public ActorRecoverySettings actorRecovery = new ActorRecoverySettings();
        [Header("Inspection (does not change physical collision)")]
        [Min(0),Tooltip("Extra clickable screen pixels around actor bounds at 1080p. Scales with screen height.")]
        public float inspectionPaddingPixels=14;

        [Header("World-space creature navigation")]
        [Min(.05f), Tooltip("Smallest physical clearance radius, in metres, for the creature navigation mesh.")]
        public float navigationMinimumRadius = .15f;
        [Min(.05f), Tooltip("Share navigation meshes between creatures in radius bands of this many metres.")]
        public float navigationRadiusBand = .25f;
        [Min(.02f), Tooltip("Navigation bake voxel size in metres. Smaller values preserve narrower passages.")]
        public float navigationVoxelSize = .1f;
        [Min(.01f), Tooltip("Distance in metres at which a route waypoint is reached.")]
        public float navigationArrivalDistance = .04f;
        [Min(.05f), Tooltip("Wait this many real-time seconds after construction edits before starting a background navigation rebuild.")]
        public float navigationRebuildDelay = .15f;
        [Min(.05f), Tooltip("Simulation seconds between retries while a route is waiting for a bake or blocked by an edit.")]
        public float navigationReplanSeconds = .3f;
        [Min(.05f), Tooltip("Maximum spacing in metres between terrain/footprint samples in a creature sight ray.")]
        public float navigationSightSpacing = .5f;
        [Min(.01f), Tooltip("A moving destination must change by this many metres before replacing a usable route.")]
        public float navigationDestinationTolerance = .25f;
        [Min(.1f), Tooltip("Maximum distance in metres to project an interaction destination onto its reachable navigation surface.")]
        public float navigationProjectionDistance = .6f;
        [Min(0), Tooltip("Extra baked obstacle clearance in metres, compensating for voxel rounding at corners.")]
        public float navigationClearancePadding = .1f;
        [Min(.5f), Tooltip("Simulation seconds without route progress before trying a new approach.")]
        public float navigationStuckSeconds = 3;
        [Min(.02f)] public float navigationProgressDistance = .15f;
        [Min(.1f)] public float navigationRecoveryCheckSeconds = .25f;
        [Min(.2f), Tooltip("Maximum local back-off distance in metres. Every step still respects obstacles and fences.")]
        public float navigationBackoffDistance = 2;
        [Min(1), Tooltip("Temporarily ignore a destination that remains blocked after replanning and backing away.")]
        public float navigationBlockedGoalSeconds = 8;

        [Header("Developer movement display (Editor only)")]
        [Min(1)] public int movementDebugMaximumActors = 24;
        [Min(5)] public float movementDebugDistance = 80;
        [Min(.05f)] public float movementDebugRefreshSeconds = .15f;
        [Min(.005f)] public float movementDebugLineWidth = .045f;
        public Color movementDebugCurveColor = new Color(.15f, .9f, 1);
        public Color movementDebugGoalColor = new Color(1, .7f, .1f);

        [HideInInspector, Min(0f), Tooltip("Legacy value. Food-plant regrowth is now configured per item in DefaultDecorations.")]
        public float grassRegrowthSeconds = 20f;

        [Header("Transport and removal")]
        [Min(.1f), Tooltip("Maximum distance in metres between a zookeeper and a sedated creature before pickup.")]
        public float carryPickupRange = 2.5f;
        [Min(0f), Tooltip("Seconds a corpse remains visible after death caused by staff or another external strike.")]
        public float corpseSeconds = 3f;
        [Min(0f), Tooltip("Extra seconds a killed prey remains visible after the predator's feeding animation.")]
        public float corpseAfterFeedingSeconds = 1f;

        private void OnValidate()
        {
            populationLimit = Mathf.Max(1, populationLimit);
            navigationMinimumRadius = Mathf.Max(.05f, navigationMinimumRadius);
            navigationRadiusBand = Mathf.Max(.05f, navigationRadiusBand);
            navigationVoxelSize = Mathf.Max(.02f, navigationVoxelSize);
            navigationArrivalDistance = Mathf.Max(.005f, navigationArrivalDistance);
            navigationRebuildDelay = Mathf.Max(.05f, navigationRebuildDelay);
            navigationReplanSeconds = Mathf.Max(.05f, navigationReplanSeconds);
            navigationSightSpacing = Mathf.Max(.05f, navigationSightSpacing);
            navigationDestinationTolerance = Mathf.Max(.01f, navigationDestinationTolerance);
            navigationProjectionDistance = Mathf.Max(.1f, navigationProjectionDistance);
            navigationClearancePadding = Mathf.Max(0, navigationClearancePadding);
            navigationStuckSeconds = Mathf.Max(.5f, navigationStuckSeconds);
            navigationProgressDistance = Mathf.Max(.02f, navigationProgressDistance);
            navigationRecoveryCheckSeconds = Mathf.Max(.1f, navigationRecoveryCheckSeconds);
            navigationBackoffDistance = Mathf.Max(.2f, navigationBackoffDistance);
            navigationBlockedGoalSeconds = Mathf.Max(1, navigationBlockedGoalSeconds);
            movementDebugMaximumActors = Mathf.Clamp(movementDebugMaximumActors, 1, 200);
            movementDebugDistance = Mathf.Max(5, movementDebugDistance);
            movementDebugRefreshSeconds = Mathf.Max(.05f, movementDebugRefreshSeconds);
            movementDebugLineWidth = Mathf.Max(.005f, movementDebugLineWidth);
            placementSpacingTiles = Mathf.Max(0, placementSpacingTiles);
            grassRegrowthSeconds = Mathf.Max(0, grassRegrowthSeconds);
            carryPickupRange = Mathf.Max(.1f, carryPickupRange);
            corpseSeconds = Mathf.Max(0, corpseSeconds);
            corpseAfterFeedingSeconds = Mathf.Max(0, corpseAfterFeedingSeconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
