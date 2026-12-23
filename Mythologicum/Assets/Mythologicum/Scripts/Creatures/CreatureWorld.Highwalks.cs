using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        // Check the actual deck height: an animal beneath the same construction
        // tile is still on the ground, and ordinary stair approaches remain exposed.
        private bool HighwalkProtected(CreatureAgent actor)
        {
            if (actor == null || !actor.ExternallyControlled || grid.Highwalks.Records.Count == 0) return false;
            var record = grid.Highwalks.At(grid.WorldToCell(actor.transform.position));
            return record != null && actor.transform.position.y >= record.level + actor.Definition.bodyScale.y - .5f;
        }

        public bool HighwalkThreatRelevant(CreatureAgent visitor, CreatureAgent threat) => !HighwalkProtected(visitor);

        private bool ElevatedContactAllowed(CreatureAgent attacker, CreatureAgent target) =>
            !HighwalkProtected(target) && Mathf.Abs(target.Elevation) <= .01f && Mathf.Abs(attacker.Elevation) <= .01f;
    }
}
