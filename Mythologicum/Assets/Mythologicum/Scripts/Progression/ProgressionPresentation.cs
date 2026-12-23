using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>World map and technology projects. Time continues while these management windows are open.</summary>
    public sealed class ProgressionPresentation : IDisposable
    {
        private readonly ParkProgression progression;
        private readonly StaffWorld staff;
        private readonly ParkEconomy economy;
        public ExpeditionRegionPresentation RegionDetails {get;}
        private readonly GameObject map, research;
        private readonly Text teamsText, regionText, missionPreview, result, fundsText, assignedTeamsText;
        private readonly Button buyTeam, buyRegion, send, fewerTeams, moreTeams;
        private readonly RectTransform teamStrip;
        private readonly List<Image> teamIcons = new List<Image>();
        private readonly TechnologyResearchPresentation researchUI;
        private readonly List<ParkBuildingRecord> centres = new List<ParkBuildingRecord>();
        private readonly List<KeyValuePair<ExpeditionRegion,Button>> pins=new List<KeyValuePair<ExpeditionRegion,Button>>();
        private readonly RectTransform mapArea;
        private readonly ExpeditionMapPresentation mapView;
        private readonly Text regionHeading;
        private readonly Vector2[] pinPositions;
        private readonly Rect[] pinPlacements;
        private Vector2 placedMapSize;
        private bool pinsPlaced;

        private readonly List<KeyValuePair<ExpeditionDifficulty,Button>> difficulties=new List<KeyValuePair<ExpeditionDifficulty,Button>>();
        private ParkBuildingRecord home;
        private ParkBuildingRecord expeditionHome;
        private bool automaticExpeditionHome;
        private string selectedRegion, selectedDifficulty;
        private int teamCount=1;
        public bool IsOpen => map.activeSelf||researchUI.IsOpen;
        public IReadOnlyList<Image> TeamIcons => teamIcons;
        public Image MissionProgressFill { get; }
        public Text MissionProgressText { get; }
        public Text MissionStatusText { get; }
        public ProgressionPresentation(Canvas canvas,ParkProgression progression,StaffWorld staff,ParkEconomy economy,Func<string,string> speciesName,Action<string> openCreature=null)
        {
            this.progression=progression;this.staff=staff;this.economy=economy;
            mapView=ExpeditionMapPresentation.Create(canvas,Close);map=mapView.gameObject;
            var card=mapView.Window;var layout=mapView.Definition;
            mapArea=mapView.MapArea;
            teamsText=mapView.Label(card,"Expedition team availability",layout.teamsRect,null,layout.smallSize,TextAnchor.MiddleCenter);
            teamStrip=ManagementWidgets.Rect(card,"Expedition teams",layout.teamStripRect.position,layout.teamStripRect.size);
            mapView.Panel(card,"Expedition funds plaque",layout.fundsRect,layout.bluePattern,layout.blue);
            mapView.Picture(card,"Funds symbol",new Rect(layout.fundsRect.x+18,layout.fundsRect.y+10,40,40),GameHudDefinition.Current.money).color=layout.gold;
            fundsText=mapView.Label(card,"Expedition funds",new Rect(layout.fundsRect.x+75,layout.fundsRect.y+4,layout.fundsRect.width-100,layout.fundsRect.height-8),null,layout.headingSize,TextAnchor.MiddleRight);
            buyTeam=mapView.Button(card,"Buy team",layout.buyTeamRect,()=>{progression.BuyTeam(home);Refresh();});
            buyRegion=mapView.Button(card,"Buy location",layout.buyRegionRect,()=>{progression.BuyAccess(home,selectedRegion);Refresh();});
            mapView.Label(card,"Mission difficulty",layout.difficultyHeadingRect,"park.progression_presentation.mission_difficulty",layout.bodySize,TextAnchor.MiddleCenter);
            pinPositions=new Vector2[progression.Rules.regions.Length];pinPlacements=new Rect[progression.Rules.regions.Length];
            foreach(var region in progression.Rules.regions)
            {
                var r=region;
                var button=mapView.Button(mapArea,"Map pin "+r.id,new Rect(Vector2.zero,layout.pinSize),()=>SelectRegion(r),"",true);
                UIHoverTooltip.Attach(button,region.name);pins.Add(new KeyValuePair<ExpeditionRegion,Button>(region,button));
            }
            mapView.LayoutChanged=LayoutMapPins;
            float bw=(layout.difficultyRect.width-6*Math.Max(0,progression.Rules.difficulties.Length-1))/Math.Max(1,progression.Rules.difficulties.Length);
            for(int i=0;i<progression.Rules.difficulties.Length;i++)
            {
                var d=progression.Rules.difficulties[i];var rect=layout.difficultyRect;rect.x+=i*(bw+6);rect.width=bw;
                var button=mapView.Button(card,"Difficulty "+d.id,rect,()=>{selectedDifficulty=d.id;Refresh();});
                Loc.Set(button.GetComponentInChildren<Text>(),d.name);difficulties.Add(new KeyValuePair<ExpeditionDifficulty,Button>(d,button));
            }
            var assigned=layout.assignedRect;
            mapView.Panel(card,"Assigned expedition teams",assigned,null,layout.recess);
            fewerTeams=mapView.Button(card,"Fewer expedition teams",new Rect(assigned.x,assigned.y,48,assigned.height),()=>{teamCount=Math.Max(1,teamCount-1);Refresh();},"-");
            moreTeams=mapView.Button(card,"More expedition teams",new Rect(assigned.xMax-48,assigned.y,48,assigned.height),()=>{teamCount=Math.Min(Math.Max(1,progression.AvailableTeams),teamCount+1);Refresh();},"+");
            UIHoverTooltip.Attach(fewerTeams,"expedition.view.fewer_teams");UIHoverTooltip.Attach(moreTeams,"expedition.view.more_teams");
            assignedTeamsText=mapView.Label(card,"Expedition assigned teams",new Rect(assigned.x+55,assigned.y,assigned.width-110,assigned.height),null,layout.bodySize,TextAnchor.MiddleCenter);
            var previewPane=mapView.Panel(card,"Mission briefing",layout.previewRect,null,layout.recess);
            missionPreview=mapView.Label(previewPane,"Expedition mission preview",new Rect(16,10,layout.previewRect.width-32,layout.previewRect.height-20),null,layout.smallSize);
            var requirementPane=mapView.Panel(card,"Expedition availability",layout.requirementsRect,layout.bluePattern,layout.blue);
            result=mapView.Label(requirementPane,"Expedition requirements",new Rect(12,4,layout.requirementsRect.width-24,layout.requirementsRect.height-8),null,layout.smallSize,TextAnchor.MiddleCenter);
            send=mapView.Button(card,"Send expedition",layout.sendRect,()=>{progression.Launch(home,selectedRegion,selectedDifficulty,teamCount);Refresh();});
            Loc.Set(send.GetComponentInChildren<Text>(),"park.progression_presentation.send_expedition");
            AddActionIcon(buyTeam,layout.teamIcon);AddActionIcon(buyRegion,layout.locationIcon);AddActionIcon(send,layout.sendIcon);
            RegionDetails=new ExpeditionRegionPresentation(mapView,speciesName,openCreature);
            regionHeading=RegionDetails.Heading;regionText=RegionDetails.Permit;MissionStatusText=RegionDetails.MissionStatus;
            var progressPane=mapView.Panel(card,"Mission progress rail",layout.progressRect,null,layout.recess,2,10);
            MissionProgressFill=mapView.ProgressFill(progressPane,new Rect(new Vector2(4,4),layout.progressRect.size-new Vector2(8,8)));
            MissionProgressFill.fillAmount=0;
            MissionProgressText=mapView.Label(card,"Selected expedition progress",new Rect(layout.progressRect.xMax+10,layout.progressRect.y-8,64,36),null,layout.bodySize,TextAnchor.MiddleRight);
            selectedRegion=progression.Rules.regions.Length>0?progression.Rules.regions[0].id:null;
            selectedDifficulty=progression.Rules.difficulties.Length>0?progression.Rules.difficulties[0].id:null;

            researchUI = new TechnologyResearchPresentation(canvas, progression, staff, economy);
            research = researchUI.Root;
        }

        private void AddActionIcon(Button button,Sprite sprite)
        {
            var area=((RectTransform)button.transform).rect;
            mapView.Picture(button.transform,"Action symbol",new Rect(18,(area.height-30)*.5f,30,30),sprite).color=mapView.Definition.gold;
            button.GetComponentInChildren<Text>().rectTransform.offsetMin=new Vector2(56,3);
        }
        private static Vector2 PlacePin(Vector2 mapSize,Vector2 desired,Vector2 pinSize,List<Rect> occupied)
        {
            Vector2 origin=new Vector2(Mathf.Clamp(desired.x,0,mapSize.x-pinSize.x),Mathf.Clamp(desired.y,0,mapSize.y-pinSize.y));
            Vector2 best=origin;float bestDistance=float.PositiveInfinity;
            for(int x=-12;x<=12;x++)for(int y=-12;y<=12;y++)
            {
                Vector2 candidate=origin+new Vector2(x*6f,y*6f);
                if(candidate.x<0||candidate.y<0||candidate.x+pinSize.x>mapSize.x||candidate.y+pinSize.y>mapSize.y)continue;
                float distance=(candidate-origin).sqrMagnitude;if(distance>=bestDistance)continue;
                var bounds=new Rect(candidate-new Vector2(2,2),pinSize+new Vector2(4,4));bool blocked=false;
                foreach(Rect other in occupied)if(bounds.Overlaps(other)){blocked=true;break;}
                if(!blocked){best=candidate;bestDistance=distance;}
            }
            occupied.Add(new Rect(best,pinSize));return best;
        }
        private void SelectRegion(ExpeditionRegion region)
        {
            if (!progression.AllowsRegionChoice(region.id)) return;
            selectedRegion=region.id;Refresh();
        }
        private void LayoutMapPins()
        {
            Vector2 size=mapArea.rect.size;
            bool changed=!pinsPlaced||placedMapSize!=size;
            for(int i=0;i<pins.Count;i++)
            {
                var rect=(RectTransform)pins[i].Value.transform;
                if(pinPositions[i]!=mapView.Definition.Position(pins[i].Key)||pinPlacements[i].size!=rect.rect.size
                    ||pinPlacements[i].position!=rect.anchoredPosition){changed=true;break;}
            }
            if(!changed)return;
            pinsPlaced=true;placedMapSize=size;
            var occupied=new List<Rect>();
            for(int i=0;i<pins.Count;i++)
            {
                pinPositions[i]=mapView.Definition.Position(pins[i].Key);
                Vector2 position=pinPositions[i];
                var rect=(RectTransform)pins[i].Value.transform;Vector2 pinSize=rect.rect.size;
                // The pointed end identifies the location, rather than the centre of its badge.
                Vector2 desired=new Vector2(position.x*size.x-pinSize.x/2,(1-position.y)*size.y-pinSize.y);
                rect.anchoredPosition=TopLeft(PlacePin(size,desired,pinSize,occupied));
                mapView.ConnectMarker(pins[i].Value,new Vector2(position.x*size.x,(1-position.y)*size.y));
                pinPlacements[i]=new Rect(rect.anchoredPosition,pinSize);
            }
        }
        private void RefreshRegionChoices()
        {
            LayoutMapPins();
            foreach(var pin in pins)
            {
                var region=pin.Key;
                pin.Value.interactable = progression.AllowsRegionChoice(region.id);
                mapView.SetSelected(pin.Value,region.id==selectedRegion,progression.HasAccess(region.id));
            }
        }
        private static Vector2 TopLeft(Vector2 value)=>new Vector2(value.x,-value.y);
        private static Image MapImage(Transform parent,string name,Vector2 position,Vector2 size)
        {
            var image=ManagementWidgets.Rect(parent,name,position,size).gameObject.AddComponent<Image>();
            image.preserveAspect=true;image.raycastTarget=false;UIThemeElement.Mark(image.gameObject,UIThemeRole.Ignore);return image;
        }
        private void RefreshTeams()
        {
            // Teams are a shared pool, so these are availability slots rather than
            // new persistent worker identities. Include all owned teams from old saves.
            if(teamIcons.Count!=progression.Teams)
            {
                ManagementWidgets.Clear(teamStrip);teamIcons.Clear();
                for(int i=0;i<progression.Teams;i++)
                    teamIcons.Add(MapImage(teamStrip,"Expedition team "+(i+1),Vector2.zero,Vector2.one));
            }
            var artwork=mapView.Definition.teamIcon;
            float spacing=Mathf.Min(52,teamStrip.rect.width/Math.Max(1,teamIcons.Count)),size=Mathf.Min(44,spacing*.85f);
            for(int i=0;i<teamIcons.Count;i++)
            {
                var image=teamIcons[i];bool busy=i>=progression.AvailableTeams;
                image.rectTransform.anchoredPosition=new Vector2(i*spacing,0);image.rectTransform.sizeDelta=Vector2.one*size;
                image.sprite=artwork;
                image.color=busy?new Color(.32f,.32f,.3f,1):mapView.Definition.gold;
            }
            teamsText.text=Loc.Format("expedition.view.teams",progression.AvailableTeams,progression.Teams);
            fundsText.text=Loc.Format("expedition.view.funds",economy.Balance);
        }
        private void RefreshSelectedMission()
        {
            var mission=progression.ActiveMission(selectedRegion);
            float fraction=mission==null?0:Mathf.Clamp01(1-mission.remaining/mission.duration);
            MissionProgressFill.fillAmount=fraction;
            MissionProgressText.text=Loc.Format("expedition.view.progress",fraction*100);
            MissionStatusText.text=mission==null?Loc.Text("expedition.view.no_mission")
                :mission.railTravelSeconds>0&&mission.remaining<=mission.railTravelSeconds?Loc.Format("railway.mission.returning",Math.Ceiling(mission.remaining))
                :mission.railDepartureDelay>mission.duration-mission.remaining?Loc.Format("railway.mission.queued",Math.Ceiling(mission.railDepartureDelay-(mission.duration-mission.remaining)))
                :Loc.Format("expedition.view.in_progress",mission.teams,Math.Ceiling(mission.remaining));
            MissionStatusText.font=LocalizationFonts.For(mapView.Definition.font,MissionStatusText.text);
        }
        public void OpenExpeditions(ParkBuildingRecord building)
        {
            automaticExpeditionHome=building==null;home=building??expeditionHome;
            researchUI.Close();map.SetActive(true);mapView.RefreshLayout();map.transform.SetAsLastSibling();result.text="";
            Refresh();UIThemeApplicator.ApplyAll(map.GetComponentInParent<Canvas>());
        }
        public void OpenResearch(ParkBuildingRecord building)
        {
            map.SetActive(false);researchUI.Open(building);
        }
        public void Close(){map.SetActive(false);researchUI.Close();}
        public void Refresh()
        {
            if(!IsOpen)return;
            if(map.activeSelf) RefreshMap();
            researchUI.Refresh();
        }

        private void ResolveHome(BuildingKind kind)
        {
            centres.Clear();
            if(staff?.Buildings!=null)
            {
                staff.Buildings.Refresh();
                foreach(var building in staff.Buildings.Records)
                    if(building.Footprint.Definition.kind==kind)centres.Add(building);
            }
            if(!centres.Contains(home))home=BestCentre(kind);
            else if(kind==BuildingKind.ExpeditionCentre&&automaticExpeditionHome&&!home.IsOpen)
            {
                var available=BestCentre(kind);if(available!=null&&available.IsOpen)home=available;
            }
            expeditionHome=home;
        }

        private ParkBuildingRecord BestCentre(BuildingKind kind)
        {
            ParkBuildingRecord best=null;int bestScore=-1;
            foreach(var building in centres)
            {
                int score=building.IsOpen?100:0;
                if(score>bestScore){best=building;bestScore=score;}
            }
            return best;
        }

        private void RefreshMap()
        {
            if (!string.IsNullOrEmpty(progression.GuidedChoices?.Region)) selectedRegion = progression.GuidedChoices.Region;
            if (!string.IsNullOrEmpty(progression.GuidedChoices?.Difficulty)) selectedDifficulty = progression.GuidedChoices.Difficulty;
            ResolveHome(BuildingKind.ExpeditionCentre);
            RefreshRegionChoices();RefreshTeams();RefreshSelectedMission();
            teamCount=Mathf.Clamp(teamCount,1,Math.Max(1,Math.Min(progression.AvailableTeams,progression.GuidedChoices?.MaximumTeams??int.MaxValue)));
            bool open=progression.CanUse(home,BuildingKind.ExpeditionCentre);
            buyTeam.GetComponentInChildren<Text>().text=Loc.Format("park.progression_presentation.buy_team_2", progression.NextTeamCost);
            buyTeam.interactable=progression.AllowsTeamPurchase&&open&&progression.Teams<progression.Rules.maximumTeams&&economy.CanAfford(progression.NextTeamCost);
            var region=progression.Region(selectedRegion);var d=progression.Difficulty(selectedDifficulty);bool available=progression.RegionHasCreatures(selectedRegion);
            var mission=progression.ActiveMission(selectedRegion);
            bool busy=mission!=null;
            foreach(var choice in difficulties)
            {
                choice.Value.interactable=!busy&&progression.AllowsDifficultyChoice(choice.Key.id);
                mapView.SetSelected(choice.Value,choice.Key.id==(busy?mission.difficulty:selectedDifficulty));
            }
            fewerTeams.interactable=!busy&&teamCount>1;
            moreTeams.interactable=!busy&&teamCount<progression.AvailableTeams&&(progression.GuidedChoices==null||teamCount<progression.GuidedChoices.MaximumTeams);
            assignedTeamsText.text=Loc.Format("expedition.view.assigned_teams",busy?mission.teams:Math.Min(teamCount,progression.AvailableTeams));
            if (region == null || d == null)
            {
                RegionDetails.Show(null,false);
                missionPreview.text = Loc.Text("park.progression_presentation.no_mission_configured");
                buyRegion.interactable = false; send.interactable = false;result.text="";
                return;
            }
            bool access=progression.HasAccess(selectedRegion);
            RegionDetails.Show(region,access);
            buyRegion.GetComponentInChildren<Text>().text=access?Loc.Text("park.progression_presentation.location_unlocked"):Loc.Format("park.progression_presentation.buy_location_2", region.accessCost.ToString("0"));
            buyRegion.interactable=progression.AllowsRegionChoice(selectedRegion)&&open&&available&&!access&&economy.CanAfford(region.accessCost);
            var eligible=progression.Eligible(selectedRegion,selectedDifficulty);
            missionPreview.text=busy?Loc.Format("expedition.view.active_preview",progression.Difficulty(mission.difficulty)?.DisplayName??mission.difficulty,
                mission.teams,mission.chance*100,mission.duration,mission.quantity)
                :Loc.Format("expedition.map.preview",100*progression.Chance(selectedDifficulty,teamCount),progression.PlannedMissionSeconds(expeditionHome,d),teamCount*d.costPerTeam,
                    d.minimumRating,d.maximumRating,progression.ExpeditionQuantity(d),eligible.Count>0?Loc.Format("expedition.view.eligible_species_count",eligible.Count):Loc.Text("park.progression_presentation.no_eligible_creatures_for_this_difficulty"));
            string block=!progression.AllowsRegionChoice(selectedRegion)||!progression.AllowsDifficultyChoice(selectedDifficulty)?"tutorial.choice_locked"
                :busy?"expedition.view.location_busy":!open?(home==null?"expedition.view.build_centre":"expedition.view.connect_centre")
                :!available?"expedition.view.empty_region":!access?"expedition.view.buy_permit":eligible.Count==0?"expedition.view.choose_difficulty"
                :progression.AvailableTeams<teamCount?"expedition.view.no_teams":!economy.CanAfford(teamCount*d.costPerTeam)?"expedition.view.insufficient_funds":null;
            result.text=block==null?"":Loc.Text(block);
            send.interactable=block==null;
        }
        public void Dispose(){UnityEngine.Object.Destroy(map);researchUI.Dispose();}
    }
}
