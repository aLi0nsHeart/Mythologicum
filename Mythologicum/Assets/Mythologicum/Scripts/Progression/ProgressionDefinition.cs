using System;
using UnityEngine;
namespace Mythologicum
{
    [Serializable] public sealed class ExpeditionRegion
    {
        public string id, name;
        [Tooltip("Geographic group used by the expedition map. Country and cultural origin labels belong to the creature instead.")]
        public ExpeditionContinent continent;
        public string DisplayName => Loc.Resolve(name);
        [Min(0), Tooltip("One-time price to unlock this location.")] public float accessCost = 350f;
        public Vector2 mapPosition;
        public string[] species = Array.Empty<string>();

        internal ExpeditionRegion WithActiveSpecies(Predicate<string> active)
        {
            var copy = (ExpeditionRegion)MemberwiseClone();
            copy.species = Array.FindAll(species ?? Array.Empty<string>(), active);
            return copy;
        }
    }
    [Serializable] public sealed class ExpeditionDifficulty
    {
        public string id, name;
        public string DisplayName => Loc.Resolve(name);
        [Min(0)] public float costPerTeam = 120f;
        [Min(.1f), Tooltip("Base mission duration in simulation seconds, before technology upgrades.")] public float seconds = 60f;
        [Range(0, 1)] public float successChance = .8f;
        [Range(1, 5)] public int minimumRating = 1, maximumRating = 2;
        [Min(1), Tooltip("Number of specimens awarded by a successful mission.")] public int creaturesFound = 2;
    }
    [Serializable] public sealed class TechnologyDefinition
    {
        public string id, name, description;
        public string DisplayName => Loc.Resolve(name);
        public string Description => Loc.Resolve(description);
        [Min(0)] public float cost = 250f;
        [Min(.1f), Tooltip("Researcher work units needed. Multiple employees contribute together.")] public float workSeconds = 45f;
        public string[] prerequisites = Array.Empty<string>();
        public FenceKind[] fences = Array.Empty<FenceKind>();
        public BuildingKind[] buildings = Array.Empty<BuildingKind>();
        [Min(1)] public float staffEfficiency = 1f;
        [Tooltip("Zookeepers can swim in aquarium water and enter through aquarium staff-gate ladders.")]
        public bool keepersCanSwim;
        [Tooltip("Retained for old saves and active projects, hidden from new research choices.")]
        public bool legacyOnly;
        internal TechnologyDefinition HiddenCopy()
        {
            var copy = (TechnologyDefinition)MemberwiseClone();
            copy.legacyOnly = true;
            return copy;
        }
        public bool unlockShotgunners, keeperPredatorDeterrent, unlockParkAlarm;
        [Range(0, 1)] public float expeditionSuccessBonus;
        [Min(.01f)] public float expeditionDurationMultiplier = 1f;
        [Min(0)] public int expeditionCapacityBonus;
    }
    [Serializable] public sealed class ProgressionRules
    {
        [Header("Teams and success")]
        [Min(0), Tooltip("Price of the first team.")] public float teamCost = 250f;
        [Min(0), Tooltip("Extra price for every team already owned.")] public float additionalTeamCost = 100f;
        [Range(0, 1), Tooltip("Success probability added by each team beyond the first.")] public float extraTeamSuccess = .12f;
        [Range(0, 1)] public float maximumSuccess = .95f;
        [Min(1)] public int maximumTeams = 12;
        [Min(.1f)] public float minimumMissionSeconds = 1f;
        [Header("New park starting unlocks")]
        [Min(0)] public int startingTeams;
        [Tooltip("Stable region IDs to unlock for free in newly created parks.")]
        public string[] startingRegions = Array.Empty<string>();
        [Tooltip("Stable technology IDs already researched in newly created parks.")]
        public string[] startingTechnologies = Array.Empty<string>();
        public CreatureStock[] startingCreatures = Array.Empty<CreatureStock>();
        [Header("Basic fence access")]
        [Tooltip("Fence types always available without technology research, including in loaded parks.")]
        public FenceKind[] startingFences = { FenceKind.Wooden };
        [Header("Notifications")]
        [Min(0), Tooltip("Repeated notices with the same event key merge within this many simulation seconds.")]
        public float notificationMergeSeconds = 5f;
        [Header("Locations")]
        public ExpeditionRegion[] regions = DefaultRegions();

        // The map and mission draw share the same per-park roster. Preserve the authored
        // regions, including empty ones, so permits and capture history still resolve.
        public ProgressionRules WithActiveSpecies(Predicate<string> active, Predicate<BuildingKind> unavailable = null)
        {
            var copy = (ProgressionRules)MemberwiseClone();
            copy.regions = Array.ConvertAll(regions, region => region.WithActiveSpecies(active));
            copy.startingCreatures = Array.FindAll(startingCreatures ?? Array.Empty<CreatureStock>(),
                item => item != null && active(item.species));
            if (unavailable != null)
                copy.technologies = Array.ConvertAll(technologies, tech =>
                    tech.buildings?.Length > 0 && !(tech.fences?.Length > 0) && Array.TrueForAll(tech.buildings, unavailable)
                        ? tech.HiddenCopy() : tech);
            return copy;
        }
        [Header("Mission difficulties")]
        public ExpeditionDifficulty[] difficulties = {
            new ExpeditionDifficulty { id="survey", name="park.progression_definition.survey", minimumRating=1, maximumRating=2, successChance=.8f, costPerTeam=120, seconds=60 },
            new ExpeditionDifficulty { id="capture", name="park.progression_definition.capture", minimumRating=2, maximumRating=3, successChance=.6f, costPerTeam=200, seconds=120 },
            new ExpeditionDifficulty { id="dangerous", name="park.progression_definition.dangerous", minimumRating=3, maximumRating=5, successChance=.35f, costPerTeam=350, seconds=180 }
        };
        [Header("Technology projects")]
        public TechnologyDefinition[] technologies = {
            new TechnologyDefinition { id="food-service", name="park.progression_definition.food_services", description="park.progression_definition.unlock_kiosks_to_sell_food_to_hungry_visitors", cost=200,workSeconds=30,buildings=new[]{BuildingKind.Kiosk} },
            new TechnologyDefinition { id="visitor-rest", name="park.progression_definition.visitor_comfort", description="park.progression_definition.unlock_rest_areas_for_tired_visitors", cost=150,workSeconds=25,buildings=new[]{BuildingKind.RestArea} },
            new TechnologyDefinition { id="spiked-fences", name="park.progression_definition.spiked_fences", description="park.progression_definition.prevent_creatures_climbing_out_over_wooden_barriers", cost=250,workSeconds=45,fences=new[]{FenceKind.Spiked} },
            new TechnologyDefinition { id="reinforced-fences", name="park.progression_definition.reinforced_fences", description="park.progression_definition.heavy_barriers_resist_creature_attacks", cost=600,workSeconds=90,prerequisites=new[]{"spiked-fences"},fences=new[]{FenceKind.Heavy} },
            new TechnologyDefinition { id="sanctified-fences", name="park.progression_definition.sanctified_fences", description="park.progression_definition.block_a_spirit_s_ability_to_phase_through_barriers", cost=700,workSeconds=100,prerequisites=new[]{"spiked-fences"},fences=new[]{FenceKind.Sanctified} },
            new TechnologyDefinition { id="deep-fences", name="technology.deep_fences.name", description="technology.deep_fences.description", cost=300,workSeconds=55,fences=new[]{FenceKind.Deep} },
            new TechnologyDefinition { id="aviaries", name="technology.aviaries.name", description="technology.aviaries.description", cost=450,workSeconds=60,fences=new[]{FenceKind.Aviary} },
            new TechnologyDefinition { id="aquariums", name="technology.aquariums.name", description="technology.aquariums.description", cost=450,workSeconds=60,fences=new[]{FenceKind.Aquarium},buildings=new[]{BuildingKind.FishDispenser} },
            new TechnologyDefinition { id="keeper-swimming", name="technology.keeper_swimming.name", description="technology.keeper_swimming.description", cost=350,workSeconds=50,prerequisites=new[]{"aquariums"},keepersCanSwim=true },
            new TechnologyDefinition { id="staff-training", name="park.progression_definition.staff_training", description="park.progression_definition.research_healing_and_fence_repairs_are_25_faster",cost=450,workSeconds=60,staffEfficiency=1.25f },
            new TechnologyDefinition { id="field-equipment", name="park.progression_definition.expedition_equipment", description="park.progression_definition.add_10_percentage_points_to_expedition_success_chances",cost=350,workSeconds=45,expeditionSuccessBonus=.1f },
            new TechnologyDefinition { id="field-logistics", name="park.progression_definition.expedition_logistics", description="park.progression_definition.expeditions_take_25_less_time",cost=500,workSeconds=60,prerequisites=new[]{"field-equipment"},expeditionDurationMultiplier=.75f },
            new TechnologyDefinition {id="ornamental-paths",name="paths.ornamental",description="paths.ornamental.research",cost=150,workSeconds=25},
            new TechnologyDefinition {id="staff-paths",name="paths.staff_only",description="paths.staff_only.research",cost=200,workSeconds=30},
            new TechnologyDefinition {id="scenic-paths",name="paths.scenic",description="paths.scenic.research",cost=250,workSeconds=35},
            new TechnologyDefinition {id="highwalks",name="paths.highwalk",description="paths.highwalk.research",cost=650,workSeconds=75},
            new TechnologyDefinition {id="acoustic-deterrents",name="paths.speaker",description="paths.speaker.research",cost=400,workSeconds=50,buildings=new[]{BuildingKind.Loudspeaker}},
            new TechnologyDefinition {id="field-transport",name="expedition.transport.name",description="expedition.transport.description",cost=500,workSeconds=60,expeditionCapacityBonus=1},
            new TechnologyDefinition {id="heavy-transport",name="expedition.heavy_transport.name",description="expedition.heavy_transport.description",cost=900,workSeconds=90,prerequisites=new[]{"field-transport"},expeditionCapacityBonus=2},
            new TechnologyDefinition { id="shotgunners",name="security.research.shotgunners",description="security.research.shotgunners.description",cost=500,workSeconds=60,unlockShotgunners=true },
            new TechnologyDefinition { id="watchtowers",name="security.research.watchtowers",description="security.research.watchtowers.description",cost=650,workSeconds=75,buildings=new[]{BuildingKind.Watchtower} },
            new TechnologyDefinition { id="bunkers",name="security.research.bunkers",description="security.research.bunkers.description",cost=400,workSeconds=50,unlockParkAlarm=true,buildings=new[]{BuildingKind.Bunker} },
            new TechnologyDefinition { id="keeper-deterrent",name="security.research.deterrent",description="security.research.deterrent.description",cost=450,workSeconds=60,keeperPredatorDeterrent=true },
            new TechnologyDefinition { id="attractions", name="technology.attractions.name", description="technology.attractions.description", cost=200,workSeconds=30,legacyOnly=true },
            new TechnologyDefinition { id="petting-zoo", name="technology.petting_zoo.name", description="technology.petting_zoo.description", cost=150,workSeconds=25,buildings=new[]{BuildingKind.PettingZoo} },
            new TechnologyDefinition { id="viewing-tower", name="technology.viewing_tower.name", description="technology.viewing_tower.description", cost=250,workSeconds=35,buildings=new[]{BuildingKind.ViewingTower} },
            new TechnologyDefinition { id="viewing-window", name="technology.viewing_window.name", description="technology.viewing_window.description", cost=250,workSeconds=35,buildings=new[]{BuildingKind.ViewingWindow} },
            new TechnologyDefinition { id="balloon-ride", name="technology.balloon_ride.name", description="technology.balloon_ride.description", cost=600,workSeconds=75,prerequisites=new[]{"viewing-tower"},buildings=new[]{BuildingKind.BalloonRide} },
            new TechnologyDefinition { id="predator-feeding-gallery", name="technology.predator_feeding_gallery.name", description="technology.predator_feeding_gallery.description", cost=350,workSeconds=45,buildings=new[]{BuildingKind.PredatorFeedingGallery} },
            new TechnologyDefinition { id="trickster-theatre", name="technology.trickster_theatre.name", description="technology.trickster_theatre.description", cost=300,workSeconds=40,buildings=new[]{BuildingKind.TricksterTheatre} },
            new TechnologyDefinition { id="cabinet-of-curiosities", name="technology.cabinet_of_curiosities.name", description="technology.cabinet_of_curiosities.description", cost=200,workSeconds=30,buildings=new[]{BuildingKind.CabinetOfCuriosities} },
            new TechnologyDefinition { id="expedition-pavilion", name="technology.expedition_pavilion.name", description="technology.expedition_pavilion.description", cost=250,workSeconds=35,buildings=new[]{BuildingKind.ExpeditionPavilion} },
            new TechnologyDefinition { id="clockwork-carousel", name="technology.clockwork_carousel.name", description="technology.clockwork_carousel.description", cost=250,workSeconds=35,buildings=new[]{BuildingKind.ClockworkCarousel} },
            new TechnologyDefinition { id="underwater-gallery",name="aquarium.gallery.name",description="aquarium.gallery.description",cost=300,workSeconds=40,prerequisites=new[]{"aquariums"},buildings=new[]{BuildingKind.UnderwaterGallery} },
            new TechnologyDefinition { id="underwater-tunnels",name="aquarium.tunnel.name",description="aquarium.tunnel.description",cost=550,workSeconds=60,prerequisites=new[]{"underwater-gallery"} },
            new TechnologyDefinition { id="aquatic-feeding",name="aquarium.feeding.name",description="aquarium.feeding.description",cost=400,workSeconds=45,prerequisites=new[]{"aquariums"},buildings=new[]{BuildingKind.AquaticFeedingPlatform} },
            new TechnologyDefinition { id="diving-bell",name="aquarium.bell.name",description="aquarium.bell.description",cost=700,workSeconds=75,prerequisites=new[]{"underwater-gallery"},buildings=new[]{BuildingKind.DivingBell} }
        };
        private static ExpeditionRegion[] DefaultRegions() => WorldRegionCatalog.CreateDefaults();
    }
    [CreateAssetMenu(menuName="Mythologicum/Progression settings",fileName="DefaultProgression")]
    public sealed class ProgressionDefinition : ScriptableObject
    {
        public ProgressionRules rules = new ProgressionRules();
        private void OnValidate()
        {
            rules ??= new ProgressionRules();
            rules.maximumTeams = Mathf.Max(1, rules.maximumTeams);
            rules.startingTeams = Mathf.Clamp(rules.startingTeams, 0, rules.maximumTeams);
            rules.minimumMissionSeconds = Mathf.Max(.1f, rules.minimumMissionSeconds);
            rules.notificationMergeSeconds = Mathf.Max(0, rules.notificationMergeSeconds);
            if (rules.difficulties != null) foreach (var difficulty in rules.difficulties)
            {
                if (difficulty == null) continue;
                difficulty.costPerTeam = Mathf.Max(0, difficulty.costPerTeam);
                difficulty.seconds = Mathf.Max(.1f, difficulty.seconds);
                difficulty.successChance = Mathf.Clamp01(difficulty.successChance);
                difficulty.minimumRating = Mathf.Clamp(difficulty.minimumRating, 1, 5);
                difficulty.maximumRating = Mathf.Clamp(difficulty.maximumRating, difficulty.minimumRating, 5);
                difficulty.creaturesFound = Mathf.Max(1, difficulty.creaturesFound);
            }
        }
    }
}
