using System;
using System.Collections.Generic;
using System.IO;

namespace Mythologicum
{
    [Serializable]public sealed class CreatureCaptureStock
    {
        public string species,region;
        public int count;
        public CreatureCaptureStock Copy()=>new CreatureCaptureStock{species=species,region=CreatureTaxonomy.CanonicalCaptureRegion(region),count=count};
    }
    public sealed partial class ParkProgression
    {
        private readonly List<CreatureCaptureStock> captures=new List<CreatureCaptureStock>();
        private void AddCaptureStock(string species,string region,int count)
        {
            region=CreatureTaxonomy.CanonicalCaptureRegion(region);
            if(count<=0 || string.IsNullOrEmpty(region))return; // Old/starting stock has unknown provenance.
            foreach(var batch in captures)if(batch.species==species && batch.region==region){batch.count+=count;return;}
            captures.Add(new CreatureCaptureStock{species=species,region=region,count=count});
        }
        private string TakeCaptureRegion(string species)
        {
            for(int i=0;i<captures.Count;i++)if(captures[i].species==species)
            {
                var batch=captures[i];string region=batch.region;if(--batch.count==0)captures.RemoveAt(i);return region;
            }
            return "";
        }
        private List<CreatureCaptureStock> CaptureStock()
        {var result=new List<CreatureCaptureStock>();foreach(var batch in captures)result.Add(batch.Copy());return result;}
        private void RestoreCaptureStock(List<CreatureCaptureStock> saved)
        {captures.Clear();if(saved!=null)foreach(var batch in saved)captures.Add(batch.Copy());}
        private static void ValidateCaptureStock(ProgressionSave saved)
        {
            if(saved.captures==null)return;
            var available=new Dictionary<string,int>(StringComparer.Ordinal);foreach(var item in saved.inventory)available.Add(item.species,item.count);
            var totals=new Dictionary<string,long>(StringComparer.Ordinal);var pairs=new HashSet<string>(StringComparer.Ordinal);
            if(saved.captures.Count>available.Count*WorldRegionCatalog.RegionIds.Count)throw InvalidCaptureStock();
            foreach(var batch in saved.captures)
            {
                if(batch==null || batch.species==null || !available.ContainsKey(batch.species) || string.IsNullOrEmpty(batch.region)
                    || !CreatureTaxonomy.ValidCaptureRegion(batch.region) || batch.count<1
                    || !pairs.Add(batch.species+":"+CreatureTaxonomy.CanonicalCaptureRegion(batch.region)))throw InvalidCaptureStock();
                totals.TryGetValue(batch.species,out long total);totals[batch.species]=total+batch.count;
                if(totals[batch.species]>available[batch.species])throw InvalidCaptureStock();
            }
        }
        private static InvalidDataException InvalidCaptureStock()=>new InvalidDataException(Loc.Text("park.park_progression.invalid_creature_stock"));
    }
}
