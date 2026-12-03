namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private void ClearInspections()
        {
            creatureInspection?.Select(null);
            visitorPresentation?.Select(null);
            staffInspection?.Select(null);
            buildingInspection?.Select(null);
            enclosurePresentation?.Select(null);
        }

        private void OpenStaffWorkplace(ParkBuildingRecord home)
        {
            if (home == null || !buildingConstruction.Network.Contains(home)) return;
            SelectTool(Tool.None);
            management?.Close(); parkManagement?.Close(); encyclopedia?.Close(); notifications?.Close();
            ClearInspections();
            buildingInspection.Select(home);
            var target = buildingConstruction.TransformFor(home);
            var hit = target != null ? target.GetComponentInChildren<UnityEngine.Collider>() : null;
            if (target != null && hit != null) FollowInspectedObject(target, hit);
            else GetComponent<IsometricCameraController>()?.FocusOn(grid.CellCenter(home.Footprint.Anchor));
        }

        /// <summary>Reflows the visible interface after an artist edit, without advancing the park.</summary>
        public void RefreshInterfacePresentation()
        {
            if (grid == null || buildingConstruction == null) return;
            creatureInspection?.Refresh();
            buildingInspection?.Refresh();
            visitorPresentation?.Refresh();
            staffInspection?.Refresh();
            enclosurePresentation?.Refresh();
            palette?.Refresh(buildingConstruction.Network.HasEntrance);
            parkStatus?.Refresh();
            management?.Refresh();
            parkManagement?.Refresh();
            notifications?.Refresh();
            parkStatus?.View.SetMailCount(Progression.Inbox.UnreadCount);
            encyclopedia?.Refresh();
        }
    }
}
