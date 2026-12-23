namespace Mythologicum
{
    public sealed partial class SquareBuildGrid
    {
        private readonly PathKind[] pathKinds;
        public PathKind PathKindAt(UnityEngine.Vector2Int cell)=>Contains(cell)?pathKinds[cell.y*Width+cell.x]:PathKind.Basic;
        public bool IsPublicPath(UnityEngine.Vector2Int cell)=>ContentAt(cell)==BuildCellContent.Path&&PathKindAt(cell)!=PathKind.StaffOnly;
        public bool SetPathKind(UnityEngine.Vector2Int cell,PathKind kind)
        {
            if(ContentAt(cell)!=BuildCellContent.Path||!System.Enum.IsDefined(typeof(PathKind),kind))return false;
            int index=cell.y*Width+cell.x;if(pathKinds[index]==kind)return true;pathKinds[index]=kind;NotifyPhysicalChange();return true;
        }
    }
}
