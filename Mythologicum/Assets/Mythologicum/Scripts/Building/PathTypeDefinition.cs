using System;
using UnityEngine;
namespace Mythologicum
{
    public enum PathKind { Basic, Ornamental, StaffOnly, Scenic }
    [Serializable] public sealed class PathTypeSettings
    {
        public PathKind kind;
        public string name, technology;
        [Min(0)] public float cost=1;
        public Material material;
        public Color stone=new Color(.65f,.62f,.5f), joint=new Color(.25f,.28f,.26f);
        [Min(0)] public float scenicEnjoymentPerSecond;
        public string DisplayName=>Loc.Resolve(name);
    }
    [CreateAssetMenu(menuName="Mythologicum/Construction/Path types",fileName="PathTypes")]
    public sealed class PathTypeDefinition:ScriptableObject
    {
        private static PathTypeDefinition current;
        public static PathTypeDefinition Current
        {
            get {if(current!=null)return current;current=Resources.Load<PathTypeDefinition>("Buildings/PathTypes");
                if(current==null){current=CreateInstance<PathTypeDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}return current;}
        }
        public PathTypeSettings[] paths={
            new PathTypeSettings{kind=PathKind.Basic,name="park.construction_palette.basic_path"},
            new PathTypeSettings{kind=PathKind.Ornamental,name="paths.ornamental",technology="ornamental-paths",cost=2,stone=new Color(.78f,.73f,.58f),joint=new Color(.3f,.33f,.34f)},
            new PathTypeSettings{kind=PathKind.StaffOnly,name="paths.staff_only",technology="staff-paths",cost=2,stone=new Color(.32f,.38f,.4f),joint=new Color(.85f,.7f,.28f)},
            new PathTypeSettings{kind=PathKind.Scenic,name="paths.scenic",technology="scenic-paths",cost=2,scenicEnjoymentPerSecond=.12f}
        };
        private static readonly PathTypeSettings basic=new PathTypeSettings{kind=PathKind.Basic,name="park.construction_palette.basic_path"};
        public PathTypeSettings For(PathKind kind)=>paths==null?basic:Array.Find(paths,p=>p!=null&&p.kind==kind)??basic;
    }
    [Serializable] public sealed class SavedPathKind {public Vector2Int cell;public PathKind kind;}
}
