using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Optional amphibious movement, habitat and water-hunting rules shared by species.</summary>
    [Serializable]
    public sealed class CreatureAquaticSettings
    {
        public bool canSwim;
        [Tooltip("Fully aquatic species can occupy actual water only, never dry land or swamp.")]
        public bool waterOnly;
        [Tooltip("Amphibious creature needs reachable dry ground, even when it has plenty of water.")]
        public bool requiresLand;
        [Min(0)] public float minimumDryLandArea = 16;
        [Min(1), Tooltip("Deep-aquarium immersion time before drowning damage begins. Swamp is shallow wetland.")]
        public float maximumAquariumSeconds = 90;
        [Range(.1f,.9f)] public float seekLandAtFraction = .5f;
        [Min(.1f)] public float drowningDamagePerSecond = 6;
        [Min(.1f)] public float landRecoveryPerSecond = 4;
        [Min(.1f)] public float landSearchRetrySeconds = 3;
        [Min(0)] public float invalidHabitatGraceSeconds = 15;
        [Min(.1f)] public float invalidHabitatDamagePerSecond = 10;
        [Tooltip("Amphibious creatures can submerge in swamp. Disable for staff who walk normally across swamp.")]
        public bool swimInSwamp = true;
        [HideInInspector]
        public bool canWadeShallows = true;
        public bool preferWater = true;
        [HideInInspector, Min(.05f)] public float minimumSwimDepth = .3f;
        [Min(.1f)] public float swimSpeed = 3f;
        [Min(.1f)] public float waterSearchRadius = 40f;
        [Min(0f), Tooltip("Nearby reachable swamp or aquarium water area in square metres needed for habitat satisfaction.")]
        public float preferredWaterArea = 48f;
        [Tooltip("Offset from the ordinary body-height origin while swimming, relative to the water surface.")]
        public float swimmingBodyOffset = -.5f;
        public float restingBodyOffset = -.65f;
        [Header("Three-dimensional swimming")]
        public bool swimInThreeDimensions = true;
        [Min(0), Tooltip("Cruising depth below the ordinary surface swimming pose, in metres.")]
        public float cruiseDepth = 2;
        [Min(0)] public float depthVariation = 1;
        [Min(0)] public float bottomClearance = .1f;
        [Min(.1f)] public float riseSpeed = 3;
        [Min(.1f)] public float diveSpeed = 3;
        [Min(.1f)] public float verticalAcceleration = 3;
        [Range(0, 60)] public float maximumPitch = 35;
        [Tooltip("Cruise in loops instead of stopping in open water. Resting still restores energy.")]
        public bool continuousSwimming;
        [Min(.1f), Tooltip("Speed of the SwimSin and SwimCos blend shapes in radians per simulation second.")]
        public float swimCycleRate = 10f;
        [Range(.05f, 1)] public float restingSpeedMultiplier = .4f;
        [Min(.1f)] public float orbitRadius = 4.5f;
        [Min(.05f)] public float arrivalDistance = .25f;
        [Min(.1f)] public float navigationDetourMargin = 6;
        [Range(12, 96)] public int navigationMaximumNodes = 48;
        [Header("Surfacing")]
        public bool breathesAir;
        [Min(1)] public float breathHoldSeconds = 60;
        [Range(.05f, .9f)] public float surfaceAtBreathFraction = .25f;
        [Min(.1f)] public float surfaceSeconds = 2;
        [Tooltip("Extra body submersion in swamp, in metres. Applies only to swimming species.")]
        [Min(0f)] public float swampSubmersion = .7f;
        public bool dragPreyToWater;
        [Header("Shoreline ambush hunting")]
        public bool ambushFromWater;
        [Tooltip("Prefer reachable reed/bush cover over open banks. An open bank remains usable when no cover exists.")]
        public bool preferAmbushCover;
        [Min(.1f)] public float ambushStrikeRange = 3.5f;
        [Min(.1f)] public float ambushChaseDistance = 6;
        [Min(.1f)] public float ambushChaseSeconds = 5;
        [Min(1), Tooltip("Short attack burst during the existing shoreline chase window only. Applies to land and swimming speed; does not increase cruising or dragging speed.")]
        public float ambushRushMultiplier = 1.6f;
        [Min(0)] public float ambushSettleSeconds = 1.5f;
        [Min(.1f)] public float ambushSiteRetrySeconds = 5;
        [Min(0)] public float ambushCoverPreference = 12;
        [Min(0)] public float ambushFoodPreference = 8;
        [Min(.1f)] public float ambushOpenDetectionRange = 1.5f;
        [Min(.1f)] public float ambushCoverDetectionRange = .75f;
        public CreatureTags preferredPreyTags = CreatureTags.Visitor | CreatureTags.Staff;
        [Min(.1f)] public float captureSeconds = .8f;
        [Min(.1f)] public float drowningSeconds = 3f;
        [Min(.05f)] public float dragSpeedMultiplier = .65f;

        public bool IsSwimmable(SquareBuildGrid grid, Vector2Int cell) => grid != null && grid.Contains(cell)
            && canSwim && (waterOnly || !swimInSwamp ? grid.Habitat.IsWater(cell) : grid.Habitat.IsAquaticHabitat(cell));

        public float SwimmingHeight(SquareBuildGrid grid, Vector3 point, float bodyHeight, bool resting = false)
        {
            var cell = grid.WorldToCell(point); float offset = resting ? restingBodyOffset : swimmingBodyOffset;
            float ground = grid.GroundHeight(point);
            return grid.Habitat.IsWater(cell)
                ? Math.Max(ground + bodyHeight, grid.Habitat.WaterLevel(cell) + bodyHeight + offset)
                : ground + bodyHeight - swampSubmersion + offset;
        }

        public bool CanOccupy(SquareBuildGrid grid, Vector2Int cell) => grid != null && grid.Contains(cell)
            && grid.ContentAt(cell) != BuildCellContent.Building
            && (IsSwimmable(grid, cell) || !waterOnly && grid.GroundWalkable(cell));

        public void Validate()
        {
            cruiseDepth = Amount(cruiseDepth); depthVariation = Amount(depthVariation); bottomClearance = Amount(bottomClearance);
            riseSpeed = Mathf.Max(.1f, Amount(riseSpeed)); diveSpeed = Mathf.Max(.1f, Amount(diveSpeed));
            verticalAcceleration = Mathf.Max(.1f, Amount(verticalAcceleration)); maximumPitch = Mathf.Clamp(Amount(maximumPitch), 0, 60);
            restingSpeedMultiplier = Mathf.Clamp(Amount(restingSpeedMultiplier), .05f, 1);
            orbitRadius = Mathf.Max(.1f, Amount(orbitRadius)); arrivalDistance = Mathf.Max(.05f, Amount(arrivalDistance));
            navigationDetourMargin = Mathf.Max(.1f, Amount(navigationDetourMargin)); navigationMaximumNodes = Mathf.Clamp(navigationMaximumNodes, 12, 96);
            breathHoldSeconds = Mathf.Max(1, Amount(breathHoldSeconds)); surfaceAtBreathFraction = Mathf.Clamp(Amount(surfaceAtBreathFraction), .05f, .9f);
            surfaceSeconds = Mathf.Max(.1f, Amount(surfaceSeconds));
            swampSubmersion = Amount(swampSubmersion);
            minimumDryLandArea = Amount(minimumDryLandArea);
            maximumAquariumSeconds = Mathf.Max(1,Amount(maximumAquariumSeconds));
            seekLandAtFraction = Mathf.Clamp(Amount(seekLandAtFraction),.1f,.9f);
            drowningDamagePerSecond = Mathf.Max(.1f,Amount(drowningDamagePerSecond));
            landRecoveryPerSecond = Mathf.Max(.1f,Amount(landRecoveryPerSecond));
            landSearchRetrySeconds = Mathf.Max(.1f,Amount(landSearchRetrySeconds));
            invalidHabitatGraceSeconds = Amount(invalidHabitatGraceSeconds);
            invalidHabitatDamagePerSecond = Mathf.Max(.1f,Amount(invalidHabitatDamagePerSecond));
            ambushStrikeRange = Mathf.Max(.1f,Amount(ambushStrikeRange));
            ambushChaseDistance = Mathf.Max(.1f,Amount(ambushChaseDistance));
            ambushChaseSeconds = Mathf.Max(.1f,Amount(ambushChaseSeconds));
            ambushRushMultiplier = Mathf.Max(1,Amount(ambushRushMultiplier));
            ambushSettleSeconds = Amount(ambushSettleSeconds);
            ambushSiteRetrySeconds = Mathf.Max(.1f,Amount(ambushSiteRetrySeconds));
            ambushCoverPreference = Amount(ambushCoverPreference); ambushFoodPreference = Amount(ambushFoodPreference);
            ambushOpenDetectionRange = Mathf.Max(.1f,Amount(ambushOpenDetectionRange));
            ambushCoverDetectionRange = Mathf.Max(.1f,Amount(ambushCoverDetectionRange));
            minimumSwimDepth = Mathf.Max(.05f, Amount(minimumSwimDepth));
            swimCycleRate = Mathf.Max(.1f, Amount(swimCycleRate));
            swimSpeed = Mathf.Max(.1f, Amount(swimSpeed)); waterSearchRadius = Mathf.Max(.1f, Amount(waterSearchRadius));
            preferredWaterArea = Amount(preferredWaterArea);
            swimmingBodyOffset = Signed(swimmingBodyOffset); restingBodyOffset = Signed(restingBodyOffset);
            captureSeconds = Mathf.Max(.1f, Amount(captureSeconds)); drowningSeconds = Mathf.Max(.1f, Amount(drowningSeconds));
            dragSpeedMultiplier = Mathf.Max(.05f, Amount(dragSpeedMultiplier));
        }
        private static float Amount(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : Math.Max(0f, value);
        private static float Signed(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    }
}
