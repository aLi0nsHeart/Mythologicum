# Permanent expedition regions

Use these **23 regions** for Mythologicum's world map and all future creature
additions. This is the game's agreed geographic scheme, based on the designer's
four reference maps, with Oceania and Antarctica added explicitly. Country and
cultural origin labels on species remain independent of expedition regions.

| Map group | Permanent regions |
| --- | --- |
| Americas | North America; Central America; Caribbean; South America |
| Europe | British Isles; Northern Europe; Western Europe; Eastern Europe; Southern Europe |
| Africa | North Africa; West Africa; Central Africa; East Africa; Southern Africa |
| Asia | West Asia; Central Asia; South Asia; East Asia; Southeast Asia; North Asia |
| Oceania | Australia & New Zealand; Pacific Islands |
| Antarctica | Antarctica |

The supplied European map places Germany, Austria and Switzerland in Western
Europe, and Poland and the Baltic states in Eastern Europe. Northern Europe
includes Iceland, Denmark, Norway, Sweden and Finland. The British Isles are a
separate expedition region. The supplied Asian map places Mongolia, China and
Japan in East Asia. These conventions determine game regions even where other
geographic classifications differ.

Oceania's Pacific Islands group covers the island areas outside Australia and
New Zealand. Antarctica has its own map group. Regions without assigned creatures
remain visible for future content; their expedition permits cannot be purchased.

## Current creature distribution

| Region | Current species |
| --- | --- |
| North America | Chupacabra, Wendigo, Thunderbird, Kalupelik |
| Central America, Caribbean, South America | Chupacabra |
| British Isles | Aspidochelone, Kelpie |
| Northern Europe | Illhveli, Bjarndýrakóngur, Draugr |
| Western Europe | Wolpertinger, Unicorn, Waldschrat, Tatzelwurm, Gargoyle, Ogre (France), Gnome (Germany) |
| Eastern Europe | Revenant |
| Southern Europe | Gryphon (Hyppogryph), Ceryneian Hind, Pegasus (Greece) |
| West Africa | Ninki Nanka, Catoblepas |
| Central Africa | Mokele-Mbembe, Abada, Catoblepas |
| East Africa | Nandi Bear, Dingonek, Marozi, Catoblepas, Zimwi (Tanzania), Ethiopian Pegasus (Ethiopia) |
| Southern Africa | Grootslang, Inkanyamba, Aigamuxa, Catoblepas, Antjie Somers (South Africa) |
| West Asia | Manticore |
| South Asia | Vetala (India), Rakshasa (India) |
| East Asia | Hitotsume, Yurei, Oni, Kappa, Allghoi Khorkhoi, Bakotsu, Fuzhu, Isonade (Japan) |

The table records authored assignments. Each park filters these assignments
by the **Active** checkbox on each creature asset. Domestic feeders stay out
of expedition rosters. The map keeps its markers and existing permits.
See [North American creatures](North-American-Creatures-Guide.md)
for the new profiles and aviary/aquarium care. Bigfoot, Yeti and the Loch Ness
Monster remain reserved for DLC and are absent from the base expedition pools.

Mongolia, Persia, Central Europe and Yokai can still appear as species origins.
For example, Allghoi Khorkhoi retains **Mongolia** as its origin while being
found through **East Asia** expeditions. Adding a creature from a new country
means assigning it to one of the existing regions.

## Designer settings

Select a species under **Assets > Mythologicum > Resources > Creatures** and
check **Active** when its model is ready. Open or reload a park to update the
encyclopedia, Research Centre, regional rosters, eligible captures and holding
lists. The game keeps inactive animals off the map and preserves their saved
data, knowledge and inventory. The tutorial skips the Chupacabra lessons until
that species is active. Its Central America assignment is already configured.

Select **Assets > Mythologicum > Resources > Progression > DefaultProgression**.
Under **Rules > Regions**, each entry has its stable ID, localized name,
continent group, permit cost, legacy map position and species IDs. Adjust prices
and creature pools there. Keep the agreed region IDs and groups.
The large world overview shows all 23 flag-icon region markers together.
Hover a marker for its localized name; select it to show its permit and creatures
below the map, with mission controls in the compact right column. Team icons
appear at the top, with busy teams greyed out. The selected location's current
mission and progress appear at the bottom right. Only one new mission can run
per location; different locations can run concurrently. There is no continent
filter to hide regions.
The Art Deco expedition panel uses
`Assets/Mythologicum/UI/Resources/ArtDecoExpeditions.asset`, also available in
**Mythologicum > Gameplay > Balancing Tools > Expedition map**. It controls the
frame and control rectangles, font, colours, map artwork and background blur.
The supplied `UI/World Map/Expedition-WorldMap.png` includes Antarctica. Its
importer preserves non-power-of-two source dimensions. **Stretch Map To Frame**
is enabled to fill the gold border on both axes with the complete image. This
slightly adjusts its aspect ratio; no countries are cropped. **Map Inset** sets
the distance from the outer border. Turn stretching off to fit the native aspect
ratio instead. Marker icons keep their own proportions.

For this artwork, adjust **Anchors > Position** on ArtDecoExpeditions instead
of changing the progression catalogue. Coordinates run from (0,0) at bottom
left to (1,1) at top right. These visual anchors do not change saved destinations,
region ownership, reward pools or species origins. Crowded markers move slightly
to remain independently clickable. Displaced markers have a short connector
and a dot at their exact geographic anchor. Antarctica is marked directly on
the continent; the old inset has been removed. The destination icon can be
changed through **Marker Icon**. All 23 region IDs remain on the same screen.
The original progression **Map Position** remains a fallback for an anchor
that has not been configured; it is not the coordinate system of this artwork.

`Scripts/Progression/WorldRegionCatalog.cs` contains the authoritative region
list and fallback defaults. The serialized asset must match it geographically;
designer balancing can change costs and species pools. Names use
`expedition.region.*` and `expedition.continent.*` localization IDs. New strings
have English source text and use the existing English fallback in untranslated
languages.

## Existing saves

Old regional access and active expeditions migrate when loaded:

| Former region | Current region |
| --- | --- |
| Central Europe | Western Europe |
| Japan, China, Mongolia | East Asia |
| Middle East | West Asia |
| Combined West & Central Africa | West Africa and Central Africa |

Merged access is counted once. An old combined African permit retains access to
both new regions. Its active Mokele-Mbembe and Abada expeditions move to Central
Africa; other expeditions remain in West Africa. New West Africa permits only
unlock West Africa. Mission timing, assigned teams, outcomes, rewards and owned
specimens remain intact. New saves write only the permanent IDs and a region
schema marker so a later load does not repeat the old split.

## Quick Play-mode check

1. Open **Park Management > Expeditions**. Check that all 23 world-map markers are visible
   together and that hovering them reveals the correct region names.
2. Select East Asia and confirm that only active species are offered at their
   relevant mission difficulties.
3. Check that empty regions show the empty roster and disable permit purchases
   and mission launches.
4. Load an older park with permits or active missions. Check migrated access,
   remaining mission time and specimen stock, then save and load again.
