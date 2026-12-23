using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public enum InteractionKind { Drinking, Grazing, Treatment }
    [Serializable] public sealed class InteractionSpotSettings
    {
        [Min(.05f)] public float bodyGap=.2f;
        [Min(1),Tooltip("Unrenewed spots expire; interruptions, death and demolition also release them.")]
        public float leaseSeconds=6;
        [Range(4,24)] public int candidateCount=12;
        [Min(.1f)] public float arrivalDistance=.15f;
        [Min(.1f)] public float movingTargetTolerance=.4f;
        [Min(.1f)] public float plantStandOff=.25f;
    }
    /// <summary>Session-only world-space reservations shared by resource users and keepers.</summary>
    public sealed class InteractionSpots
    {
        public struct Spot
        {
            public InteractionKind Kind;
            public Vector2Int Source;
            public CreatureAgent Target;
            public Vector3 Position,Anchor;
            public float Radius,Expires,Gap;
        }
        private readonly Dictionary<CreatureAgent,Spot> spots=new Dictionary<CreatureAgent,Spot>();
        private readonly List<CreatureAgent> obsolete=new List<CreatureAgent>();
        public int Count=>spots.Count;
        public bool TryGet(CreatureAgent actor,InteractionKind kind,float now,out Spot spot)
        {return spots.TryGetValue(actor,out spot)&&spot.Kind==kind&&spot.Expires>now;}
        public bool Available(CreatureAgent actor,Vector3 position,float radius,float gap,float now)
        {
            foreach(var pair in spots) {
                var other=pair.Key;var spot=pair.Value;
                if(other==actor||other==null||!other.Alive||spot.Expires<=now)continue;
                float spacing=radius+spot.Radius+Mathf.Max(0,gap);var delta=position-spot.Position;
                if(Mathf.Abs(delta.y)>Mathf.Max(.6f,spacing))continue;
                delta.y=0;if(delta.sqrMagnitude<spacing*spacing)return false;
            }
            return true;
        }
        public bool Reserve(CreatureAgent actor,Spot spot,InteractionSpotSettings settings,float now)
        {
            if(actor==null||!actor.Alive)return false;
            // Renewal of an unchanged, exclusive position is an O(1) lookup. Only
            // new/moved/resized reservations need to inspect the other active spots.
            bool unchanged=spots.TryGetValue(actor,out var held)&&held.Expires>now&&held.Kind==spot.Kind&&held.Source==spot.Source
                &&ReferenceEquals(held.Target,spot.Target)&&(held.Position-spot.Position).sqrMagnitude<.00000001f
                &&Mathf.Abs(held.Radius-spot.Radius)<.0001f&&held.Gap==settings.bodyGap;
            if(!unchanged&&!Available(actor,spot.Position,spot.Radius,settings.bodyGap,now))return false;
            spot.Expires=now+Mathf.Max(1,settings.leaseSeconds);spot.Gap=settings.bodyGap;spots[actor]=spot;return true;
        }
        public void Release(CreatureAgent actor){if(!ReferenceEquals(actor,null))spots.Remove(actor);}
        public void Release(CreatureAgent actor,InteractionKind kind)
        {if(!ReferenceEquals(actor,null)&&spots.TryGetValue(actor,out var spot)&&spot.Kind==kind)spots.Remove(actor);}
        public void Cleanup(float now)
        {
            obsolete.Clear();
            foreach(var pair in spots) {
                var actor=pair.Key;var spot=pair.Value;
                bool active=actor!=null&&actor.Alive&&!actor.IsSedated&&actor.CarriedBy==null&&actor.CapturedBy==null;
                if(active&&!actor.ExternallyControlled)active=spot.Kind==InteractionKind.Drinking
                    ? actor.Activity==CreatureActivity.SeekingWater||actor.Activity==CreatureActivity.Drinking||actor.WantsSleep
                    : actor.Activity==CreatureActivity.Searching||actor.Activity==CreatureActivity.Grazing;
                if(!active||spot.Expires<=now||(spot.Target!=null&&!spot.Target.Alive))obsolete.Add(actor);
            }
            foreach(var actor in obsolete)spots.Remove(actor);
        }
    }
}
