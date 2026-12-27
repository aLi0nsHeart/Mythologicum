using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class SpeciesResearchRules
    {
        [Tooltip("Knowledge percentage needed to reveal diet information.")]
        [Range(0, 100)] public float foodDiscovery = 25f;
        [Range(0, 100)] public float habitatDiscovery = 50f;
        [Range(0, 100)] public float socialDiscovery = 75f;
        [Range(0, 100)] public float containmentDiscovery = 100f;
        public float Threshold(int stage) => stage <= 1 ? foodDiscovery : stage == 2 ? habitatDiscovery
            : stage == 3 ? socialDiscovery : containmentDiscovery;
        public int Unlocked(float progress)
        {
            int count = 0;
            for (int stage = 1; stage <= SpeciesResearch.StageCount; stage++)
                if (progress >= Threshold(stage)) count++; else break;
            return count;
        }
        public void Validate()
        {
            foodDiscovery = Mathf.Clamp(foodDiscovery, 0, 100);
            habitatDiscovery = Mathf.Clamp(habitatDiscovery, foodDiscovery, 100);
            socialDiscovery = Mathf.Clamp(socialDiscovery, habitatDiscovery, 100);
            containmentDiscovery = Mathf.Clamp(containmentDiscovery, socialDiscovery, 100);
        }
    }

    /// <summary>One species' discovery progress, independent of Unity and employee presentation.</summary>
    public sealed class ResearchProgress
    {
        public float Progress { get; private set; }
        private readonly SpeciesResearchRules rules;
        public ResearchProgress(SpeciesResearchRules rules = null) => this.rules = rules ?? new SpeciesResearchRules();
        public int UnlockedStages => rules.Unlocked(Progress);
        public bool Study(float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount) || Progress >= 100f) return false;
            Progress = (float)Math.Min(100d,(double)Progress+amount);
            return true;
        }
    }

    /// <summary>Park-wide species knowledge earned through employee observation; separate from future technology research.</summary>
    public sealed class SpeciesResearch
    {
        public event Action<CreatureDefinition> Finished;
        public const int StageCount = 4;
        public SpeciesResearchRules Rules { get; }
        private readonly Dictionary<CreatureDefinition,ResearchProgress> progress = new Dictionary<CreatureDefinition,ResearchProgress>();

        public SpeciesResearch(IEnumerable<CreatureDefinition> knownSpecies, SpeciesResearchRules rules = null)
        {
            Rules = rules ?? new SpeciesResearchRules();
            if (knownSpecies == null) return;
            foreach (CreatureDefinition species in knownSpecies)
                if (species != null && !progress.ContainsKey(species)) progress.Add(species,new ResearchProgress(Rules));
        }

        public float Progress(CreatureDefinition species) => species != null && progress.TryGetValue(species,out ResearchProgress value) ? value.Progress : 0f;
        public int UnlockedStages(CreatureDefinition species) => Rules.Unlocked(Progress(species));
        public float NextDiscovery(CreatureDefinition species) => Rules.Threshold(Math.Min(StageCount, UnlockedStages(species) + 1));
        public bool Study(CreatureDefinition species,float amount)
        {
            if (species == null || !species.active || !progress.TryGetValue(species,out ResearchProgress value)) return false;
            bool changed = value.Study(amount);
            if (changed && value.Progress >= 100f) Finished?.Invoke(species);
            return changed;
        }

        // Retain earned knowledge for inactive species without awarding new discoveries.
        internal void RestoreProgress(CreatureDefinition species, float amount)
        {
            if (species != null && progress.TryGetValue(species, out var value)) value.Study(amount);
        }

        public string Description(CreatureDefinition species)
        {
            if (species == null || !progress.ContainsKey(species)) return Loc.Text("research.creature.none");
            var text = new StringBuilder();
            text.Append(CreatureBiography.Resolve(species, Progress(species))).Append("\n\n");
            int stages = UnlockedStages(species);
            text.Append(Loc.Format("research.creature.knowledge", species.DisplayName, Progress(species)));
            if (stages < 1) text.Append(Loc.Text("research.creature.observe"));
            for (int stage = 1; stage <= stages; stage++) AppendDiscovery(text, species, stage);
            if (stages < StageCount) text.Append(Loc.Format("research.creature.next", NextDiscovery(species)));
            return text.ToString().TrimEnd();
        }

        /// <summary>The same care notes as Description, separated for illustrated encyclopedia sections.</summary>
        public string DiscoveryDescription(CreatureDefinition species, int stage)
        {
            if (species == null || !progress.ContainsKey(species) || stage < 1 || stage > StageCount || UnlockedStages(species) < stage) return "";
            var text = new StringBuilder(); AppendDiscovery(text, species, stage); return text.ToString().Trim();
        }

        private static void AppendDiscovery(StringBuilder text, CreatureDefinition species, int stage)
        {
            if (stage == 1) text.Append(Loc.Text(!species.needsFood ? "research.creature.food.none"
                : species.feedsOnFear || species.diet == CreatureDiet.Fear ? "research.creature.food.fear"
                : species.FishesFromAir ? "research.creature.food.fishing"
                : species.diet == CreatureDiet.Pescatarian ? "research.creature.food.pescatarian"
                : species.HuntsPrey ? species.Aquatic.dragPreyToWater
                    ? "research.creature.food.water_hunter" : "research.creature.food.carnivore"
                : species.diet == CreatureDiet.Herbivore ? "research.creature.food.herbivore" : "research.creature.food.none"));
            if (stage == 2)
            {
                if(species.Aquatic.requiresLand)text.Append('\n').Append(Loc.Format("research.creature.habitat.needs_land",species.Aquatic.minimumDryLandArea)).Append('\n');
                if(species.Aquatic.waterOnly)text.Append('\n').Append(Loc.Text("research.creature.habitat.aquarium_only")).Append('\n');
                if (species.FishesFromAir)
                    text.Append(Loc.Format("research.creature.habitat.fishing", species.Aquatic.preferredWaterArea, species.Aquatic.minimumSwimDepth));
                if (species.Aquatic.canSwim && species.Aquatic.preferredWaterArea > 0)
                    text.Append(Loc.Format("research.creature.habitat.water", species.Aquatic.preferredWaterArea, species.Aquatic.minimumSwimDepth));
                else if (species.requiredTrees > 0) text.Append(Loc.Format("research.creature.habitat.trees", species.requiredTrees));
                else if (species.requiredGravestones > 0) text.Append(Loc.Format("research.creature.habitat.graves", species.requiredGravestones));
                else text.Append(Loc.Text("research.creature.habitat.none"));
                if (species.minimumOpenGroundFraction > 0f)
                    text.Append(Loc.Format("research.creature.habitat.meadow", species.minimumOpenGroundFraction * 100f));
                AppendGroundPreferences(text, species.Habitat);
                var shelter = species.Shelter.mode;
                text.Append(Loc.Text(species.Flight.requiresTreeNest ? "research.creature.sleep.tree_nest"
                    : shelter == CreatureShelterMode.Water ? "research.creature.sleep.water"
                    : shelter == CreatureShelterMode.Cave ? "research.creature.sleep.cave"
                    : shelter == CreatureShelterMode.Burrow ? "research.creature.sleep.burrow"
                    : shelter == CreatureShelterMode.Gravestone ? "research.creature.sleep.grave"
                : shelter == CreatureShelterMode.StonePerch ? "research.creature.sleep.perch"
                    : shelter == CreatureShelterMode.TreeCanopy ? "research.creature.sleep.tree"
                    : shelter == CreatureShelterMode.TreeShade ? "research.creature.sleep.shade" : "research.creature.sleep.ground"));
            }
            if (stage == 3)
            {
                text.Append(Loc.Format("research.creature.space", species.minimumSpace));
                string group = species.maximumCompanions < 0
                    ? Loc.Format("creature.group.unbounded", species.minimumCompanions + 1)
                    : Loc.Format("creature.group.range", species.minimumCompanions + 1, species.maximumCompanions + 1);
                text.Append(Loc.Format("research.creature.group", group));
            }
            if (stage == 4)
            {
                if (species.Flight.canFly) Paragraph(Loc.Text("research.creature.containment.flight"));
                if (species.Stalking.enabled) Paragraph(Loc.Text("research.creature.behaviour.stalking"));
                if (species.Lure.enabled && !species.Aquatic.ambushFromWater) Paragraph(Loc.Text("research.creature.behaviour.luring"));
                if(species.Aquatic.ambushFromWater)text.Append('\n').Append(Loc.Text("research.creature.food.ambush")).Append('\n');
                if (species.Aquatic.canSwim && !species.Aquatic.waterOnly) Paragraph(Loc.Text("research.creature.containment.water"));
                if (species.canPhaseFences) Paragraph(species.needsFood
                    ? Loc.Format("research.creature.containment.phase", species.phaseHungerThreshold)
                    : Loc.Text("research.creature.containment.phase_no_hunger"));
                if (species.canBreakFences) Paragraph(Loc.Text("research.creature.containment.break"));
                if (species.canClimbWoodenFences) Paragraph(Loc.Text("research.creature.containment.climb"));
                if (species.canBurrowFences) Paragraph(Loc.Text("research.creature.containment.burrow"));
                Paragraph(Loc.Text("research.creature.escape_pressure"));
            }
            void Paragraph(string note) => text.Append('\n').Append(note.Trim()).Append('\n');
        }

        private static void AppendGroundPreferences(StringBuilder text, CreatureHabitatSettings habitat)
        {
            text.Append('\n').Append(Loc.Text("research.creature.habitat.ground.heading")).Append('\n');
            bool any = false;
            foreach (var preference in habitat.preferences ?? Array.Empty<CreatureBiomePreference>())
            {
                if (preference == null || !Enum.IsDefined(typeof(HabitatBiome), preference.biome)
                    || preference.weight <= 0 || float.IsNaN(preference.weight) || float.IsInfinity(preference.weight)) continue;
                float minimum = Fraction(preference.minimumFraction);
                float maximum = Mathf.Max(minimum, Fraction(preference.maximumFraction));
                if (minimum == 0 && maximum == 1) continue;
                string key = minimum > 0 ? maximum < 1 ? "research.creature.habitat.ground.range"
                    : "research.creature.habitat.ground.minimum" : "research.creature.habitat.ground.maximum";
                text.Append(Loc.Format(key, Loc.Enum(preference.biome), minimum > 0 ? minimum * 100 : maximum * 100, maximum * 100)).Append('\n');
                any = true;
            }
            if (!any) text.Append(Loc.Text("research.creature.habitat.ground.none")).Append('\n');
        }
        private static float Fraction(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : Mathf.Clamp01(value);
    }
}
