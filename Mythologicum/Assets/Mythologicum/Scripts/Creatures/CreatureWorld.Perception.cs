using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        // Definition-level threat is shared. Skip harmless species once rather
        // than scanning every visitor/staff actor for every observer each tick.
        private readonly Dictionary<CreatureDefinition, List<CreatureAgent>> speciesActors = new Dictionary<CreatureDefinition, List<CreatureAgent>>();
        private readonly HashSet<CreatureAgent> registeredActors = new HashSet<CreatureAgent>();
        internal Dictionary<CreatureDefinition, List<CreatureAgent>> PerceptionGroups => speciesActors;
        private long nextPerceptionOrder;
        private void RegisterPerception(CreatureAgent actor)
        {
            actor.PerceptionOrder = nextPerceptionOrder++;
            registeredActors.Add(actor);
            if (!speciesActors.TryGetValue(actor.Definition, out var group)) speciesActors.Add(actor.Definition, group = new List<CreatureAgent>());
            group.Add(actor);
        }
        private void UnregisterPerception(CreatureAgent actor)
        {
            registeredActors.Remove(actor);
            if (!speciesActors.TryGetValue(actor.Definition, out var group)) return;
            group.Remove(actor); if (group.Count == 0) speciesActors.Remove(actor.Definition);
        }
        private float NextHabitatCheck(CreatureAgent actor)
        {
            float interval = Mathf.Max(.05f, actor.Definition.Behaviour.needsCheckSeconds);
            float phase = (actor.PerceptionOrder % 32) / 32f * interval;
            // Same maximum cadence, distributed across simulation time. Spawn,
            // load and explicit inspection refreshes can still evaluate immediately.
            float next = interval - Mathf.Repeat(time - phase, interval);
            return Mathf.Max(.001f, next);
        }
    }
}
