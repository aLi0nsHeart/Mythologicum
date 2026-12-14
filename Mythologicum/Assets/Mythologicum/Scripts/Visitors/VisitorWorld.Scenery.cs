using UnityEngine;

namespace Mythologicum
{
    public sealed partial class VisitorWorld
    {
        private DecorationConstruction scenery;
        private int scenerySamplesRemaining;
        public void ConfigureScenery(DecorationConstruction value) => scenery=value;
        private void BeginSceneryTick()
            => scenerySamplesRemaining=scenery==null?0:Mathf.Clamp(scenery.Settings.scenerySamplesPerFrame,1,128);
        private void AppreciateScenery(VisitorAgent guest,float dt,bool danger)
        {
            if(!danger&&!guest.Panicked&&!guest.LeavingPark&&guest.Actor.CapturedBy==null&&grid.ContentAt(guest.Actor.Cell)==BuildCellContent.Path)
                guest.Mood.Reward(PathTypeDefinition.Current.For(grid.PathKindAt(guest.Actor.Cell)).scenicEnjoymentPerSecond*dt);
            if(scenery==null || danger || guest.Panicked || guest.LeavingPark || guest.Actor.CapturedBy!=null)return;
            var tuning=scenery.Settings;
            if(time>=guest.NextSceneryCheck && scenerySamplesRemaining>0)
            {
                scenerySamplesRemaining--;
                guest.NextSceneryCheck=time+Mathf.Max(.1f,tuning.scenerySampleInterval);
                guest.VisibleScenery=scenery.VisibleSceneryScore(guest.Actor.transform.position+Vector3.up*.7f);
            }
            guest.Mood.Reward(Mathf.Max(0,tuning.scenerySatisfactionPerSecond)*dt
                * Mathf.Clamp01(guest.VisibleScenery/Mathf.Max(.1f,tuning.sceneryScoreForMaximum)));
        }
    }
}
