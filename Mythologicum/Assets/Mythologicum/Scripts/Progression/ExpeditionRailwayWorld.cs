using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Mythologicum
{
    /// <summary>Derived views of persistent mission timers: no second reward queue or independent mission clock.</summary>
    public sealed partial class ExpeditionRailwayWorld:IDisposable
    {
        private sealed class Station
        {
            internal GameObject Root;internal ExpeditionRailRoute Route;internal Mesh Mesh;
            internal int[] RailCounts,SleeperCounts;internal int SleeperStart,Revealed=-1;
            internal float Built,SmokeAfter;
        }
        private sealed class Journey
        {
            internal ExpeditionMission Mission;internal Station Station;internal GameObject Tram;
            internal bool Arrived,Returning;internal float Docked,SmokeAfter;
        }
        private readonly SquareBuildGrid grid;
        private readonly ParkBuildingNetwork buildings;
        private readonly ParkProgression progression;
        private readonly ExpeditionRailwayDefinition settings;
        private readonly Dictionary<ParkBuildingRecord,Station> stations=new Dictionary<ParkBuildingRecord,Station>();
        private readonly Dictionary<int,Journey> journeys=new Dictionary<int,Journey>();
        private readonly List<ParkBuildingRecord> removedStations=new List<ParkBuildingRecord>();
        private readonly List<int> removedJourneys=new List<int>();
        private readonly GameObject root;
        private readonly Material rails,sleepers,body,trim,windows,smokeMaterial;
        private ParticleSystem smoke;
        private bool disposed;
        public GameObject Root=>root;
        public int StationCount=>stations.Count;
        public int TramCount=>journeys.Count;
        public bool Occupies(ParkBuildingRecord home)
        {
            if(home==null||!stations.TryGetValue(home,out var station))return false;
            foreach(var journey in journeys.Values)if(journey.Station==station)return true;return false;
        }
        public ExpeditionRailwayWorld(SquareBuildGrid grid,ParkBuildingNetwork buildings,ParkProgression progression,Material material)
        {
            this.grid=grid;this.buildings=buildings;this.progression=progression;settings=ExpeditionRailwayDefinition.Current;
            root=new GameObject("Expedition city railways");
            rails=Tint(material,settings.railColor);sleepers=Tint(material,settings.sleeperColor);body=Tint(material,settings.bodyColor);
            trim=Tint(material,settings.trimColor);windows=Tint(material,settings.windowColor);
            smokeMaterial=new Material(Resources.Load<Shader>("Progression/RailwaySmoke")){name="Railway smoke"};CreateSmoke();
            progression.RailwayTiming=Timing;progression.ExpeditionLaunched+=Launched;progression.ExpeditionArrived+=Arrived;
        }
        private static Material Tint(Material source,Color color)
        {
            var result=new Material(source);result.DisableKeyword("_EMISSION");
            if(result.HasProperty("_EmissionColor"))result.SetColor("_EmissionColor",Color.black);
            if(result.HasProperty("_BaseMap"))result.SetTexture("_BaseMap",Texture2D.whiteTexture);
            if(result.HasProperty("_BaseColor"))result.SetColor("_BaseColor",color);if(result.HasProperty("_Color"))result.SetColor("_Color",color);return result;
        }
        private ExpeditionRailTiming Timing(ParkBuildingRecord home)=>settings.enabled&&home!=null
            &&ExpeditionRailRoute.TryFrame(grid,home.Footprint,out _,out _,out _)
            ?new ExpeditionRailTiming(Mathf.Max(1,settings.travelSeconds),Mathf.Max(settings.dockingSeconds+.5f,settings.headwaySeconds)):default;
        public void RestoreViews()
        {
            RefreshStations(true);
            foreach(var mission in progression.Missions)if(mission.railTravelSeconds>0)Launched(mission);
            foreach(var journey in journeys.Values)Pose(journey,0);
        }
        private void RefreshStations(bool restored=false)
        {
            foreach(var record in buildings.Records)if(settings.enabled&&ExpeditionRailRoute.TryFrame(grid,record.Footprint,out _,out _,out _)&&!stations.ContainsKey(record)) {
                var station=CreateStation(record);station.Built=restored?1:0;stations.Add(record,station);Reveal(station);
            }
            removedStations.Clear();foreach(var pair in stations)if(!buildings.Contains(pair.Key))removedStations.Add(pair.Key);
            foreach(var record in removedStations){var station=stations[record];Puff(station.Route.Origin,8);Object.Destroy(station.Root);Object.Destroy(station.Mesh);stations.Remove(record);}
        }
        private void Launched(ExpeditionMission mission)
        {
            if(mission.railTravelSeconds<=0||journeys.ContainsKey(mission.id))return;RefreshStations();
            if(mission.RailHome==null||!stations.TryGetValue(mission.RailHome,out var station))return;
            var journey=new Journey{Mission=mission,Station=station,Tram=CreateTram()};journeys.Add(mission.id,journey);Pose(journey,0);
        }
        private void Arrived(ExpeditionMission mission)
        {
            if(mission.railTravelSeconds<=0)return;Launched(mission);
            if(!journeys.TryGetValue(mission.id,out var journey))return;
            journey.Arrived=true;journey.Docked=0;journey.Returning=true;
            Place(journey,0,true);journey.Tram.SetActive(true);Puff(journey.Tram.transform.position+Vector3.up,10);
        }
        public void Tick(float dt)
        {
            if(disposed||float.IsNaN(dt)||float.IsInfinity(dt)||dt<0)return;RefreshStations();
            foreach(var mission in progression.Missions)if(mission.railTravelSeconds>0&&!journeys.ContainsKey(mission.id))Launched(mission);
            foreach(var station in stations.Values) {
                station.Built=Mathf.Min(1,station.Built+dt/Mathf.Max(.1f,settings.constructionSeconds));Reveal(station);
                if(station.Built<1) {station.SmokeAfter-=dt;if(station.SmokeAfter<=0){station.SmokeAfter=Mathf.Max(.02f,settings.smokeInterval);Puff(station.Route.Position(station.Built,0,out _),3);Puff(station.Route.Position(station.Built,1,out _),3);}}
            }
            removedJourneys.Clear();foreach(var pair in journeys) {
                var journey=pair.Value;
                if(journey.Arrived) {journey.Docked+=dt;if(journey.Docked>=Mathf.Max(.1f,settings.dockingSeconds)){Puff(journey.Tram.transform.position+Vector3.up,10);removedJourneys.Add(pair.Key);}continue;}
                Pose(journey,dt);
            }
            foreach(int id in removedJourneys){Object.Destroy(journeys[id].Tram);journeys.Remove(id);}
        }
        private void Pose(Journey journey,float dt)
        {
            var mission=journey.Mission;float elapsed=mission.duration-mission.remaining,travel=mission.railTravelSeconds;
            bool incoming=mission.remaining<=travel;float progress=incoming?mission.remaining/travel:(elapsed-mission.railDepartureDelay)/travel;
            bool active=incoming||elapsed>=mission.railDepartureDelay&&elapsed<=mission.railDepartureDelay+travel;
            if(!active&&journey.Tram.activeSelf)Puff(journey.Tram.transform.position+Vector3.up,8);
            if(active&&!journey.Tram.activeSelf)Puff(journey.Station.Route.Position(incoming?1:0,incoming?1:0,out _),8);
            journey.Tram.SetActive(active);if(!active)return;
            if(!incoming)journey.Station.Built=Mathf.Max(journey.Station.Built,Mathf.Min(1,progress+.04f));
            Place(journey,progress,incoming);journey.Returning=incoming;
            journey.SmokeAfter-=dt;if(journey.SmokeAfter<=0){journey.SmokeAfter=Mathf.Max(.02f,settings.smokeInterval)*2;Puff(journey.Tram.transform.position+Vector3.up*settings.placeholderSize.y,1);}
        }
        private void Place(Journey journey,float progress,bool incoming)
        {
            journey.Tram.transform.position=journey.Station.Route.Position(progress,incoming?1:0,out var forward);
            journey.Tram.transform.rotation=Quaternion.LookRotation(incoming?-forward:forward)*Quaternion.Euler(0,settings.tramYaw,0);
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;progression.ExpeditionLaunched-=Launched;progression.ExpeditionArrived-=Arrived;progression.RailwayTiming=null;
            foreach(var station in stations.Values)Object.Destroy(station.Mesh);stations.Clear();journeys.Clear();Object.Destroy(root);
            foreach(var material in new[]{rails,sleepers,body,trim,windows,smokeMaterial})if(material!=null)Object.Destroy(material);
        }
    }
}
