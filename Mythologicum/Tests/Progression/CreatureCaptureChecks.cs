using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEngine;

public static class CreatureCaptureChecks
{
    private static int checks;
    private static void Check(bool yes,string why){checks++;if(!yes)throw new Exception(why);}
    private static void Reject(Action action,string why){bool rejected=false;try{action();}catch(InvalidDataException){rejected=true;}Check(rejected,why);}
    public static void Main()
    {
        var grid=new SquareBuildGrid(Vector3.zero,2,20,12);var network=new ParkBuildingNetwork(grid,new FenceLayout(grid));
        ParkBuildingRecord Add(BuildingKind kind,int x)=>network.TryPlace(new BuildingFootprint(new BuildingDefinition{kind=kind,width=1,depth=1},new Vector2Int(x,2),0));
        Add(BuildingKind.ParkEntrance,1);var home=Add(BuildingKind.ExpeditionCentre,3);
        for(int x=1;x<5;x++)grid.TryOccupy(new Vector2Int(x,1),BuildCellContent.Path);network.Refresh();
        var rules=new ProgressionRules{startingRegions=new[]{"north-america","caribbean"},startingTeams=2};
        var ratings=new Dictionary<string,int>{{"Chupacabra",2},{"Kappa",3},{"Aspidochelone",4}};
        var park=new ParkProgression(rules,new ParkEconomy(100000),network,ratings,()=>0);
        Check(park.Launch(home,"north-america","survey",1),"First regional mission launches");park.Tick(10000);
        int first=park.Stock("Chupacabra");Check(first>0,"Successful mission supplies stock");
        Check(park.Launch(home,"caribbean","survey",1),"Same species can be caught in another permanent region");park.Tick(10000);
        var saved=park.Capture(network.Records);park.Validate(saved,network.Records);
        Check(saved.captures.Count==2&&saved.captures.Sum(c=>c.count)==park.Stock("Chupacabra"),"Regional capture batches match aggregate stock");
        var restored=new ParkProgression(rules,new ParkEconomy(100000),network,ratings);restored.Restore(saved,network.Records);
        Check(restored.TryReserveCreature("Chupacabra",out var origin)&&origin=="north-america","Reservation retains the first capture region");
        Check(restored.ReturnReservedCreature("Chupacabra",origin),"Cancelled delivery returns source-labelled stock");
        Check(restored.Capture(network.Records).captures.Sum(c=>c.count)==restored.Stock("Chupacabra"),"Cancellation does not duplicate or lose provenance");
        Check(!restored.TryPlace("Chupacabra",()=>false),"Blocked placement does not consume stock");
        restored.Validate(restored.Capture(network.Records),network.Records);
        Check(restored.TryPlace("Chupacabra",()=>true),"Legacy placement API still consumes exactly one specimen");
        restored.Validate(restored.Capture(network.Records),network.Records);
        Check(!restored.ReturnReservedCreature("Chupacabra","invented-region"),"Unknown capture regions cannot enter the stock ledger");
        var corrupt=park.Capture(network.Records);corrupt.captures[0].count=int.MaxValue;
        Reject(()=>park.Validate(corrupt,network.Records),"Provenance cannot exceed owned stock");
        corrupt=park.Capture(network.Records);corrupt.captures.Add(corrupt.captures[0].Copy());
        Reject(()=>park.Validate(corrupt,network.Records),"Duplicate capture batches are rejected");
        corrupt=park.Capture(network.Records);corrupt.captures[0].region="japan";corrupt.captures[1].region="east-asia";
        Reject(()=>park.Validate(corrupt,network.Records),"Legacy aliases cannot duplicate one canonical batch");
        var legacy=park.Capture(network.Records);legacy.captures=null;
        restored.Restore(legacy,network.Records);Check(restored.TryReserveCreature("Chupacabra",out origin)&&origin=="","Older saves retain stock without invented capture history");
        Check(CreatureTaxonomy.CanonicalCaptureRegion("japan")=="east-asia"&&CreatureTaxonomy.ValidCaptureRegion("japan"),"Legacy country aliases retain the permanent region mapping");
        Check(WorldRegionCatalog.RegionIds.Count==23&&ExpeditionRegionMigration.CurrentVersion==1,"Permanent regions and progression schema marker are unchanged");
        Check(WorldRegionCatalog.CreateDefaults().Single(r=>r.id=="british-isles").species.Contains("Aspidochelone"),"Juvenile island turtle belongs to British Isles expeditions");
        Check((int)CreatureDiet.Carnivore==0&&(int)CreatureDiet.Fear==3&&(int)CreatureDiet.Pescatarian==4,"Old diet values retain serialization compatibility");
        foreach(CreatureMythology myth in Enum.GetValues(typeof(CreatureMythology)))
            if(myth!=CreatureMythology.Unspecified)Check(!string.IsNullOrEmpty(CreatureTaxonomy.MythologyKey(myth)),"Fixed mythology has a stable localization key: "+myth);
        Console.WriteLine("PASS: "+checks+" capture provenance, cancellation, legacy stock, region migration and taxonomy checks.");
    }
}
