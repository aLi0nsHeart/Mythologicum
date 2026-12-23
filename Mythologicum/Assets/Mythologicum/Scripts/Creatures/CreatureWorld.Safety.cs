namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        public void SetPredatorDeterrent(CreatureAgent actor,bool enabled)
        {
            if(actor==null||actor.PredatorDeterrent==enabled)return;
            actor.PredatorDeterrent=enabled;if(enabled)ReleasePredatorsOf(actor);
        }
        public void SetSafetySheltered(CreatureAgent actor,bool sheltered)
        {
            if(actor==null)return;
            actor.SafetySheltered=sheltered;
            if(sheltered)ReleasePredatorsOf(actor);
            actor.gameObject.SetActive(!sheltered);
        }
        private void ReleasePredatorsOf(CreatureAgent actor)
        {
            foreach(var hunter in agents)if(hunter.Prey==actor&&hunter.Definition.HuntsPrey)
            {ReleaseClaim(hunter);hunter.ClearMovementPath();hunter.Goal=null;hunter.StateTimer=0;hunter.Activity=CreatureActivity.Searching;}
        }
    }
}
