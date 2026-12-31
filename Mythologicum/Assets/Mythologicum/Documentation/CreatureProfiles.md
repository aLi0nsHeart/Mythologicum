# Editing creature species

The creature catalogue lives in **Assets > Mythologicum > Resources > Creatures**. Select a species asset in the Project window and edit its Inspector while Play mode is stopped. Each animal keeps its own current health, hunger, fear and energy; the asset defines shared species rules.

## Current species

Group sizes below include the selected animal. The Inspector's **Minimum/Maximum Companions** fields exclude it: 1-2 companions means a total group of 2-3.

| Species | Origin | Health / damage / threat | Food and special behaviour | Preferred group |
| --- | --- | --- | --- | --- |
| Goat | Domestic | 40 / 5 / 5 | Grazes on natural ground; sleeps on ground | 3-9 |
| Chupacabra | Southern New World | 120 / 40 / 40 | Hunts goats and visitors; climbs wood; sleeps in trees | 2-3 |
| Hitotsume | Yokai | 80 / 0 / 20 | Feeds by frightening visitors; eager to escape; climbs wood | 1 |
| Antjie Somers | Southern African folklore | 110 / 0 / 30 | Feeds by startling visitors or staff, accepts scarecrows and climbs wooden fences | 1 |
| Gnome | Central Europe | 50 / 0 / 2 | Social herbivore that digs sleeping burrows and can tunnel under fences | 2–8 |
| Isonade | Yokai | 450 / 120 / 95 | Hunts fish schools and swimmers in water. Prefers at least 300 m² of water and sleeps submerged. | 1 |
| Yurei | Yokai | 120 / 35 / 60 | Needs no food or water, phases through ordinary fences and sleeps inside gravestones | 1–20 |
| Revenant | European folklore | 150 / 35 / 60 | Needs no food or water, phases through fences and sleeps inside gravestones | 1-20 |
| Draugr | Nordic folklore | 180 / 40 / 60 | Needs no food or water, phases through fences and sleeps inside gravestones | 1-20 |
| Vetala | Indian mythology | 120 / 30 / 60 | Needs no food or water, phases through fences and sleeps inside gravestones | 1-20 |
| Bakotsu | Yokai | 150 / 35 / 60 | Skeletal horse that needs no food or water, phases through fences and sleeps inside gravestones | 1-5 |
| Oni | Yokai | 400 / 90 / 100 | Powerful strikes, rapid hunger and a mountain cave | 1–3 |
| Ogre | European folklore | 480 / 60 / 80 | Enduring forest hunter that sleeps in a cave | 1–3 |
| Rakshasa | Indian mythology | 240 / 50 / 70 | Can phase through ordinary fences when hungry | 1–3 |
| Zimwi | East African folklore | 220 / 0 / 45 | Approaches unnoticed and feeds on fright | 1–3 |
| Bjarndýrakóngur | Nordic folklore | 220 / 48 / 58 | Hunts live prey on rocky ground and sleeps in a cave | 1 |
| Gargoyle (Groteske) | Medieval bestiary | 155 / 32 / 45 | Swoops on live prey and sleeps on a boulder or gravestone | 1 |
| Gryphon (Hyppogryph) | Greek mythology | 190 / 36 / 32 | Hunts schools of fish from the air and builds a tree nest | 1 |
| Pegasus | Greek mythology | 180 / 18 / 8 | Lands in grassy meadows to browse and sleeps in tree shade | 1–4 |
| Ethiopian Pegasus | East African folklore | 180 / 24 / 12 | Horned flying herbivore that prefers open sandy grassland | 1–4 |
| Catoblepas | Medieval bestiary | 240 / 40 / 35 | Eats edible shrubs and reeds, sleeps on the ground and can break fences | 1–3 |
| Ceryneian Hind | Greek mythology | 130 / 20 / 5 | Browses bushes and reeds, flees predators and rests in tree shade | 1–5 |
| Fuzhu | Chinese mythology | 130 / 20 / 5 | Browses bushes and reeds near swamps and rests in tree shade | 1–5 |

Each pair below shares a research record and expedition stock. Variant order is
also the saved visual index, starting at zero.

- **Oni** from Japan retains its original ID and strength. Red Oni and Blue Oni
  have the same powerful strike when trying to escape.
- **Ogre** from France has a grey Spearman and a green Axeman. Both lose 0.18
  energy per second with a 2× multiplier for strenuous activity.
- **Rakshasa** from India has a brown Archer and a golden Sorcerer. At 65 hunger
  both can phase through ordinary fences. Sanctified fencing blocks phasing.
  The Sorcerer casts during the crossing. Weapons use the ordinary hunting range.
- **Zimwi** from Tanzania has an ochre Cleaver Warrior and a dark grey Drummer.
  With `disguisesThreat` enabled, visitors recognise the threat within 2.5 m,
  during a scare and for the following eight seconds. Keepers can supply a
  scarecrow for practice. The cleaver and drum are used to startle, with zero damage.

**Fuzhu (夫諸)** comes from China in the East Asia expedition region.
Its pink plum blossoms move with the icy antlers. The prefab keeps all the
flowers on a single mesh under `DEF_head/Plum Blossoms`. They appear in
the portrait and require no separate placement or care.

**Ceryneian Hind** comes from Greece in the Southern Europe expedition region.
It can live alone or with up to four others within 18 metres. Give it room to
run and leave a clear spot beside a tree for sleeping. Keep it away from
predators. It senses danger within 10 metres and runs at 8 metres per second.

**Pegasus** (Greece, Southern Europe) and **Ethiopian Pegasus** (Ethiopia,
East Africa) have separate expedition stock and research. Both use a roofed
aviary. Set out edible plants with room to land beside them, drinking water
and a shade tree. Both sleep on the ground with their wings folded. Their
flight profiles disable hunting, prey carrying and nest building.

**Gryphon** has two forms, the lion-bodied Gryphon and horse-bodied Hyppogryph.
Both use `Gryphon.asset`, one Southern Europe expedition entry and shared research.
Use **R** in developer placement to cycle between them. The **Aquatic** settings
for preferred water area and minimum swim depth specify how much fishing water
the bird needs and which depths qualify. Leave swimming disabled.

**Bakotsu (馬骨)** is a skeletal horse from Japanese folklore. Expeditions
find it in East Asia. It uses the Unicorn's walking and running speeds and
needs 160 m² of reachable space. It can live alone or with up to four other
Bakotsu within 18 metres.

**Vetala (वेताल)** comes from India in the South Asia expedition region.
The unarmed Basic (0) and club-wielding Grunt (1) share one species profile,
research progress and care requirements. Keep this order for saved parks.

**Draugr** is one Northern European species. Each individual keeps its model
and equipment on reload. The Soldier (0) carries a sword and shield, the
Archer (1) a crossbow and the Boss (2) a poleaxe. The three variants share
combat stats and attack range. The Soldier represents the species in the
encyclopedia. Keep the variant order stable for existing saves.

**Gargoyle** and **Groteske** are names for the same Western Europe species.
Use `Gargoyle.asset` for both. The Research Centre accepts either name.
Press **R** during placement to cycle between the two models. Each animal
keeps its appearance when moved or saved. Both require a roofed aviary.

Find **Bjarndýrakóngur** in Northern Europe on Capture or Dangerous expeditions.
Its territory is Iceland. Edit `Bjarndyrakongur.asset` to tune this species
independently of the Nandi Bear. Its rumour draws on the guiding light in
[Iceland's Halló heimur 1](https://vefir.mms.is/flettibaekur/namsefni/hallo_heimur_1/97/).

These are prototype balancing values. Chupacabra damage equals goat health, so one successful strike kills a full-health goat. A non-lethal strike reduces health rather than automatically killing its target. **Attack Seconds** controls strike timing. There is no automatic resurrection. **Origin** identifies the species' setting; it does not assign an enclosure or change combat by itself.

## Creature portraits and scale

The first park of a session generates a portrait and a side silhouette for each
visual variant from its prefab or procedural placeholder. The encyclopedia and
developer placement menu use the primary **Visual Prefab**. Each placement
tile shares the cached portrait texture and falls back to the creature icon
if the portrait is unavailable. Inspection uses the individual's model.
Add alternatives in **Additional Visuals** and keep their order stable for
saved parks. New spawns choose randomly. For developer placement, use **R**
to cycle models. All variants share the same species and research. Changing a
model or its scale takes effect the next time Play mode starts. Later parks in
the same session reuse the generated textures. The stills use a neutral pose
and fixed lighting, so moving a creature or changing the weather leaves them
unchanged. Staff and visitor information cards keep the paired birds.

For new prefabs, face the model along local +Z. The portrait camera recognizes
`Head`, `Head_M_joint` and the Unicorn rig's `def_head`. When the renderer cannot find a
head or face, it frames the full prefab. Check the framing in the creature
panel after swapping in a new model.

For unusual proportions, set **Portrait Diameter** to a positive width in
model units and adjust **Portrait Offset** along the model axes. The offset
starts at the head joint or, if absent, the model centre. The Nandi Bear uses
this to keep its eyes and muzzle in frame below the branches. A width of zero
restores automatic framing. These controls leave the encyclopedia scale unchanged.

Use **Portrait Camera Direction** to choose a different view for a species.
It points from the portrait centre towards the camera. Positive Z faces the
creature head-on. A slightly negative Y lets the camera look under the Draugr's
helmet. Set all three components to zero to restore the default view.

The encyclopedia compares each silhouette with an adult visitor scaled to
**1.80 metres**. Both share the same ground line and scale. The displayed length
and height measure the visible side view, including horns, tails and other
extremities. For the fish school this is the whole group. These measurements
follow the current artwork and have no effect on navigation or gameplay bounds.
Adjust **Creature Comparison Height** on `UI/Resources/ArtDecoDatabase.asset` to
change the height of the comparison in the scrolling article.

## Encyclopedia pages

Creature encyclopedia pages present a short introduction, territory, mythological
origin, diet, habitat category and exhibition rating. Care notes remain linked to
the existing diet, habitat, social and containment research discoveries; browsing
does not grant knowledge. Ground preferences appear with habitat research.

Default introductions are English entries named `creature.biography.<asset name in
lowercase>` in `Resources/Localization/localization.csv`. The species profile's
**Biography** field overrides that default with a localization ID or literal text.
The article geometry and spacing are editable in **UI > Resources >
ArtDecoDatabase**, under **Creature Encyclopedia Articles**. All new labels use
that definition's font and the normal localization fallbacks.

## Hunger, fear and health

Hunger runs from **0 (full)** to **100 (starving)**. **Initial Hunger**, **Hunger Per Second**, **Hunt Threshold** and **Food Relief** tune the feeding loop. Goat grazing uses **Graze Seconds**. Carnivores pursue matching **Prey Tags**. Bakotsu, Draugr, Revenants, Vetala and Yurei never gain hunger. Oni gains 4 per second.

Hitotsume has **Fear** diet and **Feeds On Fear** enabled. It approaches a visitor, performs a timed scare, and gains hunger relief from a successful fright without dealing damage. **Scare Range** is 6 metres, **Scare Seconds** is 1.5 and **Scare Cooldown Seconds** is 8. A scare is distinct from an attack.

Fear runs from **0 (calm)** to **100 (terrified)**. A visible creature with a higher **Threat** can frighten a lower-threat creature within its perception/fear range. Equal threat does not automatically frighten peers. Safe barriers and perception still matter; threat is not a map-wide aura. Fear accumulated during danger takes time to recover. Goats retain their close 3-metre fear range. Visitors have 60 health, zero damage and threat 10, so even harmless Hitotsume can scare them.

**Maximum Health** and **Damage** are separate from hunger relief. Damage of zero cannot kill an animal or break a fence. Hunger reaching 100 does not yet cause starvation death. Saving individual needs between sessions and a full medical system are separate features.

## Environment, sleep and social needs

Chupacabras want **2 trees within 12 metres**, **100 square metres** of reachable space and a group of 2-3. They must reach and climb a tree before sleeping restores energy.

Bakotsu, Draugr, Revenants, Vetala and Yurei each want **2 gravestones within 12 metres**. Allow **160 m²** of reachable space for Bakotsu and **60 m²** for the others. Place gravestones from **Enclosures > Place gravestones**. These species sleep inside a reachable gravestone and retreat there when frightened. Removing the occupied gravestone wakes the creature. None can sleep on bare ground.

Oni wants **500 square metres** of reachable space per animal and tolerates groups up to 3. Hitotsume prefers solitude and 80 square metres. Goats need 48 square metres and prefer 2-8 other goats. Goat, Hitotsume and Oni sleep on the ground.

Energy runs from **100 (rested)** to **0 (exhausted)**; exhaustion is its inverse. Awake activity drains energy. Hunting, fleeing, attacking and other strenuous actions consume it faster; socializing has a separate multiplier. Actual sleeping restores energy until **Wake Threshold**. Ordinary **Resting** is an awake pause. Defaults are 100 initial energy, 0.35 baseline drain/second, sleep threshold 20, wake threshold 85 and recovery 8/second. To test sleep quickly, temporarily set **Initial Energy** to 15, then restore it to 100 afterwards.

**Happiness** combines fullness, hydration, rest, calmness, environment, available space and herd satisfaction. Serious unmet needs also limit target happiness and directly raise agitation; good habitat or grouping cannot cancel starvation or complete exhaustion. Actual happiness and agitation change gradually, and the information panel identifies unmet needs. Ground and required shelter are checked individually as well as in the Environment summary. See [Creature wellbeing and urgent needs](Creature-Wellbeing-Guide.md) for adjustable thresholds, weights and response speeds. Companion counts use reachable ground and **Herd Range**, never enclosure ownership. Yurei and Oni use a large herd range so their group limits apply across the accessible area.

## Fences and movement

Casual exploration uses walking routes. Local food and sleep sites are preferred. **Settling Seconds** delays non-urgent climbing for newly placed animals (45 seconds by default); severe hunger, exhaustion, fleeing and a deliberate escape intention can override that caution. Gaps remain ordinary ground.

| Fence | Health | Climbing | Digging | Phasing |
| --- | --- | --- | --- | --- |
| Wooden | 120 | Allowed | Allowed | Allowed |
| Spiked | 220 | Blocked | Allowed | Allowed |
| Heavy / reinforced | 800 | Allowed | Allowed | Allowed |
| Sanctified | 300 | Blocked | Allowed | Blocked |
| Deep | 400 | Allowed | Blocked | Allowed |
| Aviary | 500 | Blocked | Allowed | Allowed |
| Aquarium | 650 | Blocked | Blocked | Allowed |

These permissions apply to creatures with the corresponding ability. Bakotsu, Draugr, Revenants, Vetala and Yurei can phase through eligible barriers at any hunger level. Phasing leaves the fence intact.

All standard fences take full damage from creature strikes. Reinforced fences give keepers more time to repair damage. At zero health the barrier disappears and its edge becomes traversable.

Closed staff gates block climbing and inherit the fence's remaining health, digging and phasing rules. Authorized staff retain their gate access.

## Escape intentions

Hunger above 75, agitation and space pressure add to a rare base escape chance. The ordinary baseline is **0.05% per minute**; Hitotsume uses **12% per minute** because escaping to frighten people is a strong motivation. Successful purposeful pursuits can also involve barrier abilities independently of a random escape roll.

The information panel shows current chance, contributing reasons, space pressure and attempt status. This is the chance of forming an intention, not of defeating a fence. Sleeping, urgent actions and cooldowns pause rolls. Probability accounts for elapsed time rather than frame count. Space pressure compares shared ordinary ground area with the combined minimum space needs of animals there, excluding visitors. Species do not acquire new abilities just because they want to escape.

To add another profile, right-click the Creatures folder and choose **Create > Mythologicum > Creature species**. Existing rules and values are editable data; genuinely new abilities require code support. Leave **Manually Placeable** enabled to include a species in the creature menu.

## Aquatic species

Kappa (`Kappa.asset`) is a Yokai predator from Japan, with a preferred total group
of 2-3. The Kelpie is a solitary Scottish water horse. New specimens come from
**British Isles** expeditions. Keep `Nokk.asset` and its internal ID `Nokk` for
saved animals, research and expedition stock. Previously captured individuals
retain their recorded region.
Both swim, walk on land and use reachable water as their required shelter. They
prefer human prey and also accept goats and other matching meat prey, dragging
captured victims into water before feeding.

Their editable **Aquatic** settings cover swimming depth and speed, water search
radius and preferred area, water preference, preferred prey, capture timing,
dragging speed and time spent subduing prey. Their ordinary **Prey Tags** still
define which actors they may hunt. The Kelpie uses the Horse Thoroughbred rig
with a turquoise material in `Materials/Creatures/Kelpie`. Its extra swamp
submersion is 0.15 m to keep the muzzle above water at rest.
See the [habitat guide](Habitat-Guide.md#kappa-and-kelpie-swamp-predators) for starting
values, pond setup and manual checks.
