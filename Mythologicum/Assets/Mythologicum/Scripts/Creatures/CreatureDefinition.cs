using System;
using UnityEngine;

namespace Mythologicum
{
    public enum CreatureDiet { Carnivore, Herbivore, None, Fear, Pescatarian }

    [Flags]
    public enum CreatureTags { None = 0, Goat = 1, Predator = 2, Visitor = 4, Staff = 8, Herbivore = 16, Fish = 32 }

    /// <summary>Editable species rules. Individual needs live in CreatureVitals and CreatureEnergy.</summary>
    [CreateAssetMenu(menuName = "Mythologicum/Creature species", fileName = "NewCreature")]
    public sealed class CreatureDefinition : ScriptableObject
    {
        [Header("Species")]
        [Tooltip("Make this species available in normal play, including research, expeditions and the encyclopedia. Reload the park after changing this. Developer placement uses Manually Placeable independently.")]
        public bool active = true;
        public string displayName = "creature.name.new";
        public string DisplayName => Loc.Resolve(displayName);
        public string alternateName;
        public bool MatchesName(string query) => string.IsNullOrEmpty(query)
            || DisplayName.IndexOf(query, System.StringComparison.CurrentCultureIgnoreCase) >= 0
            || !string.IsNullOrEmpty(alternateName) && Loc.Resolve(alternateName).IndexOf(query, System.StringComparison.CurrentCultureIgnoreCase) >= 0;
        [Min(0),Tooltip("Response to acoustic deterrents. Zero makes this species immune to loudspeakers.")]
        public float noiseSensitivity=1;
        public CreatureDiet diet;
        public bool HuntsPrey => diet==CreatureDiet.Carnivore || diet==CreatureDiet.Pescatarian;
        public bool FishesFromAir => diet == CreatureDiet.Pescatarian && Flight.canFly;
        public CreatureDiet DietCategory => !needsFood ? CreatureDiet.None : feedsOnFear ? CreatureDiet.Fear : diet;
        [Header("Player classification")]
        public CreatureMythology mythology;
        [Tooltip("Localized specific territory, such as Japan. Independent of mythological origin.")]
        public string territory = "creature.territory.unknown";
        [Tooltip("One of the fixed 23 expedition region IDs containing that specific territory. Does not add a new map location.")]
        public string territoryRegion;
        [Tooltip("Optional localized full encyclopedia description, shown at 100% knowledge.")]
        public string biography;
        [Tooltip("Optional localized rumours shown below 50% knowledge. Empty uses creature.biography.<asset name>.rumour from localization.csv.")]
        public string rumourBiography;
        [Tooltip("Optional localized description shown from 50% until 100% knowledge. Empty uses creature.biography.<asset name>.observed.")]
        public string observedBiography;
        [Tooltip("Automatic derives the habitat category from swimming/flight settings. Overrides change labels, not movement rules.")]
        public CreatureHabitatCategory habitatCategory;
        public string Territory => Loc.Resolve(territory);
        public string OriginKey => CreatureTaxonomy.MythologyKey(mythology) ?? origin;
        public CreatureHabitatCategory HabitatCategory => habitatCategory!=CreatureHabitatCategory.Automatic ? habitatCategory
            : Flight.canFly ? CreatureHabitatCategory.Aerial : Aquatic.waterOnly ? CreatureHabitatCategory.Aquatic
            : Aquatic.canSwim ? CreatureHabitatCategory.Amphibious : CreatureHabitatCategory.Terrestrial;
        [Tooltip("Categories other agents use to recognize this species.")]
        public CreatureTags tags;
        [Tooltip("A carnivore can hunt agents with any matching tag.")]
        public CreatureTags preyTags;
        public CreatureTags EdiblePreyTags => diet==CreatureDiet.Pescatarian ? preyTags & CreatureTags.Fish : preyTags;
        [Tooltip("Legacy tag setting retained for existing profiles. Fear now compares threat values.")]
        public CreatureTags fearedTags;
        public bool manuallyPlaceable = true;
        [Tooltip("Suitable for designated safe-contact petting exhibits, subject to the attraction's threat limit.")]
        public bool pettable;
        [Tooltip("Expedition rarity and difficulty tier, independent of combat threat.")]
        [Range(1, 5)] public int rating = 1;

        [Header("Individual personality")]
        [Tooltip("Disable for species that should have identical temperaments. External visitors and staff never roll creature traits.")]
        public bool individualPersonalities = true;
        [Tooltip("Optional species-specific weighted trait pool. Empty uses Creatures/PersonalitySettings.")]
        public CreaturePersonalityDefinition personalities;
        public CreaturePersonalityDefinition PersonalityRules => personalities != null ? personalities : CreaturePersonalityDefinition.Current;

        [Header("Health, combat and origin")]
        [HideInInspector, Tooltip("Legacy origin ID, retained for older profiles and save-history migration.")]
        public string origin = "creature.origin.unknown";
        public string Origin => Loc.Resolve(OriginKey);
        public bool IsDomestic => (tags & (CreatureTags.Goat | CreatureTags.Fish)) != 0
            || mythology == CreatureMythology.Domestic
            || origin == "creature.origin.domestic" || origin == "Domestic";
        /// <summary>Feeder animals and people are simulated actors, not part of the park's creature collection.</summary>
        public bool CountsTowardsParkTotal => !IsDomestic && (tags & (CreatureTags.Visitor | CreatureTags.Staff)) == 0;
        [Min(1f)] public float maximumHealth = 100f;
        [Min(0f)] public float damage = 40f;
        [Tooltip("Visible creatures with a higher threat cause fear, subject to perception and safe barriers.")]
        [Min(0f)] public float threat = 30f;

        [Header("Exhibit appeal")]
        [Tooltip("How interesting this species is to different visitors, from 0 to 1. Independent of real threat, damage and fear.")]
        public CreatureVisitorAppeal visitorAppeal = new CreatureVisitorAppeal();
        public CreatureVisitorAppeal VisitorAppeal => visitorAppeal ?? (visitorAppeal = new CreatureVisitorAppeal());

        [Header("Fear feeding")]
        [Tooltip("Relieves hunger by successfully frightening people rather than dealing damage.")]
        public bool feedsOnFear;
        [Tooltip("Visitors only recognise the danger at scare distance or during and just after a scare.")]
        public bool disguisesThreat;
        [Min(0.1f)] public float scareRange = 3f;
        [Min(0.1f)] public float scareSeconds = 1.5f;
        [Min(0.1f)] public float scareCooldownSeconds = 8f;
        [Tooltip("Maximum distance to approach a person or scarecrow before starting the scare jump, capped by Scare Range.")]
        [Min(0.1f)] public float scareApproachDistance = 1.5f;
        [Tooltip("Can satisfy fear feeding by practising on reachable scarecrows.")]
        public bool canUseScarecrows = true;
        [Min(0f), Tooltip("Height of the visible scare jump. The creature's collider stays on the ground.")]
        public float scareJumpHeight = 1.4f;
        [Min(0f), Tooltip("Visual forward reach during the jump, limited to the current grid cell.")]
        public float scareJumpForward = .65f;
        [Range(0f, .8f), Tooltip("Squash and stretch exaggeration while preparing and landing the scare jump.")]
        public float scareJumpSquash = .25f;

        [Header("Hunger (0 = full; 100 = starving)")]
        [Tooltip("Food-free creatures remain full and do not accumulate hunger.")]
        public bool needsFood = true;
        [Range(0f, 100f)] public float initialHunger = 35f;
        [Min(0f)] public float hungerPerSecond = 2f;
        public float StartingHunger => needsFood ? initialHunger : 0f;
        public float HungerRate => needsFood ? hungerPerSecond : 0f;
        [Range(0f, 100f)] public float huntThreshold = 50f;
        [Tooltip("Hunger relieved by one successful meal.")]
        [Range(0f, 100f)] public float foodRelief = 60f;
        [Min(0.1f)] public float grazeSeconds = 3f;

        [Header("Thirst (0 = hydrated; 100 = dehydrated)")]
        public CreatureThirstSettings thirst = new CreatureThirstSettings();
        public CreatureThirstSettings Thirst => thirst ?? (thirst = new CreatureThirstSettings());

        [Header("Habitat and shelter")]
        public CreatureHabitatSettings habitat = new CreatureHabitatSettings();
        public CreatureHabitatSettings Habitat => habitat ?? (habitat = new CreatureHabitatSettings());
        public CreatureShelterSettings shelter = new CreatureShelterSettings();
        public CreatureShelterSettings Shelter => CreatureShelterSettings.Resolve(this);
        [Header("Aquatic movement and hunting")]
        public CreatureAquaticSettings aquatic = new CreatureAquaticSettings();
        public CreatureAquaticSettings Aquatic => aquatic ?? (aquatic = new CreatureAquaticSettings());

        [Header("Flight and sky abilities")]
        public CreatureFlightSettings flight = new CreatureFlightSettings();
        public CreatureFlightSettings Flight => flight ?? (flight = new CreatureFlightSettings());
        [Header("Momentum and turning")]
        public CreatureLocomotionSettings locomotion = new CreatureLocomotionSettings();
        public CreatureLocomotionSettings Locomotion => locomotion ?? (locomotion = new CreatureLocomotionSettings());
        [Header("Stalking and ambush")]
        public CreatureStalkingSettings stalking = new CreatureStalkingSettings();
        public CreatureStalkingSettings Stalking => stalking ?? (stalking = new CreatureStalkingSettings());
        [Header("Predator attack leap")]
        public CreaturePounceSettings pounce = new CreaturePounceSettings();
        public CreaturePounceSettings Pounce => pounce ?? (pounce = new CreaturePounceSettings());
        [Header("Shoreline luring")]
        public CreatureLureSettings lure = new CreatureLureSettings();
        public CreatureLureSettings Lure => lure ?? (lure = new CreatureLureSettings());

        [Header("Energy (100 = rested; 0 = exhausted)")]
        [Range(0f, 100f)] public float initialEnergy = 100f;
        [Tooltip("Energy consumed each awake second. Sleep replenishes energy instead.")]
        [Min(0f)] public float energyDrainPerSecond = 0.35f;
        [Tooltip("Energy consumption multiplier while hunting, fleeing, or attacking.")]
        [Min(1f)] public float strenuousEnergyMultiplier = 3f;
        [Tooltip("Seek sleep when energy reaches this level.")]
        [Range(0f, 100f)] public float sleepThreshold = 20f;
        [Tooltip("Resume normal activity after recovering this much energy.")]
        [Range(0f, 100f)] public float wakeThreshold = 85f;
        [Min(0f)] public float sleepRecoveryPerSecond = 8f;

        [Header("Sleep and climbing")]
        [Tooltip("Time spent settling into new surroundings before non-urgent fence climbing. Severe hunger, exhaustion and fleeing override this caution.")]
        [Min(0f)] public float settlingSeconds = 45f;
        [Tooltip("Must reach and climb a tree before sleep can restore energy.")]
        public bool requiresTreeForSleep;
        [Tooltip("Can climb wooden, reinforced and deep fences. Spiked fences block climbing.")]
        public bool canClimbWoodenFences;
        [Tooltip("Can phase through ordinary barriers while very hungry, or without a hunger gate for food-free species. Sanctified barriers still stop phasing.")]
        public bool canPhaseFences;
        [Range(0f, 100f)] public float phaseHungerThreshold = 80f;
        [Tooltip("Its normal escape method is to try breaking a fence. Damage still requires agitation and is limited to one strike per escape intention.")]
        public bool canBreakFences;
        [Tooltip("Must reach a gravestone before sleeping.")]
        public bool requiresGravestoneForSleep;
        [Tooltip("Must dig into clear natural ground to sleep. Paved, occupied or steep ground cannot host a burrow.")]
        public bool requiresBurrowForSleep;
        [Tooltip("Can dig under fences during an escape intention. Buried fence foundations can block this method.")]
        public bool canBurrowFences;
        [Min(.1f), Tooltip("Seconds to enter or leave a sleeping burrow, or cross underneath one fence.")]
        public float burrowSeconds = 2f;
        [Min(.1f), Tooltip("Visible depth below the ground while burrowing or sleeping.")]
        public float burrowDepth = 1f;
        [Range(0f, 100f)] public float burrowEnergyCost = 5f;
        [Min(0.1f)] public float treeClimbSeconds = 1.5f;
        [Min(0.1f)] public float fenceClimbSeconds = 2f;
        [Min(0.1f)] public float failedClimbSeconds = 1.2f;
        [Tooltip("Minimum delay before retrying a failed fence climb.")]
        [Min(0.1f)] public float climbRetrySeconds = 8f;
        [Range(0f, 100f)] public float climbEnergyCost = 5f;

        [Header("Fear (0 = calm; 100 = terrified)")]
        [Min(0f)] public float fearGainPerSecond = 50f;
        [Min(0f)] public float fearRecoveryPerSecond = 15f;
        [Range(0f, 100f)] public float fleeThreshold = 20f;

        [Header("Movement and perception")]
        [Min(0.1f)] public float walkSpeed = 1.5f;
        [Min(0.1f)] public float runSpeed = 4.5f;
        [Min(0.1f)] public float visionRange = 14f;
        [Tooltip("Maximum distance at which visible threats cause fear, independently of food detection.")]
        [Min(0.1f)] public float fearRange = 14f;
        [Min(0.1f)] public float interactionRange = 1.2f;
        [Tooltip("Seconds between expensive perception and route decisions.")]
        [Min(0.05f)] public float decisionInterval = 0.35f;

        [Header("Environment and space")]
        [Tooltip("Minimum physically accessible area, in square metres. Applies inside and outside enclosures.")]
        [Min(0f)] public float minimumSpace = 48f;
        [Tooltip("Trees needed nearby for environmental satisfaction.")]
        [Min(0)] public int requiredTrees;
        [Min(0)] public int requiredGravestones;
        [Min(0.1f)] public float environmentRadius = 12f;
        [Range(0f, 1f), Tooltip("Minimum fraction of nearby accessible natural ground needed as open meadow. Zero disables this need.")]
        public float minimumOpenGroundFraction;
        [Tooltip("Prefers to rest on the ground in tree shade when a nearby tree is reachable; never climbs into the tree.")]
        public bool prefersTreeShadeForSleep;

        [Header("Social needs")]
        [Tooltip("Desired nearby companions of the same species, excluding this animal.")]
        [Min(0)] public int minimumCompanions;
        [Tooltip("Maximum nearby companions; -1 means no maximum. Zero means solitary.")]
        public int maximumCompanions = -1;
        [Min(0.1f)] public float herdRange = 12f;
        [Min(0.1f)] public float socializingSeconds = 3f;
        [Min(1f)] public float socializingEnergyMultiplier = 2f;

        [Header("Happiness")]
        [Tooltip("Additional species behaviour and happiness weights. Weights are normalized automatically; they do not need to add up to one.")]
        public CreatureBehaviourSettings behaviour = new CreatureBehaviourSettings();
        public CreatureBehaviourSettings Behaviour => behaviour ?? (behaviour = new CreatureBehaviourSettings());
        [Tooltip("Below this happiness, agitation gradually intensifies.")]
        [Range(0f, 100f)] public float happinessThreshold = 50f;
        [Tooltip("Maximum happiness points gained or lost each second.")]
        [Min(0f)] public float happinessChangePerSecond = 4f;

        [Header("Escape intentions (chance per minute)")]
        [Range(0f, 1f)] public float randomEscapeChance = 0.0005f;
        [Range(0f, 1f)] public float hungryEscapeChance = 0.3f;
        [Range(0f, 1f)] public float agitatedEscapeChance = 0.35f;
        [Range(0f, 1f)] public float crowdedEscapeChance = 0.35f;
        [Min(1f)] public float escapeRetrySeconds = 30f;
        [Header("Behaviour timing")]
        [Min(0f)] public float pauseMinSeconds = 1.5f;
        [Min(0f)] public float pauseMaxSeconds = 4f;
        [Tooltip("Seconds a hunter remembers prey after losing sight of it.")]
        [Min(0f)] public float preyMemorySeconds = 5f;
        [Min(0.1f)] public float attackSeconds = 0.8f;
        [Min(0.1f)] public float feedingSeconds = 4f;
        [Tooltip("Preferred distance from a threat before settling down.")]
        [Min(0.1f)] public float fleeSafeDistance = 6f;
        [Min(1f)] public float agitatedSpeedMultiplier = 1.35f;

        [Header("Presentation")]
        [Tooltip("Optional visual prefab. Movement and collisions remain controlled by the creature simulation.")]
        public GameObject visualPrefab;
        [Tooltip("Optional alternatives to the main model. Keep their order stable for saved parks.")]
        public GameObject[] additionalVisuals;
        public int VisualVariantCount => 1 + (additionalVisuals?.Length ?? 0);
        public GameObject VisualFor(int variant) => variant > 0 && variant < VisualVariantCount
            && additionalVisuals[variant - 1] != null ? additionalVisuals[variant - 1] : visualPrefab;
        public Vector3 visualScale = Vector3.one;
        [Min(0), Tooltip("Width of the portrait in model units. Zero uses automatic framing.")]
        public float portraitDiameter;
        [Tooltip("Offset from the head joint in model axes when a portrait width is set.")]
        public Vector3 portraitOffset;
        [Tooltip("Direction from the portrait centre to the camera in model axes. Zero uses the default view.")]
        public Vector3 portraitCameraDirection;

        [Header("Placeholder appearance and simulation bounds")]
        public Color color = new Color(0.85f, 0.8f, 0.65f);
        public CreaturePlaceholderKind placeholderKind;
        public Color placeholderAccentColor = new Color(.65f, .52f, .3f);
        public Color placeholderDetailColor = new Color(.12f, .1f, .08f);
        public Vector3 bodyScale = new Vector3(0.8f, 0.8f, 1.1f);

        private void OnValidate()
        {
            if(!Enum.IsDefined(typeof(CreatureDiet),diet))diet=CreatureDiet.None;
            if(!Enum.IsDefined(typeof(CreatureMythology),mythology))mythology=CreatureMythology.Unspecified;
            if(!Enum.IsDefined(typeof(CreatureHabitatCategory),habitatCategory))habitatCategory=CreatureHabitatCategory.Automatic;
            if(string.IsNullOrWhiteSpace(territory))territory="creature.territory.unknown";
            if(CreatureTaxonomy.ValidCaptureRegion(territoryRegion))territoryRegion=CreatureTaxonomy.CanonicalCaptureRegion(territoryRegion);
            maximumHealth = Mathf.Max(1f, maximumHealth);
            damage = Mathf.Max(0f, damage); threat = Mathf.Max(0f, threat);
            VisitorAppeal.Validate();
            Habitat.Validate();
            Thirst.Validate(); shelter?.Validate(); Aquatic.Validate();
            Flight.Validate(); Stalking.Validate(); Lure.Validate();
            Locomotion.Validate();
            Pounce.Validate();
            scareApproachDistance = Mathf.Max(.1f, scareApproachDistance);
            scareJumpHeight = Mathf.Max(0f, scareJumpHeight); scareJumpForward = Mathf.Max(0f, scareJumpForward);
            scareJumpSquash = Mathf.Clamp(scareJumpSquash, 0f, .8f);
            pauseMinSeconds = Mathf.Max(0f, pauseMinSeconds);
            pauseMaxSeconds = Mathf.Max(pauseMinSeconds, pauseMaxSeconds);
            sleepThreshold = Mathf.Clamp(sleepThreshold, 0f, 99.9f);
            wakeThreshold = Mathf.Clamp(wakeThreshold, sleepThreshold + .1f, 100f);
            minimumCompanions = Mathf.Max(0, minimumCompanions);
            maximumCompanions = maximumCompanions < 0 ? -1 : Mathf.Max(minimumCompanions, maximumCompanions);
            decisionInterval = Mathf.Max(.05f, decisionInterval);
            minimumSpace = Mathf.Max(0f, minimumSpace);
            requiredTrees = Mathf.Max(0, requiredTrees); requiredGravestones = Mathf.Max(0, requiredGravestones);
            burrowSeconds = Mathf.Max(.1f, burrowSeconds); burrowDepth = Mathf.Max(.1f, burrowDepth);
            burrowEnergyCost = Mathf.Clamp(burrowEnergyCost, 0f, 100f);
            minimumOpenGroundFraction = Mathf.Clamp01(minimumOpenGroundFraction);
            Behaviour.Validate();
        }
    }

    /// <summary>Visitor interest is separate from an animal's ability to harm or frighten someone.</summary>
    [Serializable]
    public sealed class CreatureVisitorAppeal
    {
        [Range(0f, 1f), Tooltip("Interest for visitors seeking spectacular or dangerous exhibits. Does not change actual danger.")]
        public float thrill = .5f;
        [Range(0f, 1f), Tooltip("Interest for Wonderlust visitors seeking magical, beautiful or mysterious creatures.")]
        public float wonder = .5f;
        [Range(0f, 1f), Tooltip("Interest for adventurous visitors, in addition to their separate rarity and discovery preferences.")]
        public float adventure = .5f;
        [Range(0f, 1f), Tooltip("Interest for children seeking approachable, playful or charming creatures. Does not make an animal safe.")]
        public float children = .5f;

        public static float Normalize(float value) => float.IsNaN(value) || float.IsInfinity(value)
            ? .5f : Math.Max(0f, Math.Min(1f, value));

        public void Validate()
        {
            thrill = Normalize(thrill); wonder = Normalize(wonder);
            adventure = Normalize(adventure); children = Normalize(children);
        }
    }

    /// <summary>Extra species tuning; plain data so need evaluation remains testable without a Unity scene.</summary>
    [Serializable]
    public sealed class CreatureBehaviourSettings
    {
        [Header("Happiness contribution weights")]
        [Range(0f, 100f), Tooltip("Happiness of newly placed or dispensed creatures. Saved individuals retain their saved happiness.")]
        public float initialHappiness = 75f;
        [Min(0f)] public float hungerWeight = .30f;
        [Min(0f), Tooltip("Influence of hydration on happiness for species that require water.")]
        public float thirstWeight = .20f;
        [Min(0f), Tooltip("Influence of energy on happiness. Zero disables exhaustion-related unhappiness and distress.")]
        public float energyWeight = .20f;
        [Min(0f)] public float fearWeight = .10f;
        [Min(0f)] public float environmentWeight = .25f;
        [Min(0f)] public float spaceWeight = .20f;
        [Min(0f)] public float herdWeight = .15f;

        [Header("Serious unmet needs")]
        [Range(0f, 100f), Tooltip("Individual satisfaction below this score creates distress, even when other needs are met. Zero disables this rule.")]
        public float criticalNeedThreshold = 40f;
        [Range(0f, 100f), Tooltip("Maximum target happiness when any enabled need is completely unmet. The limit eases toward 100 at Critical Need Threshold.")]
        public float criticalHappinessCap = 20f;
        [Range(0f, 1f), Tooltip("Agitation caused by one completely unmet need. Multiple serious deficits combine toward one.")]
        public float criticalAgitation = .85f;
        [Range(0f, 100f), Tooltip("Satisfaction below this score is listed as an unmet need in the creature panel.")]
        public float unmetNeedThreshold = 80f;

        [Header("Agitation response")]
        [Min(0f), Tooltip("Maximum agitation increase per simulation second, on a zero-to-one scale.")]
        public float agitationBuildPerSecond = .20f;
        [Min(0f), Tooltip("Maximum agitation decrease per simulation second once conditions improve.")]
        public float agitationRecoveryPerSecond = .08f;

        [Header("Socializing and local exploration")]
        [Min(.1f), Tooltip("Maximum distance in metres for starting and continuing a social interaction.")]
        public float socialInteractionRange = 3f;
        [Min(.05f), Tooltip("Clear space in metres between the two creatures' body radii while socializing.")]
        public float socialBodyGap = .3f;
        [Range(.1f,1f), Tooltip("Fraction of walking speed used to settle into a social position.")]
        public float socialPositionSpeed = .5f;
        [HideInInspector, Min(1), Tooltip("Legacy wander search budget. Movement now uses wanderRadiusMetres.")]
        public int wanderSearchSteps = 4;
        [Min(.1f), Tooltip("World-space wandering radius in metres, independent of construction tile size.")]
        public float wanderRadiusMetres = 8f;
        [Min(1), Tooltip("Maximum grid steps examined while looking for edible ground vegetation.")]
        public int grazingSearchSteps = 5;
        [Range(0f, 1f), Tooltip("Multiplier on ordinary pause duration at maximum agitation.")]
        public float agitatedPauseMultiplier = .4f;
        [Min(.05f), Tooltip("Seconds between habitat and herd measurements. Shorter values use more CPU.")]
        public float needsCheckSeconds = .5f;

        [Header("Urgency and escape attempts")]
        [Range(0f, 100f), Tooltip("Hunger that overrides initial settling caution when seeking food or shelter.")]
        public float urgentHunger = 80f;
        [Range(0f, 100f), Tooltip("Energy low enough to override settling caution when seeking a sleeping site.")]
        public float urgentEnergy = 8f;
        [Min(.1f), Tooltip("Seconds before retrying an unsuccessful sleep search. Other urgent needs can be addressed meanwhile.")]
        public float sleepSearchRetrySeconds = 5f;
        [Range(0f, 100f), Tooltip("Hunger where hunger-driven escape pressure begins; it reaches full strength at 100.")]
        public float escapeHungerStart = 75f;
        [Range(0f, 1f), Tooltip("Cap on combined escape intention chance per simulation minute.")]
        public float maximumEscapeChance = .95f;
        [Min(.1f), Tooltip("Maximum duration of one escape intention, in seconds.")]
        public float escapeAttemptSeconds = 30f;
        [Min(.05f)] public float crowdingCheckSeconds = .5f;
        [Min(1), Tooltip("Local search distance, in grid steps, when leaving through a gap or moving away from a crowd.")]
        public int escapeSearchSteps = 6;
        [Min(0f), Tooltip("Preference score for ground beyond Flee Safe Distance, reduced by travel steps. Higher values favour reaching safety over moving farther while still exposed.")]
        public float safeEscapeScore = 1000f;

        [Header("Special abilities and combat effort")]
        [Min(.1f), Tooltip("Seconds to phase through a fence.")]
        public float phaseSeconds = 1.5f;
        [Range(0f, 100f), Tooltip("Immediate fear points caused by a successful scare.")]
        public float scareFearImpulse = 15f;
        [Min(0f), Tooltip("Immediate fear after surviving a hit, expressed as seconds of the victim's normal fear gain.")]
        public float attackFearSeconds = .25f;
        [Range(0f, 100f)] public float fenceStrikeEnergyCost = 1f;
        // Retained for compatibility with earlier profile assets. Escape intentions
        // now always allow a single strike, independently of this legacy value.
        [HideInInspector] public int maximumFenceStrikes = 1;

        public void Validate()
        {
            initialHappiness = Mathf.Clamp(initialHappiness, 0, 100);
            hungerWeight = Mathf.Max(0, hungerWeight); fearWeight = Mathf.Max(0, fearWeight);
            thirstWeight = Mathf.Max(0, thirstWeight);
            energyWeight = FiniteRange(energyWeight, .20f, 0f, float.MaxValue);
            criticalNeedThreshold = FiniteRange(criticalNeedThreshold, 40f, 0f, 100f);
            criticalHappinessCap = FiniteRange(criticalHappinessCap, 20f, 0f, 100f);
            criticalAgitation = FiniteRange(criticalAgitation, .85f, 0f, 1f);
            unmetNeedThreshold = FiniteRange(unmetNeedThreshold, 80f, 0f, 100f);
            agitationBuildPerSecond = FiniteRange(agitationBuildPerSecond, .20f, 0f, float.MaxValue);
            agitationRecoveryPerSecond = FiniteRange(agitationRecoveryPerSecond, .08f, 0f, float.MaxValue);
            sleepSearchRetrySeconds = FiniteRange(sleepSearchRetrySeconds, 5f, .1f, float.MaxValue);
            environmentWeight = Mathf.Max(0, environmentWeight); spaceWeight = Mathf.Max(0, spaceWeight);
            herdWeight = Mathf.Max(0, herdWeight);
            socialInteractionRange = Mathf.Max(.1f, socialInteractionRange);
            wanderSearchSteps = Mathf.Max(1, wanderSearchSteps); grazingSearchSteps = Mathf.Max(1, grazingSearchSteps);
            wanderRadiusMetres = Mathf.Max(.1f, wanderRadiusMetres);
            agitatedPauseMultiplier = Mathf.Clamp01(agitatedPauseMultiplier);
            needsCheckSeconds = Mathf.Max(.05f, needsCheckSeconds); crowdingCheckSeconds = Mathf.Max(.05f, crowdingCheckSeconds);
            urgentHunger = Mathf.Clamp(urgentHunger, 0, 100); urgentEnergy = Mathf.Clamp(urgentEnergy, 0, 100);
            escapeHungerStart = Mathf.Clamp(escapeHungerStart, 0, 100); maximumEscapeChance = Mathf.Clamp01(maximumEscapeChance);
            escapeAttemptSeconds = Mathf.Max(.1f, escapeAttemptSeconds); escapeSearchSteps = Mathf.Max(1, escapeSearchSteps);
            safeEscapeScore = Mathf.Max(0, safeEscapeScore);
            phaseSeconds = Mathf.Max(.1f, phaseSeconds); scareFearImpulse = Mathf.Clamp(scareFearImpulse, 0, 100);
            attackFearSeconds = Mathf.Max(0, attackFearSeconds); fenceStrikeEnergyCost = Mathf.Clamp(fenceStrikeEnergyCost, 0, 100);
            maximumFenceStrikes = Mathf.Max(1, maximumFenceStrikes);
        }

        private static float FiniteRange(float value, float fallback, float minimum, float maximum)
            => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(minimum, Math.Min(maximum, value));
    }
}
