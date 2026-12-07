using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class DecorationConstruction
    {
        private readonly RaycastHit[] sceneryHits = new RaycastHit[32];
        private readonly Dictionary<string,float> sceneryTypes = new Dictionary<string,float>(StringComparer.Ordinal);

        /// <summary>Nearby visible variety, not a global bonus for owning decorations.</summary>
        public float VisibleSceneryScore(Vector3 eye)
        {
            if(disposed || records.Count==0)return 0;
            float radius=0;
            foreach(var item in Catalogue)radius=Mathf.Max(radius,item.viewRadius);
            var center=grid.WorldToCell(eye);if(!grid.Contains(center))return 0;
            int reach=Mathf.CeilToInt(radius/grid.CellSize);
            sceneryTypes.Clear();
            for(int y=Mathf.Max(0,center.y-reach);y<=Mathf.Min(grid.Depth-1,center.y+reach);y++)
                for(int x=Mathf.Max(0,center.x-reach);x<=Mathf.Min(grid.Width-1,center.x+reach);x++)
                {
                    if(!cells.TryGetValue(new Vector2Int(x,y),out var record) || record.Root==null)continue;
                    var item=record.Definition;
                    if(item.scenicValue<=0 || sceneryTypes.ContainsKey(item.id))continue;
                    Vector3 target=record.Root.transform.position+Vector3.up*item.height*item.visualScale.y*.5f;
                    Vector3 delta=target-eye;
                    if(delta.sqrMagnitude>item.viewRadius*item.viewRadius || !SceneryVisible(eye,delta,record.Root.transform))continue;
                    sceneryTypes.Add(item.id,item.scenicValue);
                }
            float score=0;foreach(float value in sceneryTypes.Values)score+=value;return score;
        }

        private bool SceneryVisible(Vector3 eye,Vector3 delta,Transform target)
        {
            if(delta.sqrMagnitude<.0001f)return true;
            int count=Physics.RaycastNonAlloc(eye,delta.normalized,sceneryHits,delta.magnitude,~0,QueryTriggerInteraction.Ignore);
            if(count==sceneryHits.Length)return false; // Conservative under unusually crowded geometry.
            for(int i=0;i<count;i++)
            {
                var hit=sceneryHits[i].collider;
                if(hit==null || hit.transform.IsChildOf(target) || hit.GetComponentInParent<CreatureAgent>()!=null
                    || hit.GetComponentInParent<FenceSegment>()!=null)continue;
                return false;
            }
            return true;
        }
    }
}
