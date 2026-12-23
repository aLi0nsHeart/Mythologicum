namespace Mythologicum
{
    /// <summary>One localized introduction at the current knowledge tier; never leak the full profile into rumours.</summary>
    public static class CreatureBiography
    {
        public static string Key(CreatureDefinition species, float knowledge)
        {
            string key = "creature.biography." + species.name.ToLowerInvariant();
            return knowledge >= 100 ? (!string.IsNullOrEmpty(species.biography) ? species.biography : key)
                : knowledge >= 50 ? (!string.IsNullOrEmpty(species.observedBiography) ? species.observedBiography : key + ".observed")
                : !string.IsNullOrEmpty(species.rumourBiography) ? species.rumourBiography : key + ".rumour";
        }
        public static string Resolve(CreatureDefinition species, float knowledge)
        {
            if (species == null) return "";
            string key = Key(species, knowledge);
            bool custom = knowledge >= 100 ? !string.IsNullOrEmpty(species.biography)
                : knowledge >= 50 ? !string.IsNullOrEmpty(species.observedBiography) : !string.IsNullOrEmpty(species.rumourBiography);
            return Loc.Has(key) ? Loc.Format(key, species.DisplayName, species.Territory) : custom ? Loc.Resolve(key) : Loc.Format(knowledge >= 100 ? "creature.biography.fallback.complete"
                : knowledge >= 50 ? "creature.biography.fallback.observed" : "creature.biography.fallback.rumour", species.DisplayName, species.Territory);
        }
    }
}
