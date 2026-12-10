using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private bool GroundAmbushCover(CreatureAgent actor, Vector2Int cell, out bool tree)
        {
            var settings = actor.Definition.Stalking;
            tree = settings.useTrees && environment.TreesAt(cell) > 0;
            return tree || settings.useBushes && (foragePlants?.HasAmbushCover(cell) == true
                || grid.Habitat.BiomeAt(cell) == HabitatBiome.Thicket);
        }
        private Vector2Int? FindGroundAmbushCover(CreatureAgent actor)
        {
            var settings = actor.Definition.Stalking; Vector2Int? best = null; float score = float.MaxValue;
            TryLocalSampleBounds(grid, actor.transform.position, settings.coverSearchRadiusMetres, out var min, out var max);
            for (int z = min.y; z <= max.y; z++) for (int x = min.x; x <= max.x; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!GroundAmbushCover(actor, cell, out bool tree)) continue;
                Vector3 point = GroundPosition(actor, cell);
                float distance = HorizontalDistance(actor.transform.position, point);
                if (distance > settings.coverSearchRadiusMetres) continue;
                float value = distance - (tree ? settings.treeCoverPreference : 0);
                if (value >= score) continue;
                bool occupied = false;
                foreach (var pair in stalkingIntents)
                    if (pair.Key != actor && pair.Key != null && pair.Key.Alive && pair.Value.Cover == cell) { occupied = true; break; }
                if (occupied || !CanReachWorld(actor, point)) continue;
                best = cell; score = value;
            }
            return best;
        }
        private bool HuntCoverAmbush(CreatureAgent actor)
        {
            var settings = actor.Definition.Stalking;
            if (!stalkingIntents.TryGetValue(actor, out var intent))
            { intent = new StalkingIntent(); stalkingIntents[actor] = intent; }
            if (intent.Rushing && actor.Prey != null && actor.Prey.Alive && time < intent.ChaseUntil)
                return HuntDirect(actor);
            intent.Rushing = false; if (intent.Cover.HasValue) actor.Prey = null;
            if (intent.Cover.HasValue && !GroundAmbushCover(actor, intent.Cover.Value, out _))
            { intent.Cover = null; actor.GroundCoverSearchAfter = 0; actor.HuntingPerchTarget = 0; }
            if (!intent.Cover.HasValue && time >= actor.GroundCoverSearchAfter)
            {
                actor.GroundCoverSearchAfter = time + settings.coverSearchRetrySeconds;
                intent.Cover = FindGroundAmbushCover(actor); intent.ReachedCover = -1;
            }
            if (!intent.Cover.HasValue)
            { actor.HuntingPerchTarget = 0; return HuntDirect(actor); } // a bare exhibit still permits hunting
            var cover = intent.Cover.Value;
            if (HorizontalDistance(actor.transform.position, GroundPosition(actor, cover)) > simulation.navigationArrivalDistance * 2)
            {
                actor.HuntingPerchTarget = 0;
                if (!SetGoal(actor, cover, true)) { intent.Cover = null; return HuntDirect(actor); }
                actor.Activity = CreatureActivity.Stalking; return true;
            }
            actor.ClearMovementPath(); actor.Goal = null; actor.Activity = CreatureActivity.Ambushing;
            if (intent.ReachedCover < 0) intent.ReachedCover = time;
            GroundAmbushCover(actor, cover, out bool tree);
            actor.HuntingPerchTarget = tree && settings.perchInTrees ? settings.perchHeight : 0;
            if (actor.HuntingPerchTarget > 0) actor.SleepTree = cover;
            if (time - intent.ReachedCover < settings.coverWaitSeconds
                || actor.HuntingPerchHeight + .01f < actor.HuntingPerchTarget) return true;
            CreatureAgent victim = null; float nearest = float.MaxValue;
            foreach (var prey in agents)
            {
                if (prey == actor || !prey.Alive || prey.IsSedated || prey.CarriedBy != null || prey.CapturedBy != null
                    || (prey.Definition.tags & actor.Definition.EdiblePreyTags) == 0) continue;
                float distance = HorizontalDistance(actor.transform.position, prey.transform.position);
                bool waited = time - intent.ReachedCover >= settings.maximumStalkSeconds;
                if (distance >= nearest || distance > (waited ? actor.Definition.visionRange : settings.ambushRange)
                    || !CanSee(actor, prey, actor.Definition.visionRange)) continue;
                victim = prey; nearest = distance;
            }
            if (victim == null) return true;
            actor.Prey = intent.Target = victim;
            actor.PreyLastSeen = time; actor.LastSeenPreyPosition = victim.transform.position; actor.LastSeenPreyCell = victim.Cell;
            intent.Rushing = true; intent.ChaseUntil = time + settings.ambushChaseSeconds;
            if (nearest <= settings.ambushRange && TryBeginPounce(actor, true)) return true;
            actor.HuntingPerchTarget = 0; actor.Activity = CreatureActivity.Hunting;
            SetGoal(actor, victim.transform.position); return true;
        }
    }
}
