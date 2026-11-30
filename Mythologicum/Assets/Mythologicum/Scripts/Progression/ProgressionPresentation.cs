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
        private readonly Func<string,string> speciesName;
        private readonly GameObject map, research;
        private readonly Text teamsText, regionText, missionPreview, result, fundsText, assignedTeamsText;
        private readonly Button buyTeam, buyRegion, send, fewerTeams, moreTeams;
        private readonly RectTransform teamStrip;
        private readonly List<Image> teamIcons = new List<Image>();
        private readonly TechnologyResearchPresentation researchUI;
        private readonly List<ParkBuildingRecord> centres = new List<ParkBuildingRecord>();
        private readonly List<KeyValuePair<ExpeditionRegion,Button>> pins=new List<KeyValuePair<ExpeditionRegion,Button>>();
        private readonly RectTransform mapArea;
        private readonly ExpeditionMapGraphic mapGraphic;
        private readonly Vector2[] pinPositions;
        private readonly Rect[] pinPlacements;
        private Vector2 placedMapSize;
        private bool pinsPlaced;
        private static readonly Vector2 PinSize=new Vector2(40,32);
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
        public ProgressionPresentation(Canvas canvas,ParkProgression progression,StaffWorld staff,ParkEconomy economy,Func<string,string> speciesName)
        {
            this.progression=progression;this.staff=staff;this.economy=economy;this.speciesName=speciesName;
            map=ManagementWidgets.Modal(canvas,"Expedition world map");var card=ManagementWidgets.Card(map,canvas);
            float w=card.rect.width,right=884f,rw=w-right-12;
            ManagementWidgets.Label(card,"park.progression_presentation.expeditions_world_map",new Vector2(12,8),new Vector2(w-150,45),26);
            ManagementWidgets.Button(card,"park.progression_presentation.close",new Vector2(w-112,5),new Vector2(100,38),Close);
            teamsText=MapLabel(card,"Expedition team availability",12,0,204,44,19);
            teamStrip=ManagementWidgets.Rect(card,"Expedition teams",new Vector2(228,0),new Vector2(624,44));
            fundsText=MapLabel(card,"Expedition funds",right,0,rw,30,22);fundsText.alignment=TextAnchor.UpperRight;
            buyTeam=ManagementWidgets.Button(card,"park.progression_presentation.buy_team",new Vector2(right,34),new Vector2(rw,32),()=>{progression.BuyTeam(home);Refresh();},16);
            float mapWidth=852f,mapHeight=356f,paperHeight=mapWidth*570f/794f;
            var surface=ManagementWidgets.Rect(card,"Expedition map viewport",new Vector2(12,52),new Vector2(mapWidth,mapHeight));
            surface.gameObject.AddComponent<RectMask2D>();
            // Crop the native-aspect parchment to the wide map surface. The drawing now
            // uses the panel's full height instead of a small inset inside another frame.
            var sea=ManagementWidgets.Box(surface,"World map",new Vector2(0,(mapHeight-paperHeight)/2),new Vector2(mapWidth,paperHeight),new Color(.055f,.14f,.19f));
            UIThemeElement.Mark(sea,UIThemeRole.MapBackground);
            mapArea=ManagementWidgets.Rect(surface,"Map content",new Vector2(12,12),new Vector2(mapWidth-24,mapHeight-24));
            mapArea.gameObject.AddComponent<RectMask2D>();
            mapGraphic=ManagementWidgets.Rect(mapArea,"Continents",Vector2.zero,mapArea.sizeDelta).gameObject.AddComponent<ExpeditionMapGraphic>();
            mapGraphic.color=new Color(.31f,.23f,.13f,.88f);mapGraphic.raycastTarget=false;
            mapGraphic.SetViewport(new Rect(0,0,1,1));
            pinPositions=new Vector2[progression.Rules.regions.Length];
            pinPlacements=new Rect[progression.Rules.regions.Length];
            foreach(var region in progression.Rules.regions)
            {
                var r=region;
                // The number is an unbound caption; only the hover name is localized.
                var button=ManagementWidgets.Button(mapArea,"Map pin "+r.id,Vector2.zero,PinSize,()=>SelectRegion(r),16);
                button.name=Loc.InternalName(region.name);
                button.GetComponentInChildren<Text>().text=(pins.Count+1).ToString();
                UIHoverTooltip.Attach(button,region.name);
                pins.Add(new KeyValuePair<ExpeditionRegion,Button>(region,button));
            }
            // Reflow after saved layout overrides change the map area in the designer.
            UILayoutElement.Attach(mapGraphic.rectTransform).RefreshLayout=LayoutMapPins;
            regionText=MapLabel(card,"Selected expedition region",12,418,680,80,18);
            buyRegion=ManagementWidgets.Button(card,"park.progression_presentation.buy_location",new Vector2(right,74),new Vector2(rw,32),()=>{progression.BuyAccess(home,selectedRegion);Refresh();},16);
            ManagementWidgets.Label(card,"park.progression_presentation.mission_difficulty",new Vector2(right,114),new Vector2(rw,22),17);
            float bw=(rw-6*Math.Max(0,progression.Rules.difficulties.Length-1))/Math.Max(1,progression.Rules.difficulties.Length);
            for(int i=0;i<progression.Rules.difficulties.Length;i++)
            {
                var d=progression.Rules.difficulties[i];
                var button=ManagementWidgets.Button(card,d.name,new Vector2(right+i*(bw+6),140),new Vector2(bw,30),()=>{selectedDifficulty=d.id;Refresh();},14);
                difficulties.Add(new KeyValuePair<ExpeditionDifficulty,Button>(d,button));
            }
            fewerTeams=ManagementWidgets.Button(card,"park.progression_presentation.team",new Vector2(right,178),new Vector2(36,30),()=>{teamCount=Math.Max(1,teamCount-1);Refresh();},17);
            fewerTeams.GetComponentInChildren<Text>().text="−";UIHoverTooltip.Attach(fewerTeams,"expedition.view.fewer_teams");
            moreTeams=ManagementWidgets.Button(card,"park.progression_presentation.team_2",new Vector2(w-48,178),new Vector2(36,30),()=>{teamCount=Math.Min(Math.Max(1,progression.AvailableTeams),teamCount+1);Refresh();},17);
            moreTeams.GetComponentInChildren<Text>().text="+";UIHoverTooltip.Attach(moreTeams,"expedition.view.more_teams");
            assignedTeamsText=MapLabel(card,"Expedition assigned teams",right+40,178,rw-80,30,18);assignedTeamsText.alignment=TextAnchor.MiddleCenter;
            missionPreview=MapLabel(card,"Expedition mission preview",right,212,rw,114,16);
            result=MapLabel(card,"Expedition requirements",right,330,rw,32,15);
            send=ManagementWidgets.Button(card,"park.progression_presentation.send_expedition",new Vector2(right,370),new Vector2(rw,38),()=>{
                progression.Launch(home,selectedRegion,selectedDifficulty,teamCount);Refresh();});
            MissionStatusText=MapLabel(card,"Selected expedition status",720,418,312,56,18);
            MissionProgressText=MapLabel(card,"Selected expedition progress",1040,418,104,56,22);MissionProgressText.alignment=TextAnchor.UpperRight;
            var track=MapImage(card,"Expedition progress track",new Vector2(720,480),new Vector2(424,18));
            track.sprite=UITheme.Current.sliderTrack;track.type=Image.Type.Sliced;track.preserveAspect=false;
            track.pixelsPerUnitMultiplier=Mathf.Max(.1f,UITheme.Current.controlArtworkScale);
            MissionProgressFill=MapImage(track.transform,"Expedition progress fill",new Vector2(2,2),new Vector2(420,14));
            MissionProgressFill.sprite=UITheme.Current.sliderFill;MissionProgressFill.preserveAspect=false;
            MissionProgressFill.type=Image.Type.Filled;MissionProgressFill.fillMethod=Image.FillMethod.Horizontal;
            MissionProgressFill.fillOrigin=0;MissionProgressFill.color=UITheme.Current.accentColor;MissionProgressFill.fillAmount=0;
            selectedRegion=progression.Rules.regions.Length>0?progression.Rules.regions[0].id:null;
            selectedDifficulty=progression.Rules.difficulties.Length>0?progression.Rules.difficulties[0].id:null;

            researchUI = new TechnologyResearchPresentation(canvas, progression, staff, economy);
            research = researchUI.Root;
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
            selectedRegion=region.id;Refresh();
        }
        private void LayoutMapPins()
        {
            Vector2 size=mapArea.rect.size;
            bool changed=!pinsPlaced||placedMapSize!=size;
            for(int i=0;i<pins.Count;i++)
            {
                var rect=(RectTransform)pins[i].Value.transform;
                if(pinPositions[i]!=pins[i].Key.mapPosition||pinPlacements[i].size!=rect.rect.size
                    ||pinPlacements[i].position!=rect.anchoredPosition){changed=true;break;}
            }
            if(!changed)return;
            pinsPlaced=true;placedMapSize=size;mapGraphic.rectTransform.sizeDelta=size;
            var occupied=new List<Rect>();
            for(int i=0;i<pins.Count;i++)
            {
                pinPositions[i]=pins[i].Key.mapPosition;
                Vector2 position=mapGraphic.Project(pinPositions[i]);
                var rect=(RectTransform)pins[i].Value.transform;Vector2 pinSize=rect.rect.size;
                Vector2 desired=new Vector2(position.x*size.x-pinSize.x/2,(1-position.y)*size.y-pinSize.y/2);
                rect.anchoredPosition=TopLeft(PlacePin(size,desired,pinSize,occupied));
                pinPlacements[i]=new Rect(rect.anchoredPosition,pinSize);
            }
        }
        private void RefreshRegionChoices()
        {
            LayoutMapPins();
            foreach(var pin in pins)
            {
                var region=pin.Key;
                pin.Value.GetComponent<Image>().color=region.id==selectedRegion?new Color(.45f,.37f,.17f)
                    :progression.HasAccess(region.id)?new Color(.16f,.4f,.29f):new Color(.13f,.21f,.25f);
            }
        }
        private static Vector2 TopLeft(Vector2 value)=>new Vector2(value.x,-value.y);
        private static Text MapLabel(Transform parent,string name,float x,float y,float width,float height,int size)
        {
            var label=ManagementWidgets.Label(parent,name,new Vector2(x,y),new Vector2(width,height),size);
            label.verticalOverflow=VerticalWrapMode.Overflow;return label;
        }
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
            var artwork=UITheme.Current.Icon(UIIconKind.Expeditions);
            float spacing=Mathf.Min(52,teamStrip.rect.width/Math.Max(1,teamIcons.Count)),size=Mathf.Min(44,spacing*.85f);
            for(int i=0;i<teamIcons.Count;i++)
            {
                var image=teamIcons[i];bool busy=i>=progression.AvailableTeams;
                image.rectTransform.anchoredPosition=new Vector2(i*spacing,0);image.rectTransform.sizeDelta=Vector2.one*size;
                image.sprite=busy&&artwork?.disabled!=null?artwork.disabled:artwork?.normal;
                image.color=busy?UITheme.Current.disabledIconTint:UITheme.Current.iconTint;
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
                :Loc.Format("expedition.view.in_progress",mission.teams,Math.Ceiling(mission.remaining));
        }
        public void OpenExpeditions(ParkBuildingRecord building)
        {
            automaticExpeditionHome=building==null;home=building??expeditionHome;
            researchUI.Close();map.SetActive(true);map.transform.SetAsLastSibling();result.text="";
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
            ResolveHome(BuildingKind.ExpeditionCentre);
            RefreshRegionChoices();RefreshTeams();RefreshSelectedMission();
            teamCount=Mathf.Clamp(teamCount,1,Math.Max(1,progression.AvailableTeams));
            bool open=progression.CanUse(home,BuildingKind.ExpeditionCentre);
            buyTeam.GetComponentInChildren<Text>().text=Loc.Format("park.progression_presentation.buy_team_2", progression.NextTeamCost);
            buyTeam.interactable=open&&progression.Teams<progression.Rules.maximumTeams&&economy.CanAfford(progression.NextTeamCost);
            var region=progression.Region(selectedRegion);var d=progression.Difficulty(selectedDifficulty);bool available=progression.RegionHasCreatures(selectedRegion);
            var mission=progression.ActiveMission(selectedRegion);
            bool busy=mission!=null;
            foreach(var choice in difficulties)
            {
                choice.Value.interactable=!busy;
                choice.Value.GetComponent<Image>().color=choice.Key.id==(busy?mission.difficulty:selectedDifficulty)?new Color(.45f,.37f,.17f):new Color(.18f,.28f,.31f);
            }
            fewerTeams.interactable=!busy&&teamCount>1;
            moreTeams.interactable=!busy&&teamCount<progression.AvailableTeams;
            assignedTeamsText.text=Loc.Format("expedition.view.assigned_teams",busy?mission.teams:Math.Min(teamCount,progression.AvailableTeams));
            if (region == null || d == null)
            {
                regionText.text = Loc.Text("park.progression_presentation.assign_at_least_one_location_and_mission_difficulty_in_the");
                missionPreview.text = Loc.Text("park.progression_presentation.no_mission_configured");
                buyRegion.interactable = false; send.interactable = false;result.text="";
                return;
            }
            bool access=progression.HasAccess(selectedRegion);
            regionText.text=Loc.Format("park.progression_presentation.format", region.DisplayName, (available?Loc.Format("park.progression_presentation.possible_creatures", (access?Loc.Text("park.progression_presentation.expedition_permit_owned"):Loc.Format("park.progression_presentation.expedition_permit", region.accessCost)), Names(region.species)):Loc.Text("park.progression_presentation.no_creature_species_assigned_yet_this_location_cannot_be_p")));
            buyRegion.GetComponentInChildren<Text>().text=access?Loc.Text("park.progression_presentation.location_unlocked"):Loc.Format("park.progression_presentation.buy_location_2", region.accessCost.ToString("0"));
            buyRegion.interactable=open&&available&&!access&&economy.CanAfford(region.accessCost);
            var eligible=progression.Eligible(selectedRegion,selectedDifficulty);
            missionPreview.text=busy?Loc.Format("expedition.view.active_preview",progression.Difficulty(mission.difficulty)?.DisplayName??mission.difficulty,
                mission.teams,mission.chance*100,mission.duration,mission.quantity)
                :Loc.Format("expedition.view.preview",100*progression.Chance(selectedDifficulty,teamCount),progression.MissionSeconds(d),teamCount*d.costPerTeam,
                    d.minimumRating,d.maximumRating,d.creaturesFound,eligible.Count>0?Names(eligible):Loc.Text("park.progression_presentation.no_eligible_creatures_for_this_difficulty"));
            string block=busy?"expedition.view.location_busy":!open?(home==null?"expedition.view.build_centre":"expedition.view.connect_centre")
                :!available?"expedition.view.empty_region":!access?"expedition.view.buy_permit":eligible.Count==0?"expedition.view.choose_difficulty"
                :progression.AvailableTeams<teamCount?"expedition.view.no_teams":!economy.CanAfford(teamCount*d.costPerTeam)?"expedition.view.insufficient_funds":null;
            result.text=block==null?"":Loc.Text(block);
            send.interactable=block==null;
        }
        private string Names(IEnumerable<string> ids)
        {var names=new List<string>();foreach(string id in ids)names.Add(speciesName(id));return string.Join(", ",names);}
        public void Dispose(){UnityEngine.Object.Destroy(map);researchUI.Dispose();}
    }
}
