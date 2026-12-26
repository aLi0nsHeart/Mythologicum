using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        public ParkProgression Progression { get; private set; }
        public ExpeditionRailwayWorld Railways {get;private set;}
        private ProgressionPresentation management;
        private ParkManagementPresentation parkManagement;
        private NotificationPresentation notifications;
        private EncyclopediaPresentation encyclopedia;
        private ParkStatusPresentation parkStatus;
        private SimulationSpeedControls speedControls;
        private ParkOverview overview;
        private ParkAlertMonitor alerts;
        private ParkOverlayPresentation overlays;
        public bool ManagementOpen => (management?.IsOpen ?? false)||(parkManagement?.IsOpen ?? false)
            ||(encyclopedia?.IsOpen ?? false)||(notifications?.IsOpen ?? false)||SettingsPresentation.IsOpen;
        internal bool IsActiveSpecies(string id) => Species(id)?.active == true;
        private void InitializeProgression()
        {
            var definition=Resources.Load<ProgressionDefinition>("Progression/DefaultProgression");
            // Legacy stock and missions still need ratings for inactive species.
            var ratings=new Dictionary<string,int>();
            foreach(var creature in creatureCatalog)
            {
                ratings[creature.name]=creature.rating;
            }
            var rules=definition!=null?definition.rules:new ProgressionRules();
            bool Unavailable(BuildingKind kind) => System.Array.Exists(buildingCatalog,
                b => b.kind == kind && !creatureWorld.CanOfferBuilding(b));
            Progression=new ParkProgression(rules.WithActiveSpecies(IsActiveSpecies,Unavailable),economy,buildingConstruction.Network,ratings,
                ()=>Random.value,id=>IsActiveSpecies(id) ? Species(id).displayName : null);
            var hiddenNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var species in creatureCatalog)
                if (!species.active)
                {
                    hiddenNames.Add(species.name);
                    hiddenNames.Add(species.displayName);
                    hiddenNames.Add(species.DisplayName);
                }
            hiddenNames.Remove(null);
            hiddenNames.Remove("");
            bool Hidden(string[] args) => args != null && System.Array.Exists(args, hiddenNames.Contains);
            bool fishFeederHidden = Unavailable(BuildingKind.FishDispenser);
            bool goatFeederHidden = Unavailable(BuildingKind.GoatDispenser);
            Progression.Inbox.Visible = notice =>
                !(fishFeederHidden && notice.bodyId == "park.notification.fish_feeder_empty_body") &&
                !(goatFeederHidden && notice.bodyId == "park.notification.feeder_empty_body") &&
                !Hidden(notice.titleArguments) && !Hidden(notice.bodyArguments) &&
                (notice.key == null || !notice.key.StartsWith("creature-study:", System.StringComparison.Ordinal) ||
                    !hiddenNames.Contains(notice.key.Substring("creature-study:".Length)));
            if(grid.CityPark)Railways=new ExpeditionRailwayWorld(grid,buildingConstruction.Network,Progression,buildingMaterial);
            staffWorld.Progression=Progression;
            visitorWorld.SafetyProgression=Progression;
            fences.Layout.Opened+=edge=>{
                if(!creatureWorld.RestoringSave)Progression.Inbox.PostLocalized("opened-fence",ParkNoticeKind.FenceOpened,"park.notification.fence_opened",
                    "park.notification.fence_opened_body",edge.CellA);
            };
            staffWorld.Research.Finished+=species=>{
                if(!creatureWorld.RestoringSave)Progression.Inbox.PostLocalized("creature-study:"+species.name,ParkNoticeKind.ResearchFinished,
                    "park.notification.creature_study_finished","park.notification.creature_study_finished_body",titleArguments:new[]{species.displayName});
            };
        }
        private void CreateManagementUI()
        {
            Canvas.ForceUpdateCanvases();var canvas=SceneTransition.GameplayCanvas;
            parkStatus=new ParkStatusPresentation(canvas,economy,visitorWorld,creatureWorld,staffWorld);
            management=new ProgressionPresentation(canvas,Progression,staffWorld,economy,id=>Species(id)?.DisplayName??id,id=>OpenCreatureEncyclopedia(Species(id)));
            parkManagement=new ParkManagementPresentation(canvas,buildingConstruction.Network,visitorWorld,creatureWorld,economy);
            parkManagement.ConfigureWeather(Weather);
            parkManagement.ConfigureViewingWindows(() => { int count = 0; foreach (var edge in fences.Layout.Windows) count++; return count; });
            overlays=new ParkOverlayPresentation(canvas,grid,fences.Layout,buildingConstruction.Network,enclosureMap,creatureWorld.IsClear);
            alerts=new ParkAlertMonitor(grid,fences.Layout,buildingConstruction.Network,creatureWorld,visitorWorld,staffWorld,enclosureMap,Progression.Inbox);
            alerts.ResetBaseline();
            speedControls = SimulationSpeedControls.Attach(canvas, showButtons:false);
            InitializeConstructionHistory(canvas);
            encyclopedia=new EncyclopediaPresentation(canvas,creatureCatalog,staffWorld.Research);
            notifications=new NotificationPresentation(canvas,Progression.Inbox,cell=>{
                management.Close();parkManagement.Close();encyclopedia.Close();SelectTool(Tool.None);GetComponent<IsometricCameraController>()?.FocusOn(grid.CellCenter(cell));
            },()=>{SelectTool(Tool.None);management.Close();parkManagement.Close();encyclopedia.Close();},externalHud:true);
            var hud = parkStatus.View;
            hud.ConfigureWeather(Weather, () => { OpenParkManagement(); parkManagement.OpenWeather(); });
            hud.ConfigureNavigation(OpenParkManagement, OpenEncyclopedia,
                () => OpenTechnologies(null), () => OpenExpeditions(null), OpenPauseMenu);
            hud.ConfigureOverlays(ChooseHudOverlay, () => overlays.Mode);
            hud.AdoptUndo(undoConstructionButton); hud.AdoptMail(notifications.LetterButton);
            palette.BindHud(hud);
            overlays.UseHudControls();
            hud.SetMailCount(Progression.Inbox.UnreadCount);
            palette.ConfigureProgression(Progression);
        }
        private void RefreshOverview()
        {
            if (speedControls == null || !speedControls.OverviewHeld || ManagementOpen || GameSaveMenu.IsOpen
                || GameInput.BlocksGameplayInput)
            {
                overview?.Hide();
                return;
            }
            overview ??= new ParkOverview(SceneTransition.GameplayCanvas, parkStatus.View);
            overview.Refresh(view, creatureWorld, staffWorld, visitorWorld);
        }
        private void ChooseHudOverlay(ParkOverlayMode mode)
        {
            if (mode != ParkOverlayMode.Off)
            {
                SelectTool(Tool.None); ClearInspections();
                GetComponent<IsometricCameraController>()?.StopFollowing();
            }
            overlays.SetMode(mode);
        }
        private void OpenExpeditions(ParkBuildingRecord home)
        {SelectTool(Tool.None);parkManagement.Close();encyclopedia.Close();notifications.Close();management.OpenExpeditions(home);}
        private void OpenTechnologies(ParkBuildingRecord home)
        {SelectTool(Tool.None);parkManagement.Close();encyclopedia.Close();notifications.Close();management.OpenResearch(home);}
        private void OpenParkManagement()
        {SelectTool(Tool.None);management.Close();encyclopedia.Close();notifications.Close();parkManagement.Open();}
        private void OpenConstructionMenu()
        {SelectTool(Tool.None);management?.Close();parkManagement?.Close();encyclopedia?.Close();notifications?.Close();}
        private void OpenEncyclopedia()
        {SelectTool(Tool.None);management.Close();parkManagement.Close();notifications.Close();encyclopedia.Open();}
        private void OpenCreatureEncyclopedia(CreatureDefinition species)
        {
            if (encyclopedia == null || !encyclopedia.HasSpecies(species)) return;
            SelectTool(Tool.None);
            management.Close(); parkManagement.Close(); notifications.Close();
            encyclopedia.OpenSpecies(species);
        }
        private void OpenPauseMenu()
        {SelectTool(Tool.None);management.Close();parkManagement.Close();encyclopedia.Close();notifications.Close();GameSaveMenu.TogglePause();}
        public bool CloseManagementWindow()
        {
            if(encyclopedia?.IsOpen==true){encyclopedia.Close();return true;}
            if(parkManagement?.IsOpen==true){parkManagement.Close();return true;}
            if(management?.IsOpen==true){management.Close();return true;}
            if(notifications?.IsOpen==true){notifications.Close();return true;}
            if(palette?.IsOpen==true||tool!=Tool.None){SelectTool(Tool.None);return true;}
            if(parkStatus?.View.CloseControls()==true)return true;
            // Selecting enclosure ground opens its dashboard without starting camera follow.
            var camera = GetComponent<IsometricCameraController>();
            if (enclosurePresentation?.Selected != null || camera?.IsFollowing == true)
            {
                camera?.StopFollowing();
                ClearInspections();
                return true;
            }
            return false;
        }
    }
}
