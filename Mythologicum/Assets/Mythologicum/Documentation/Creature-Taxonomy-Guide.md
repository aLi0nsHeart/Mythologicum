# Creature categories and juvenile Aspidochelone

## The four player-facing categories

Creature information panels and encyclopedia summaries now distinguish:

| Field | Kappa | Juvenile Aspidochelone |
| --- | --- | --- |
| Territory | Japan | North Atlantic |
| Origin | Yokai | Medieval bestiary |
| Diet | Carnivore | Pescatarian |
| Habitat | Amphibious | Aquatic |

Species remains the panel heading. Current activity is the fifth information row. Detailed statistics and actions keep their existing presentation and developer-mode rules. New labels use the existing BebasNeue typography and localization fallbacks.

**Territory** describes geography. Every species has a localized specific territory and a containing expedition-region ID. Japan is a territory within East Asia, not a new expedition location. Countries and subregions are display data; the permanent map still has exactly 23 regions.

New expeditions also record the actual capture region for each batch of specimens. If it matches a species' containing region, the panel uses its more specific designer-provided label, such as Japan. A Chupacabra captured elsewhere shows its actual expedition region rather than always showing its default Caribbean territory. These labels do not imply that the game separately simulated a country-level mission.

Older saves and starting/developer specimens have no recorded capture history. They keep all specimens and use the species' default territory as a fallback. No past expedition is invented.

**Origin** describes the mythological tradition. The fixed `CreatureMythology` categories include Yokai, medieval bestiary, Germanic, Alpine, Nordic, Mongolian and Persian folklore, Algonquian and Inuit traditions, broader African/North American folklore groups and domestic animals. Broad folklore groups remain broad classifications; they do not claim that all traditions in a region are identical. These can be refined as the roster grows.

**Diet** uses the existing typed categories plus Pescatarian. Kappa remains a carnivore with its existing ambush prey. Pescatarian species hunt fish only: their edible-prey mask excludes people, goats and other non-fish tags. Food-free and fear-feeding species display their actual feeding category even when their legacy serialized diet was different.

**Habitat** normally derives from actual capabilities: terrestrial, amphibious, aquatic or aerial. Water-only species are Aquatic; swimmers that also use land are Amphibious; flyers are Aerial. An optional label override does not grant swimming, flight or immunity to drowning.

## Juvenile Aspidochelone

The new specimen is available through **British Isles → Dangerous** expeditions. It appears in expedition-centre holding and uses the existing courier delivery to an aquarium staff gate. It can also be placed through the editor-only developer creature menu.

This is a juvenile island turtle, with a domed rocky shell and broad flippers. Its current artwork is a single generated mesh with safe normals/tangents; assign a Visual Prefab for finished artwork. It does not grow into an adult island, carry visitors or introduce new navigation/depth behaviour.

It requires actual aquarium water, cannot live in swamp or on land, sleeps in water and eats schools released by the existing fish dispenser. It has no dry-land requirement. Its Pescatarian category also controls its prey selection.

Initial editable balance:

| Setting | Default |
| --- | --- |
| Expedition rating | 4/5 |
| Health / damage / threat | 450 / 60 / 35 |
| Minimum accessible space | 260 m² |
| Preferred reachable water | 240 m² |
| Hunger per simulation second | 0.35 |
| Meal relief | 75 hunger |
| Swim speed | 2.8 m/s |
| Group size | 1–2 total |

The medieval bestiary connection is supported by the [Bibliothèque nationale de France's discussion of the whale-island aspidochelone](https://fantasy.bnf.fr/en/grand/fan_136.php), which describes a creature mistaken for an island. The juvenile turtle portrayal, North Atlantic label and British Isles expedition assignment are game-design choices, rather than a claim that the legend belonged exclusively to that area.

## Designer settings

Select a species under **Assets/Mythologicum/Resources/Creatures**:

- **Mythology**: the fixed Origin category. The old Origin string remains serialized for legacy profiles and visitor-discovery migration and is hidden from the normal Inspector.
- **Territory**: a localization ID, for example `creature.territory.japan`.
- **Territory Region**: one of the permanent 23 IDs, for example `east-asia`. Leave blank for park-bred domestic animals.
- **Diet** and **Prey Tags**: ordinary food behaviour. Pescatarian restricts eligible prey to matching Fish tags.
- **Habitat Category**: leave Automatic to follow the species' actual movement settings.
- **Biography**: optional localization ID for introductory encyclopedia text, before research discoveries.
- Existing Aquatic, Shelter, Hunger, health, herd, space, appeal and artwork fields continue to control gameplay.

The new profile is **Resources/Creatures/Aspidochelone.asset**. All new English text is in **Resources/Localization/localization.csv**; untranslated languages fall back to English.

## Save compatibility

Stable species IDs, old diet/placeholder enum values, the 23 region IDs and the region-schema marker are retained. The new turtle is appended to the British Isles pool in both the editable progression asset and default catalogue.

Aggregate inventory remains unchanged. Optional region-labelled batches retain capture provenance through rewards, reservations, physical couriers, cancellations, unclaimed stock and saved specimens. Validation rejects duplicate batches, unknown regions and provenance counts exceeding owned stock. Legacy stock with no provenance remains usable.

Visitor discovery history migrates old geographic origins using the species that visitor actually observed. It does not award research, specimens or another discovery reward. Known old origin IDs are retained where their meaning still matches the new mythology category.

## Validation and quick play check

1. Find a juvenile Aspidochelone in British Isles expeditions; claim and deliver it to an aquarium.
2. Provide a stocked fish dispenser. A hungry turtle should hunt fish and rest in water. Land and swamp placement should be rejected.
3. Inspect Kappa and the turtle. Verify that Territory, Origin, Diet, Habitat and Current Activity are readable in the portrait panel and encyclopedia.
4. Save with an unclaimed specimen, a queued delivery and a placed creature. Load and confirm their stock/capture information remains intact. Cancelling an unspawned delivery must return exactly one specimen and its provenance.

Automated checks: `Tests/Progression/CreatureCaptureChecks.cs` and `Tests/Creatures/Unity/TurtleTaxonomyValidation.cs`. Run the latter only in the disposable validation project, never the designer's working scene/save.
