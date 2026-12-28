using System;
using UnityEngine;

namespace Mythologicum
{
    // Append values only: these are serialized species categories, not expedition regions.
    public enum CreatureMythology
    {
        Unspecified=0, Domestic=1, Yokai=2, MedievalBestiary=3, Germanic=4, Alpine=5,
        Nordic=6, Mongolian=7, Persian=8, Algonquian=9, Inuit=10, IndigenousNorthAmerican=11,
        WestAfrican=12, CentralAfrican=13, EastAfrican=14, SouthernAfrican=15, NewWorld=16,
        Scottish=17, Greek=18, European=19, Indian=20, Chinese=21
    }
    public enum CreatureHabitatCategory { Automatic=0, Terrestrial=1, Amphibious=2, Aquatic=3, Aerial=4 }

    /// <summary>Stable player-facing classification, independent of capture geography and individual needs.</summary>
    public static class CreatureTaxonomy
    {
        public static string MythologyKey(CreatureMythology value)
        {
            switch(value)
            {
                case CreatureMythology.Domestic:return "creature.origin.domestic";
                case CreatureMythology.Yokai:return "creature.origin.yokai";
                case CreatureMythology.MedievalBestiary:return "creature.origin.medieval_bestiary";
                case CreatureMythology.Germanic:return "creature.origin.germanic";
                case CreatureMythology.Alpine:return "creature.origin.alpine";
                case CreatureMythology.Nordic:return "creature.origin.nordic";
                case CreatureMythology.Mongolian:return "creature.origin.mongolia";
                case CreatureMythology.Persian:return "creature.origin.persia";
                case CreatureMythology.Algonquian:return "creature.origin.algonquian";
                case CreatureMythology.Inuit:return "creature.origin.inuit";
                case CreatureMythology.IndigenousNorthAmerican:return "creature.origin.indigenous_north_america";
                case CreatureMythology.WestAfrican:return "creature.origin.western_africa";
                case CreatureMythology.CentralAfrican:return "creature.origin.central_africa";
                case CreatureMythology.EastAfrican:return "creature.origin.eastern_africa";
                case CreatureMythology.SouthernAfrican:return "creature.origin.southern_africa";
                case CreatureMythology.NewWorld:return "creature.origin.southern_new_world";
                case CreatureMythology.Scottish:return "creature.origin.scottish";
                case CreatureMythology.Greek:return "creature.origin.greek";
                case CreatureMythology.European:return "creature.origin.european";
                case CreatureMythology.Indian:return "creature.origin.indian";
                case CreatureMythology.Chinese:return "creature.origin.chinese";
                default:return null;
            }
        }

        public static string CanonicalCaptureRegion(string region) => string.IsNullOrEmpty(region)?"":ExpeditionRegionMigration.CanonicalId(region);
        public static bool ValidCaptureRegion(string region)
        {
            if(string.IsNullOrEmpty(region))return true;
            string canonical=CanonicalCaptureRegion(region);
            foreach(var id in WorldRegionCatalog.RegionIds)if(id==canonical)return true;
            return false;
        }
        public static string Territory(CreatureDefinition definition,string capturedRegion=null)
        {
            string region=CanonicalCaptureRegion(capturedRegion);
            if(string.IsNullOrEmpty(region) || region==CanonicalCaptureRegion(definition.territoryRegion))return definition.Territory;
            return Loc.Text("expedition.region."+region.Replace('-','_'));
        }
    }
}
