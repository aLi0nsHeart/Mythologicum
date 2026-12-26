using System;
using UnityEngine;

namespace Mythologicum
{
    public enum TutorialGoal
    {
        Briefing, MoveCamera, RotateCamera, ZoomCamera, PlaceBuilding, OpenBuilding,
        HireStaff, ResearchTechnology, PrepareEnclosure, AddStaffAccess, AddHabitat,
        LaunchExpedition, AcquireCreature, DeliverCreature, InspectCreature, InspectVisitor,
        ReadEncyclopedia, SedateCreature, OrderRelocation, FinishRelocation, OpenManagement, AssignCreatureStudy
    }

    [Serializable] public sealed class TutorialStep
    {
        public string id;
        public string title, dialogue, objective;
        public TutorialGoal goal;
        public BuildingKind building;
        public StaffRole role;
        public string technology, region, species;
        [Min(1)] public int quantity = 1;
    }

    [CreateAssetMenu(menuName = "Mythologicum/Progression/Tutorial", fileName = "FirstParkTutorial")]
    public sealed class TutorialDefinition : ScriptableObject
    {
        public static TutorialDefinition Current => Resources.Load<TutorialDefinition>("Tutorial/FirstParkTutorial");
        [Header("Fixed training park")]
        public MapGenerationOptions map = new MapGenerationOptions { width = 32, depth = 32, seed = 1851, relief = 0, forestDensity = .06f, cityPark = true, ponds = NaturalPondMode.None };
        [Min(0)] public float startingFunds = 30000;
        public string expeditionDifficulty = "survey";
        [Min(1)] public int maximumExpeditionTeams = 1;
        [Min(.1f)] public float checkInterval = .25f;
        [Min(.1f)] public float cameraMoveDistance = 3, cameraRotateDegrees = 15, cameraZoomDistance = 1;
        [Min(0)] public float minimumEnclosureArea = 100;
        [Header("Manager and layout")]
        public Sprite managerPortrait;
        public Font font;
        public string managerName = "tutorial.manager";
        public Vector2 referenceSize = new Vector2(1920, 1080);
        public Rect objectivesRect = new Rect(18, 68, 360, 180);
        public Rect objectiveTitleRect = new Rect(14, 12, 332, 30), objectiveTextRect = new Rect(14, 48, 332, 78);
        public Rect objectiveProgressRect = new Rect(14, 142, 210, 26), reviewRect = new Rect(250, 137, 94, 30);
        public Rect dialogueRect = new Rect(700, 712, 1040, 340);
        public Rect portraitRect = new Rect(18, 16, 175, 308);
        public Rect managerRect = new Rect(218, 16, 796, 34);
        public Rect textRect = new Rect(218, 56, 796, 196);
        public Rect continueRect = new Rect(830, 278, 184, 42);
        public Rect endRect = new Rect(218, 278, 180, 42);
        [Min(12)] public int titleSize = 26, bodySize = 24, objectiveSize = 22;
        public TutorialStep[] steps;

        public static TutorialStep Step(string id, TutorialGoal goal, BuildingKind building = BuildingKind.ParkEntrance,
            StaffRole role = StaffRole.Zookeeper, string technology = "", string region = "", string species = "", int quantity = 1)
            => new TutorialStep { id = id, goal = goal, building = building, role = role, technology = technology,
                region = region, species = species, quantity = quantity, title = "tutorial." + id + ".title",
                dialogue = "tutorial." + id + ".dialogue", objective = "tutorial." + id + ".objective" };

        public static TutorialStep[] FirstParkSteps() => new[] {
            Step("welcome", TutorialGoal.Briefing),
            Step("camera_move", TutorialGoal.MoveCamera), Step("camera_rotate", TutorialGoal.RotateCamera), Step("camera_zoom", TutorialGoal.ZoomCamera),
            Step("entrance", TutorialGoal.PlaceBuilding), Step("paths", TutorialGoal.OpenBuilding),
            Step("laboratory", TutorialGoal.OpenBuilding, BuildingKind.ResearchCentre),
            Step("researchers", TutorialGoal.HireStaff, role: StaffRole.Researcher),
            Step("food_research", TutorialGoal.ResearchTechnology, technology: "food-service"),
            Step("kiosk", TutorialGoal.OpenBuilding, BuildingKind.Kiosk),
            Step("rest_research", TutorialGoal.ResearchTechnology, technology: "visitor-rest"),
            Step("rest_area", TutorialGoal.OpenBuilding, BuildingKind.RestArea),
            Step("containment_research", TutorialGoal.ResearchTechnology, technology: "spiked-fences", species: "Chupacabra"),
            Step("enclosure", TutorialGoal.PrepareEnclosure, species: "Chupacabra"),
            Step("keeper_station", TutorialGoal.OpenBuilding, BuildingKind.ZookeeperHut, species: "Chupacabra"),
            Step("keepers", TutorialGoal.HireStaff, role: StaffRole.Zookeeper, species: "Chupacabra"),
            Step("staff_gate", TutorialGoal.AddStaffAccess, species: "Chupacabra"),
            Step("habitat", TutorialGoal.AddHabitat, species: "Chupacabra"),
            Step("expedition_centre", TutorialGoal.OpenBuilding, BuildingKind.ExpeditionCentre, species: "Chupacabra"),
            Step("expedition", TutorialGoal.LaunchExpedition, region: "central-america", species: "Chupacabra"),
            Step("capture", TutorialGoal.AcquireCreature, region: "central-america", species: "Chupacabra"),
            Step("delivery", TutorialGoal.DeliverCreature, species: "Chupacabra", quantity: 2),
            Step("creature", TutorialGoal.InspectCreature, species: "Chupacabra"),
            Step("study", TutorialGoal.AssignCreatureStudy, species: "Chupacabra"),
            Step("encyclopedia", TutorialGoal.ReadEncyclopedia, species: "Chupacabra"),
            Step("visitors", TutorialGoal.InspectVisitor, species: "Chupacabra"),
            Step("sedation", TutorialGoal.SedateCreature, species: "Chupacabra"),
            Step("relocation", TutorialGoal.OrderRelocation, species: "Chupacabra"),
            Step("transport", TutorialGoal.FinishRelocation, species: "Chupacabra"),
            Step("finances", TutorialGoal.OpenManagement), Step("finish", TutorialGoal.Briefing)
        };
    }
}
