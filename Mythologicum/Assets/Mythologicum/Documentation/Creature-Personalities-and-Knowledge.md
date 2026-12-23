# Individual personalities and knowledge texts

## Personalities

Select `Assets/Mythologicum/Resources/Creatures/PersonalitySettings.asset` in the
Project window. Each entry is one possible individual temperament. Its weight
controls how often it is selected; `Neutral Weight` is the relative chance of
having no pronounced trait. With the shipped weights, each of the six traits has
a 1/8 chance and even temperament has a 2/8 chance.

The first pass contains Calm, Nervous, Restless, Contented, Sociable and
Independent. Edit their fear gain, fear recovery, escape pressure and herd
dissatisfaction multipliers here. `1` preserves the species value; `0.8` reduces
it by 20%; `1.2` increases it by 20%. Escape pressure scales the inputs to the
existing escape calculation, so its cap, cooldown and single-attempt rules still
apply. Herd dissatisfaction changes the penalty for unsuitable company, not the
species' required group size. A satisfied herd stays fully satisfied.

The personality is selected once when a new animal is spawned, including a new
delivery. Visitors, staff and fish schools do not receive creature personalities.
In each species asset, disable **Individual Personalities** to opt out, or assign
another **Personalities** asset to use a species-specific pool. Create a pool
through **Create > Mythologicum > Creature personalities**. Empty pools are neutral.
Keep IDs stable and unique: saves store these IDs, independently of translated
names. A missing/removed ID safely behaves neutrally and is retained in saves.

The normal creature panel shows its temperament beneath current activity. In
Editor developer mode the detailed report also shows its explanation and exact
multipliers. Personalities compose with the existing fear, wellbeing and escape
calculations; there is no separate AI for each trait. They never grant abilities,
change diets, alter speed or disable critical hunger/thirst/exhaustion distress.

Saves retain the temperament through sedation, transport, delivery and loading.
Existing saved animals without a temperament remain neutral; loading does not
reroll them. Holding stock remains a species/territory count, with personality
assigned when the individual is first spawned for delivery.

## Three encyclopedia descriptions

Edit `Assets/Mythologicum/Resources/Localization/localization.csv`. There are
three English descriptions for each of the 28 current creature profiles:

| Knowledge | Localization ID example | Purpose |
| --- | --- | --- |
| 0% to below 50% | `creature.biography.chupacabra.rumour` | Reports from its region; little confirmed knowledge. |
| 50% to below 100% | `creature.biography.chupacabra.observed` | An intermediate description based on observation. |
| 100% | `creature.biography.chupacabra` | The complete introductory description. |

`{0}` inserts the localized species name and `{1}` its localized territory.
Preserve placeholders when translating. Other language cells are intentionally
empty and fall back to English. The English drafts describe the game's current
creatures and are intended for the designer's later writing pass.

Species assets also have optional **Rumour Biography**, **Observed Biography**
and **Biography** overrides. Assign localization IDs there to override the
automatic IDs; existing designer-authored Biography overrides are preserved and
now appear at full knowledge. Missing early descriptions use a generic
stage-appropriate fallback, never the full description. Species added later
receive these fallbacks until their three CSV entries are written.

The encyclopedia and research reports share this resolver. Existing mechanical
care discoveries at 25/50/75/100% are retained separately; their editable
thresholds and detailed care notes are unchanged.

## Quick check in Unity

1. Let Unity compile and start a park. Use developer placement to add several
   creatures, then inspect them. New animals can have different temperaments.
2. Select PersonalitySettings in the Project window to tune weights/modifiers.
   A species-specific pool with one trait and neutral weight zero makes it easy
   to test that trait. Do not edit save IDs to change display names.
3. Check a species' encyclopedia at no knowledge, after 50%, and after 100%.
   The introduction changes without removing the care discoveries.
4. Save, reload and inspect the same creatures. Their temperaments are retained.
   Open **Mythologicum > Gameplay > Balancing Tools** and use its validation action
   for catalogue checks.

## Current scope decisions

The remaining regional roster follows available models in the next asset branch.
Sound follows asset finalization. There is deliberately no return/sell/release
action for deployed creatures: players live with their placement choices. Staff
work areas and priorities are deferred until player feedback justifies them.
