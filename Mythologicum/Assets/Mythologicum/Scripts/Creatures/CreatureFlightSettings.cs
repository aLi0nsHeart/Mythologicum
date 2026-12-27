using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Per-species airborne locomotion, hunting and automatic nest construction.</summary>
    [Serializable]
    public sealed class CreatureFlightSettings
    {
        public bool canFly;
        [Header("Continuous flight")]
        public bool canHover;
        [Min(.1f)] public float minimumAirSpeed = 2;
        [Min(.1f)] public float minimumCruiseHeight = 2.5f;
        [Min(0)] public float heightVariation = 3;
        [Min(.1f)] public float orbitRadius = 6;
        [Min(.1f)] public float arrivalDistance = .3f;
        [Min(.1f), Tooltip("Final landing speed is capped at remaining distance times this response. Lower values ease in more gently.")]
        public float landingResponse = 2;
        [Min(.05f)] public float verticalAcceleration = 5;
        [Range(0, 60)] public float bankDegrees = 30;
        [Min(.1f)] public float navigationDetourMargin = 6;
        [Range(12, 96)] public int navigationMaximumNodes = 48;
        [Header("Swooping and nests")]
        public bool swoopHunting = true, buildsNest = true;
        [Tooltip("Only build and sleep in elevated tree nests. No ground or cliff fallback.")]
        public bool requiresTreeNest;
        [Range(0, 1)] public float carryPreyChance = .65f;
        [Min(.1f)] public float maximumCarryVolume = 8;
        [Min(.1f)] public float nestSearchRadius = 32;
        [Min(.1f)] public float nestBuildSeconds = 3;
        [Min(.1f)] public float nestSearchRetrySeconds = 5;
        [Min(0)] public float cliffPreference = 3;
        [Min(0)] public float treePreference = 6;
        [Min(.05f)] public float carryingSpeedMultiplier = .7f;
        [Min(0)] public float flightEnergyMultiplier = 1.5f;
        [Min(0)] public float climbingEnergyMultiplier = 2;
        [Min(.1f)] public float lightningRange = 6;
        [Min(1)] public float carryingCarcassSeconds = 120;
        [Min(0), Tooltip("Desired altitude above the creature's ordinary body-height origin.")]
        public float cruiseHeight = 5f;
        [Min(0), Tooltip("Maximum free-flight altitude when clearing tall walls. A completed aviary ceiling still takes priority.")]
        public float maximumHeight = 14f;
        [Min(.1f)] public float flightSpeed = 4.5f;
        [Min(.1f)] public float pursuitSpeed = 8f;
        [Min(.1f)] public float riseSpeed = 4f;
        [Min(.1f)] public float descentSpeed = 6f;
        [Min(0), Tooltip("Space above the body origin reserved for its head and moving wings beneath a roof.")]
        public float bodyHeadroom = 1.5f;
        [Min(0)] public float roofClearance = .35f;
        [Min(.05f), Tooltip("Half-size of the obstacle clearance test at cruise height.")]
        public float clearanceRadius = .35f;
        [Min(.1f)] public float failedEscapeSeconds = 1.4f;
        [Min(0)] public float wingBeatFrequency = 2.5f;
        [Range(0, 80)] public float wingBeatDegrees = 28f;
        [Range(0, 45)] public float wingSweepDegrees = 8f;
        public bool lightningAttack;
        [Min(.02f)] public float lightningSeconds = .22f;
        [Min(.005f)] public float lightningWidth = .07f;
        public Color lightningColor = new Color(.65f, .9f, 1f, 1f);

        public void Validate()
        {
            minimumAirSpeed = Mathf.Max(.1f, Amount(minimumAirSpeed)); minimumCruiseHeight = Mathf.Max(.1f, Amount(minimumCruiseHeight));
            heightVariation = Amount(heightVariation); orbitRadius = Mathf.Max(.1f, Amount(orbitRadius));
            arrivalDistance = Mathf.Max(.05f, Amount(arrivalDistance)); verticalAcceleration = Mathf.Max(.1f, Amount(verticalAcceleration));
            landingResponse = Mathf.Max(.1f, Amount(landingResponse));
            bankDegrees = Mathf.Clamp(Amount(bankDegrees), 0, 60); navigationDetourMargin = Mathf.Max(.1f, Amount(navigationDetourMargin));
            navigationMaximumNodes = Mathf.Clamp(navigationMaximumNodes, 12, 96);
            carryPreyChance = Mathf.Clamp01(Amount(carryPreyChance)); maximumCarryVolume = Mathf.Max(.1f, Amount(maximumCarryVolume));
            nestSearchRadius = Mathf.Max(.1f, Amount(nestSearchRadius)); nestBuildSeconds = Mathf.Max(.1f, Amount(nestBuildSeconds));
            nestSearchRetrySeconds = Mathf.Max(.1f, Amount(nestSearchRetrySeconds));
            cliffPreference = Amount(cliffPreference); treePreference = Amount(treePreference);
            carryingSpeedMultiplier = Mathf.Max(.05f, Amount(carryingSpeedMultiplier));
            flightEnergyMultiplier = Amount(flightEnergyMultiplier); climbingEnergyMultiplier = Amount(climbingEnergyMultiplier);
            lightningRange = Mathf.Max(.1f, Amount(lightningRange));
            carryingCarcassSeconds = Mathf.Max(1, Amount(carryingCarcassSeconds));
            cruiseHeight = Amount(cruiseHeight); maximumHeight = Mathf.Max(cruiseHeight, Amount(maximumHeight));
            flightSpeed = Mathf.Max(.1f, Amount(flightSpeed));
            pursuitSpeed = Mathf.Max(flightSpeed, Amount(pursuitSpeed));
            riseSpeed = Mathf.Max(.1f, Amount(riseSpeed)); descentSpeed = Mathf.Max(.1f, Amount(descentSpeed));
            bodyHeadroom = Amount(bodyHeadroom); roofClearance = Amount(roofClearance);
            clearanceRadius = Mathf.Max(.05f, Amount(clearanceRadius));
            failedEscapeSeconds = Mathf.Max(.1f, Amount(failedEscapeSeconds));
            wingBeatFrequency = Amount(wingBeatFrequency); wingBeatDegrees = Mathf.Clamp(Amount(wingBeatDegrees), 0, 80);
            wingSweepDegrees = Mathf.Clamp(Amount(wingSweepDegrees), 0, 45);
            lightningSeconds = Mathf.Max(.02f, Amount(lightningSeconds)); lightningWidth = Mathf.Max(.005f, Amount(lightningWidth));
        }
        private static float Amount(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : Mathf.Max(0, value);
    }
}
