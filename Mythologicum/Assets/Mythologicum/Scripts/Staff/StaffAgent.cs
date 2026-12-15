using UnityEngine;

namespace Mythologicum
{
    public enum MercenaryType { Rifleman, Shotgunner, Sniper }
    public enum StaffTask { Idle, Patrolling, Researching, Healing, Repairing, Restocking, Regrouping,
        Hunting, Retiring, Sedating, FetchingCreature, CarryingCreature, Returning, Blocked, Fleeing, TechnologyResearch, RefillingWater, LoadingCreature, UnloadingCreature }

    public sealed class StaffAgent : MonoBehaviour
    {
        public CreatureAgent Actor { get; internal set; }
        public ParkBuildingRecord Home { get; internal set; }
        public StaffRole Role { get; internal set; }
        public MercenaryType MercenaryType { get; internal set; }
        public string DisplayRole => Role == StaffRole.Mercenary ? Loc.Text("security.mercenary." + MercenaryType) : Loc.Text("enum.StaffRole." + Role);
        public StaffTask Task { get; internal set; }
        private readonly StatusMessage status = new StatusMessage("staff.status.ready_for_work");
        public string Status { get => status.Value; internal set => status.Set(value); }
        internal void SetLocalizedStatus(string id, params object[] arguments) => status.Set(id, arguments);
        public CreatureAgent Target { get; internal set; }
        internal FenceEdge? Fence;
        internal ParkBuildingRecord Feeder;
        internal WaterTroughRecord WaterTrough;
        internal float DecisionTimer, ActionTimer, ShotTimer;
        internal Vector2Int? Destination, MeetingPoint;
        internal Vector3 CrowdGoal,CrowdCorrection,CrowdStop;
        internal Vector2Int CrowdStopCell;
        internal float AvoidanceAfter,CrowdBestDistance,CrowdBlockedSeconds;
        internal bool HasCrowdGoal,HasCrowdStop;
        internal int CrowdBypassSide;
    }
}
