using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private readonly List<ParkBuildingRecord> activeSpeakers=new List<ParkBuildingRecord>();
        private void RefreshSpeakers()
        {
            activeSpeakers.Clear();
            if(buildings==null)return;
            foreach(var building in buildings.Records)if(building.Footprint.Definition.kind==BuildingKind.Loudspeaker&&building.IsOpen&&!building.SpeakerMuted)activeSpeakers.Add(building);
        }
        private void HearSpeakers(CreatureAgent actor)
        {
            actor.NoiseFearRate=actor.NoiseRange=0;
            if(actor.Definition.noiseSensitivity<=0)return;
            float nearest=float.MaxValue;
            foreach(var speaker in activeSpeakers)
            {
                var definition=speaker.Footprint.Definition;var point=speaker.Footprint.Center(grid);
                float distance=Vector3.Distance(point,actor.transform.position);
                if(distance>definition.speakerRange||distance>=nearest)continue;
                nearest=distance;actor.NoiseRange=definition.speakerRange;
                actor.NoiseFearRate=definition.speakerFearPerSecond*actor.Definition.noiseSensitivity;
                actor.LastDanger=point;actor.HasDanger=true;
            }
        }
    }
}
