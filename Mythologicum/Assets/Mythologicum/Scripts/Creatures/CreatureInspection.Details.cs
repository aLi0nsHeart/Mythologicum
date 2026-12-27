using System;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class CreatureInspection
    {
        private string DetailedReport()
        {
            CreatureDefinition definition = selected.Definition;
            CreatureNeedScores needs = selected.Wellbeing.Scores;
            string herd = definition.maximumCompanions < 0
                ? Loc.Format("creature.group.unbounded", definition.minimumCompanions + 1)
                : Loc.Format("creature.group.range", definition.minimumCompanions + 1, definition.maximumCompanions + 1);
            string reasons = Loc.Text("creature.reason.curiosity");
            if (selected.Vitals.Hunger > definition.Behaviour.escapeHungerStart) reasons += Loc.Text("creature.reason.hunger");
            if (selected.Wellbeing.Agitation > 0f) reasons += Loc.Text("creature.reason.agitation");
            if (selected.Crowding > 0f) reasons += Loc.Text("creature.reason.space");

            string report = Loc.Format("creature.info.vitals", Loc.Enum(selected.Activity), definition.Origin, definition.rating,
                selected.Health.Current, selected.Health.Maximum, definition.damage, definition.threat,
                selected.Wellbeing.Happiness, selected.Wellbeing.Agitation > 0f ? Loc.Text("creature.info.agitated") : "",
                selected.Vitals.Hunger, selected.Vitals.Fear, selected.Energy.Energy, selected.Energy.Exhaustion)
                + Loc.Format("creature.info.wellbeing", needs.Happiness, selected.Wellbeing.Agitation * 100f, UnmetNeedsInformation(needs.UnmetNeeds))
                + (!definition.needsFood ? Loc.Text("creature.info.no_food_needed") : "")
                + (definition.Thirst.needsWater ? Loc.Format("habitat.creature.thirst", selected.Vitals.Thirst, 100f - selected.Vitals.Thirst)
                    : Loc.Text("habitat.creature.no_water"))
                + ShelterInformation(definition)
                + AquaticInformation(definition)
                + Loc.Format("creature.info.environment", needs.Environment, selected.NearbyTrees, definition.requiredTrees)
                + BiomeInformation(definition)
                + (definition.minimumOpenGroundFraction > 0f
                    ? Loc.Format("creature.info.meadow", selected.NearbyOpenGroundFraction * 100f, definition.minimumOpenGroundFraction * 100f) : "")
                + (definition.requiredGravestones > 0 || definition.requiresGravestoneForSleep
                    ? Loc.Format("creature.info.gravestones", selected.NearbyGravestones, definition.requiredGravestones) : "")
                + Loc.Format("creature.info.space_herd_escape", needs.Space, selected.AccessibleArea, definition.minimumSpace,
                    needs.Herd, selected.Companions + 1, herd, selected.Crowding * 100f,
                    selected.EscapeChancePerMinute * 100f, reasons, selected.EscapeStatus);
            if (selected.IsSedated) report += Loc.Format("creature.info.sedation", selected.SedationRemaining);
            report += Loc.Format("creature.personality.details", selected.Personality.Name, selected.Personality.Description,
                CreaturePersonalityDefinition.Multiplier(selected.Personality.fearGain),
                CreaturePersonalityDefinition.Multiplier(selected.Personality.fearRecovery), selected.EscapePressure,
                CreaturePersonalityDefinition.Multiplier(selected.Personality.herdDissatisfaction));
            if(definition.Aquatic.requiresLand)report+="\n"+Loc.Format("creature.inspection.aquatic_survival",selected.ReachableDryLandArea,selected.AquariumExposure,definition.Aquatic.maximumAquariumSeconds);
            if (selected.ScarecrowTarget.HasValue && (selected.Activity == CreatureActivity.Hunting || selected.Activity == CreatureActivity.Scaring))
                report += Loc.Text("creature.scare.practice");
            if (!string.IsNullOrEmpty(selected.StaffStatus)) report += Loc.Format("creature.info.staff", selected.StaffStatus);
            if (researchNotes != null) report += Loc.Format("creature.info.research_notes", researchNotes(definition));
            return report;
        }

        private static string UnmetNeedsInformation(CreatureUnmetNeeds needs)
        {
            if (needs == CreatureUnmetNeeds.None) return Loc.Text("creature.needs.none");
            string result = "";
            void Add(CreatureUnmetNeeds need, string id)
            {
                if ((needs & need) == 0) return;
                result = result.Length == 0 ? Loc.Text(id) : Loc.Format("creature.needs.list", result, Loc.Text(id));
            }
            Add(CreatureUnmetNeeds.Hunger, "creature.needs.hunger");
            Add(CreatureUnmetNeeds.Thirst, "creature.needs.thirst");
            Add(CreatureUnmetNeeds.Exhaustion, "creature.needs.exhaustion");
            Add(CreatureUnmetNeeds.Fear, "creature.needs.fear");
            Add(CreatureUnmetNeeds.Trees, "creature.needs.trees");
            Add(CreatureUnmetNeeds.Gravestones, "creature.needs.gravestones");
            Add(CreatureUnmetNeeds.Ground, "creature.needs.ground");
            Add(CreatureUnmetNeeds.Shelter, "creature.needs.shelter");
            Add(CreatureUnmetNeeds.FishingWater, "creature.needs.fishing_water");
            Add(CreatureUnmetNeeds.Space, "creature.needs.space");
            Add(CreatureUnmetNeeds.Herd, "creature.needs.herd");
            Add(CreatureUnmetNeeds.OpenGround, "creature.needs.open_ground");
            return result;
        }

        private string ShelterInformation(CreatureDefinition definition)
        {
            var shelter = definition.Shelter;
            string description = definition.Flight.requiresTreeNest ? "habitat.creature.sleep.tree_nest"
                : shelter.mode == CreatureShelterMode.TreeCanopy ? "habitat.creature.sleep.canopy"
                : shelter.mode == CreatureShelterMode.TreeShade ? shelter.requiredForSleep ? "habitat.creature.sleep.shade_required" : "habitat.creature.sleep.shade"
                : shelter.mode == CreatureShelterMode.Gravestone ? "habitat.creature.sleep.grave"
                : shelter.mode == CreatureShelterMode.StonePerch ? "habitat.creature.sleep.perch"
                : shelter.mode == CreatureShelterMode.Burrow ? "habitat.creature.sleep.burrow"
                : shelter.mode == CreatureShelterMode.Cave ? "habitat.creature.sleep.cave"
                : shelter.mode == CreatureShelterMode.Water ? "aquatic.creature.sleep.water" : "habitat.creature.sleep.ground";
            return Loc.Text(description) + Loc.Format("habitat.creature.shelter", Loc.Enum(shelter.mode),
                Loc.Text(shelter.requiredForSleep ? "habitat.creature.required" : "habitat.creature.preferred"),
                Loc.Text(selected.HasShelter ? "habitat.creature.available" : "habitat.creature.missing"), selected.ShelterSatisfaction)
                + (selected.ShelterRetreat ? Loc.Text("habitat.creature.retreating") : "");
        }

        private string AquaticInformation(CreatureDefinition definition)
        {
            var water = definition.Aquatic;
            if (definition.FishesFromAir)
                return Loc.Format("habitat.creature.fishing_water", selected.ReachableWaterArea, water.preferredWaterArea, water.minimumSwimDepth);
            if (!water.canSwim) return "";
            return Loc.Format("aquatic.creature.water_habitat", selected.ReachableWaterArea,
                water.preferredWaterArea, selected.WaterSatisfaction)
                + (water.dragPreyToWater ? Loc.Text("aquatic.creature.water_hunting") : "");
        }

        private string BiomeInformation(CreatureDefinition definition)
        {
            var fractions = selected.NearbyBiomeFractions;
            string result = Loc.Format("habitat.creature.biomes", selected.BiomeSatisfaction,
                fractions[0] * 100, fractions[1] * 100, fractions[2] * 100, fractions[3] * 100, fractions[4] * 100, fractions[5] * 100);
            foreach (var preference in definition.Habitat.preferences ?? Array.Empty<CreatureBiomePreference>())
            {
                if (preference == null || preference.weight <= 0) continue;
                if (preference.minimumFraction > 0)
                    result += Loc.Format("habitat.creature.biome_minimum", Loc.Enum(preference.biome), preference.minimumFraction * 100);
                if (preference.maximumFraction < 1)
                    result += Loc.Format("habitat.creature.biome_maximum", Loc.Enum(preference.biome), preference.maximumFraction * 100);
            }
            return result;
        }
    }
}
