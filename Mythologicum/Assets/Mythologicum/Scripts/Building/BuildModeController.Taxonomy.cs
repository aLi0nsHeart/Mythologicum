using System;
using System.Collections.Generic;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private IEnumerable<string> MigratedObservedOrigins(SavedActor saved)
        {
            var result=new HashSet<string>(saved.observedOrigins ?? new List<string>(),StringComparer.Ordinal);
            // Geography formerly doubled as origin. Rebuild known observations from species without
            // awarding another discovery or inventing observations of species this visitor never saw.
            if(saved.observedSpecies!=null)foreach(var id in saved.observedSpecies)
            {
                var definition=Species(id);if(definition==null)continue;
                if(definition.origin!=definition.OriginKey)result.Remove(definition.origin);
            }
            if(saved.observedSpecies!=null)foreach(var id in saved.observedSpecies)
            {
                var definition=Species(id);if(definition!=null && !string.IsNullOrEmpty(definition.OriginKey))result.Add(definition.OriginKey);
            }
            return result;
        }
    }
}
