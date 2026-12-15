using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    /// <summary>Click-only tolerance for animals, visitors and staff. Adds no physics objects.</summary>
    public static class ActorPicking
    {
        public static Collider Pick(Camera camera,IReadOnlyList<CreatureAgent> actors,Vector2 pointer,Collider occluder,float paddingPixels)
        {
            Collider best=null;float score=float.MaxValue;
            float padding=Mathf.Max(0,paddingPixels)*camera.pixelHeight/1080f;
            var solidBuilding=occluder!=null?occluder.GetComponentInParent<BuildingSelection>():null;
            for(int i=0;i<actors.Count;i++)
            {
                var actor=actors[i];if(actor==null||!actor.Alive||actor.IsUnderground||!actor.gameObject.activeInHierarchy)continue;
                var body=actor.GetComponent<Collider>();if(body==null||!body.enabled)continue;var bounds=body.bounds;
                var center=camera.WorldToScreenPoint(bounds.center);if(center.z<=camera.nearClipPlane)continue;
                if(solidBuilding!=null&&(occluder.ClosestPoint(camera.transform.position)-camera.transform.position).sqrMagnitude<(bounds.ClosestPoint(camera.transform.position)-camera.transform.position).sqrMagnitude)continue;
                Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);
                for(int corner=0;corner<8;corner++)
                {
                    var point=bounds.center+Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                    var screen=camera.WorldToScreenPoint(point);if(screen.z<=camera.nearClipPlane)continue;
                    min=Vector2.Min(min,screen);max=Vector2.Max(max,screen);
                }
                if(pointer.x<min.x-padding||pointer.x>max.x+padding||pointer.y<min.y-padding||pointer.y>max.y+padding)continue;
                float dx=Mathf.Max(Mathf.Max(min.x-pointer.x,0),pointer.x-max.x),dy=Mathf.Max(Mathf.Max(min.y-pointer.y,0),pointer.y-max.y);
                float distance=dx*dx+dy*dy+((Vector2)center-pointer).sqrMagnitude*.001f;
                if(distance<score){score=distance;best=body;}
            }
            return best;
        }
    }
}
