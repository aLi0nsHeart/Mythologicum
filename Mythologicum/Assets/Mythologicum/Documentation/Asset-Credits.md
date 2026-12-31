# Third-party art credits

## Flat Kit: Toon Shading and Water

Dustyroom, version 4.9.15, Unity Asset Store package 143368.
The park uses Flat Kit's URP Stylized Surface
lighting and Outline image effect. The project copies of `StylizedInput.hlsl`,
`Lighting_DR.hlsl` and `OutlineCore.hlsl` live in
`Assets/Mythologicum/Materials/FlatKit`. The first two come from
`Assets/FlatKit/Shaders/StylizedSurface/LibraryUrp`. The third comes from
`Assets/FlatKit/[Render Pipeline] URP/RenderFeatures/Outline`.
Mythologicum combines them in `ParkIllustration.shader`. The original import,
demo scenes and water shaders are unused at runtime.

## Low Poly Bird: Nests

PULSAR BYTES, version 1.0, Unity Asset Store package 229812. From
`Assets/Low Poly Bird Nests/Meshes`, the park uses the `Wood_Mat` submesh
of `Nest_06.fbx`, `Nest_12.fbx` and `Nest_20.fbx` at LOD1. The standalone
meshes under `Assets/Mythologicum/Models/Environment/BirdNests` have their
prefab rotation applied, a centred base and a unit diameter. Creature-built
nests use the upright bowls. Burrows invert them and use the park's soil
material. `BurrowEntrance.asset` is an original soil arch and recessed tunnel.
The pack's eggs, materials, prefabs and demo are unused at runtime.

## Low Poly Cliff Pack

Broken Vector, version 1.1, Unity Asset Store package 67289. From
`Assets/BrokenVector/LowPolyCliffPack`, the park uses `Clifftile Straight 1`,
`Clifftile Straight 2`, `Clifftile Straight 3`, `Clifftile Diagonal`,
`Clifftile Convex` and `Clifftile Concave` under
`Assets/Mythologicum/Models/Environment/Cliffs`. The pack's `Colorscheme Grey.png`
is copied to `Textures/Terrain/CliffGrey.png` and used by the project URP material
`Materials/Terrain/CliffGrey.mat`. The runtime fits the readable meshes to local
elevations, caps their open edges and combines them by terrain chunk. The upper
ledges use the park's blended biome material. No pack scripts or prefabs are required.

## Low Poly Water

Version 1.0, Unity Asset Store package 107563. The source folder is
`Assets/LowPolyWater_Pack`. Natural ponds and aquarium pools use the following
assets under `Assets/Mythologicum`.

| Pack source | Project use |
| --- | --- |
| `Shaders/WaterShaded.shader` and `Scripts/LowPolyWater.cs` | `Resources/Terrain/LowPolyWater.shader` adapts the lighting, scrolling foam, depth blend and sine waves for URP. Wave motion runs on the GPU. |
| `Materials/LowPolyWaterMaterial.mat` | `Materials/Terrain/LowPolyWater.mat` adapts the water controls to park scale and keeps the park's deep water tint. |
| `Textures/Foam.tga` | `Textures/Terrain/WaterFoam.tga` supplies both layers of shore foam. |

The demo island, ocean plane, camera animation and plane generator are unused.

## Farland Skies - Cloudy Crown

Version 1.0, Unity Asset Store package 60004. Source folders are under
`Assets/FarlandSkies/Skyboxes`. Each sky uses all six matching PNGs from its
`Textures` folder. Each project copy is a cubemap strip in
`Assets/Mythologicum/Textures/Environment/FarlandSkies`.

| Park weather | Source folder | Project texture |
| --- | --- | --- |
| Sunny | CloudyCrown_01_Midday | CloudyCrown_Midday.png |
| Rainy | CloudyCrown_03_Midnight | CloudyCrown_Midnight.png |
| Misty (Foggy) | CloudyCrown_04_Sunset | CloudyCrown_Sunset.png |
| Dry | CloudyCrown_05_Daybreak | CloudyCrown_Daybreak.png |

The weather sky and distant city haze share these cubemaps. The project uses
its own weather shaders and transitions. The Evening set and demo are unused.

## Low Poly Animated Fantasy Creatures — polyperfect

Version 2.2, Unity Asset Store package 292803. Imported under
`Assets/polyperfect/Low Poly Animated Fantasy Creatures`.

| Creature | Source assets | Game use |
| --- | --- | --- |
| Unicorn | `Meshes/Horses Fantasy/SKM_Horse_Unicorn.fbx`, `Textures/Creatures/Horse_Unicorn_COL_2k.png`, `Textures/Creatures/Textures_Creatures_AO/Horse_Unicorn_COL_AO.png` | Original mesh and rig at native scale, idle, walk, run, attack, hit and death clips, colour and ambient occlusion maps |
| Nandi Bear | `Meshes/Bears Fantasy/SKM_Bear_Fantasy_Forest.fbx`, `Textures/Creatures/Bear_Fantasy_Forest_COL_2k.png`, `Textures/Creatures/Textures_Creatures_AO/Bear_Fantasy_Forest_AO_2k.png`, `Textures/Creatures/Textures_Creatures_EMIT/Bear_Fantasy_Forest_EMIT_2k.png` | Bear Fantasy Forest mesh and rig at native scale, idle, walk, run, attack, hit and death clips, colour, ambient occlusion and emission maps |
| Bjarndýrakóngur | `Meshes/Bears Fantasy/SKM_Bear_Fantasy_Snow.fbx`, `Textures/Creatures/Bear_Fantasy_Snow_COL_2k.png`, `Textures/Creatures/Textures_Creatures_AO/Bear_Fantasy_Snow_AO_2k.png`, `Textures/Creatures/Textures_Creatures_EMIT/Bear_Fantasy_Snow_EMIT_2k.png` | Bear Fantasy Snow mesh and rig at native scale, idle, walk, run, attack, hit and death clips, colour, ambient occlusion and emission maps |
| Waldschrat | `Meshes/Stags/SKM_Stag_Fantasy_Undead.fbx`, `Textures/Creatures/Stag_Fantasy_Undead_COL_2k.png`, `Textures/Creatures/Textures_Creatures_AO/Stag_Fantasy_Undead_AO_2k.png` | Stag Fantasy Undead mesh and rig at native scale, idle, walk, run, eat, attack, hit and death clips, colour and ambient occlusion maps |
| Kelpie | `Meshes/Horses Fantasy/SKM_Horse_Thoroughbred.fbx`, `Textures/Creatures/Horse_Thoroughbred_COL_2k.png`, `Textures/Creatures/Textures_Creatures_AO/Horse_Thoroughbred_AO_2k.png` | Horse Thoroughbred mesh and rig at native scale, idle, walk, run, attack, hit and death clips, colour and ambient occlusion maps |

Catoblepas uses `Meshes/Bulls Fantasy/SKM_Bull_Fantasy.fbx` at native scale
with its rig and Idle, Walk, Run, Attack, Eat, Sleep, Hit and Death clips.
The source model also includes Jog. The material uses the colour map
`Textures/Creatures/Bull_Fantasy_COL_2k.png`, ambient occlusion map
`Textures/Creatures/Textures_Creatures_AO/Bull_Fantasy_AO_2k.png` and emission map
`Textures/Creatures/Textures_Creatures_EMIT/Bull_Fantasy_EMIT_2k.png`.

The following pairs use polyperfect's Orc rigs. The source column identifies
`Meshes/Orcs/SKM_Orc_<source>.fbx` and the matching socket layout in
`_Prefabs/Creatures/Orc_<source>.prefab`. Equipment names refer to
`Meshes/_Weapons/SM_<item>_Orc.fbx`.

| Species and variant | Project folder | Source | Equipment |
| --- | --- | --- | --- |
| Oni · Red | OniRed | Female | None |
| Oni · Blue | OniBlue | Male | None |
| Ogre · Spearman | OgreSpearman | Warrior_Catcher | Catcher |
| Ogre · Axeman | OgreAxeman | Warrior | Bardiche |
| Rakshasa · Archer | RakshasaArcher | Archer | Bow, Arrow |
| Rakshasa · Sorcerer | RakshasaSorcerer | Shaman | Staff |
| Zimwi · Cleaver Warrior | ZimwiCleaver | Warrior_Cleaver | Cleaver, Shield |
| Zimwi · Drummer | ZimwiDrummer | Warrior_Drummer | Drum, Drum_Stick, Banner |

Each project folder appears under `Creatures` in Models, Textures, Materials,
Animations and Prefabs. The skinned mesh separates tinted skin from the original
clothing and equipment. All eight use Idle, Walk, Run, Attack, Hit and Death.
Warrior supplies Death1 and Death2. Shaman adds Cast and Warrior_Drummer adds
Play. The controllers reuse Idle for resting and eating.

Each uses `Textures/Creatures/Orc_<source>_COL_2k.png` and the corresponding
`_METAL_2k.png`. Metallic maps come from `Textures_Creatures_METAL` for Female,
Male, Archer and Warrior_Drummer and from `Textures_Creatures_AO` for the
other four. All except Archer also use the corresponding `_AO_2k.png` in
`Textures_Creatures_AO`.

Pegasus and Ethiopian Pegasus share `Meshes/Horses Fantasy/SKM_Horse_Pegasus.fbx`,
`Textures/Creatures/Horse_Pegasus_COL_2k.png` and
`Textures/Creatures/Textures_Creatures_AO/Horse_Pegasus_AO_2k.png`. Project
copies live in `Creatures/Pegasus` under Models, Textures, Materials, Animations
and Prefabs. The controller uses Idle, Walk, Run, Attack, Death, Hit, TakingOff,
FlyingInPlace and Landing. A synchronized layer offsets the baked flight height
so the simulation controls altitude. Grazing and resting poses derive from
Idle. The Ethiopian Pegasus prefab adds a red sand tint and a project-made
pair of swept horns attached to the animated head.

Ceryneian Hind uses `Meshes/Stags/SKM_Stag_Fantasy_Common.fbx` at native scale,
including the rig and Idle, Walk, Run, Eat, Attack, Hit and Death clips.
The FBX also retains Jog. The coat uses `Textures/Creatures/Stag_Fantasy_Common_COL_2k.png`
and `Textures/Creatures/Textures_Creatures_AO/Stag_Fantasy_Common_AO_2k.png`.
The project mesh `Models/Creatures/CeryneianHind/CeryneianHind.asset` separates
the antlers and hooves for gold and bronze materials. The standing rest loop
adapts the stag's idle pose with a lowered neck and gentle breathing.

Fuzhu uses `Meshes/Stags/SKM_Stag_Fantasy_Frost.fbx` at native scale, including
the rig and Idle, Walk, Run, Eat, Attack, Hit and Death clips. The FBX also
retains Jog. The coat uses `Textures/Creatures/Stag_Fantasy_Frost_COL_2k.png`
and `Textures/Creatures/Textures_Creatures_AO/Stag_Fantasy_Frost_AO_2k.png`.
The standing rest loop adapts the stag's idle pose. The plum blossoms, buds
and leaves are original Mythologicum geometry attached to the head joint.

Bakotsu uses `Meshes/Horses Fantasy/SKM_Horse_Skeleton.fbx` at native scale,
including the rig and Idle, Walk, Run, Attack, Hit and Death clips. The FBX
retains the initial pose and an alternative dramatic death. The material uses
`Textures/Creatures/Horse_Skeleton_COL_2k.png`,
`Textures/Creatures/Textures_Creatures_AO/Horse_Skeleton_AO_2k.png` and
`Textures/Creatures/Textures_Creatures_EMIT/Horse_Skeleton_EMIT_2k.png`.

Revenant uses `Meshes/Skeletons/SKM_Skeleton_Mage.fbx` at native scale with its
rig and Idle, Walk, Run, Attack, Hit and Death clips. The staff comes from
`Meshes/_Weapons/SM_Staff_Skeleton.fbx`. The right-hand attachment follows
`_Prefabs/Creatures/Skeleton_Mage.prefab` and `_Prefabs/Weapons/Staff_Skeleton.prefab`.
The two materials use the following maps under `Textures/Creatures/`.

| Map | Skeleton Mage | Staff |
| --- | --- | --- |
| Colour | `Skeleton_Mage_COL_2k.png` | `Weapons_Skeleton_COL_2k.png` |
| Ambient occlusion | `Textures_Creatures_AO/Skeleton_Mage_AO_2k.png` | `Textures_Creatures_AO/Weapons_Skeleton_AO_2k.png` |
| Emission | `Textures_Creatures_EMIT/Skeleton_Mage_EMIT_2k.png` | — |
| Metallic | — | `Textures_Creatures_METAL/Weapons_Skeleton_METAL_2k.png` |

Draugr uses the following three skeletons at native scale. Each uses its own
rig and Idle, Walk, Run, Attack, Hit and Death clips. Weapon placement follows
the corresponding pack prefabs under `_Prefabs/Creatures` and `_Prefabs/Weapons`.

| Variant | Model in `Meshes/Skeletons/` | Equipment in `Meshes/_Weapons/` |
| --- | --- | --- |
| Soldier | `SKM_Skeleton_Soldier.fbx` | `SM_Sword_Skeleton.fbx`, `SM_Shield_Skeleton.fbx` |
| Archer | `SKM_Skeleton_Archer.fbx` | `SM_Crossbow_Skeleton.fbx` |
| Boss | `SKM_Skeleton_Soldier_Boss.fbx` | `SM_Poleaxe_Skeleton.fbx` |

Under `Textures/Creatures/`, each body uses its model name without `SKM_`
for the colour (`_COL_2k.png`), ambient occlusion (`_AO_2k.png`), emission
(`_EMIT_2k.png`) and metallic (`_METAL_2k.png`) maps. The last three come
from `Textures_Creatures_AO`, `Textures_Creatures_EMIT` and `Textures_Creatures_METAL`.
All four weapons share the project's `Materials/Creatures/Revenant/SkeletonStaff.mat`
and its three `Weapons_Skeleton` maps listed above.

Vetala uses `Meshes/Skeletons/SKM_Skeleton_Basic.fbx` and
`Meshes/Skeletons/SKM_Skeleton_Grunt.fbx` at native scale. Both use their
original rigs and Idle, Walk, Run, Attack, Hit and Death clips. Basic is
unarmed. Grunt carries `Meshes/_Weapons/SM_Club_Skeleton.fbx` on its right
hand following `_Prefabs/Creatures/Skeleton_Grunt.prefab` and
`_Prefabs/Weapons/Club_Skeleton.prefab`. The club shares the project's
`SkeletonStaff.mat` and the `Weapons_Skeleton` maps listed above.

| Vetala map under `Textures/Creatures/` | Basic | Grunt |
| --- | --- | --- |
| Colour | `Skeleton_Basic_COL_2k.png` | `Skeleton_Grunt_COL_2k.png` |
| Ambient occlusion | `Textures_Creatures_AO/Skeleton_Basic_AO_2k.png` | `Textures_Creatures_AO/Skeleton_Grunt_AO_2k.png` |
| Emission | `Textures_Creatures_EMIT/Skeleton_Basic_EMIT_2k.png` | `Textures_Creatures_EMIT/Skeleton_Grunt_EMIT_2k.png` |
| Metallic | — | `Textures_Creatures_METAL/Skeleton_Grunt_METAL_2k.png` |

Gargoyle (also called Groteske) uses both `Meshes/Gargoyles/SKM_Gargoyle.fbx`
and `Meshes/Gargoyles/SKM_Gargoyle_Boss.fbx`. Both variants use their own
rig, Idle, Walk, Run, Attack, Hit, Death, TakingOff, Flying and Landing clips.
Their colour maps are `Textures/Creatures/Gargoyle_COL_2k.png` and
`Textures/Creatures/Gargoyle_Boss_COL_2k.png`. Occlusion maps are
`Gargoyle_AO_2k.png` and `Gargoyle_Boss_AO_2k.png` in
`Textures/Creatures/Textures_Creatures_AO`. A synchronized controller layer
offsets the height baked into flight clips so navigation controls altitude.
Sleep holds a folded-wing idle pose.

Gryphon (also called Hyppogryph) uses `Meshes/Gryphons/SKM_Gryphon.fbx`
and `Meshes/Hippogryph/SKM_Hippogryph.fbx` with their respective rigs and
Idle, Walking, Run, Attack, Hit, Death, TakingOff, FlyingInPlace and Landing
clips. Colour maps are `Textures/Creatures/Gryphon_COL_2k.png` and
`Textures/Creatures/Hippogryph_COL_2k.png`. Occlusion maps are
`Gryphon_AO_2k.png` and `Hippogryph_AO_2k.png` under
`Textures/Creatures/Textures_Creatures_AO`. Both controllers compensate for
the vertical movement in the flight clips and hold a still pose for sleep.

Project copies are under `Assets/Mythologicum` in `Models`, `Textures`,
`Materials`, `Animations` and `Prefabs`, each in `Creatures/Unicorn`,
`Creatures/NandiBear`, `Creatures/Bjarndyrakongur`, `Creatures/Waldschrat`,
`Creatures/Kelpie`, `Creatures/Gargoyle`, `Creatures/Groteske`, `Creatures/Gryphon`,
`Creatures/Catoblepas`, `Creatures/Revenant`, `Creatures/Draugr`, `Creatures/Vetala`,
`Creatures/Bakotsu`, `Creatures/CeryneianHind` or `Creatures/Fuzhu`. Each uses
project URP materials and an Animator Controller.
Revenant, Draugr, Vetala and Bakotsu hold a still idle pose during sedation.
Unicorn grazing and standing rest are adapted from its idle animation. Its
FBX also retains the initial pose and alternative dramatic death. Nandi Bear
feeding and resting loops adapt poses from the hit and death clips respectively.
Bjarndýrakóngur shares those two loops with the Nandi Bear.
Waldschrat's standing rest uses the stag's idle pose with a lowered neck and
gentle ear motion. The FBX also retains the unused jog clip.
The Kelpie material tints the Thoroughbred's coat turquoise. The project texture
importer uses the red channel for all three colour channels to preserve the
contrast of the mane and markings. Feeding and resting adapt the horse's idle clip.
The pack's showcase, scripts, icons and override controllers are unused.

### Gnome

The seven forms share one species. Keep the variant order below for saved parks.
The source models are `Meshes/Dwarves/SKM_Dwarf_<source>.fbx`. Their equipment
comes from `Meshes/_Weapons/SM_<item>_Dwarf.fbx`. The placement of each item
comes from the matching creature and weapon prefabs under `_Prefabs`.

| Variant | Local prefab | Source | Equipment |
| --- | --- | --- | --- |
| 0 | GnomeGardener | Casual_Male | Custom pointed cap |
| 1 | GnomeHerbalist | Casual_Woman | Custom pointed cap |
| 2 | GnomeMiner | Miner_Male | Pickaxe, Chest |
| 3 | GnomeRanger | Ranger_Male | Crossbow |
| 4 | GnomeSmith | Berserk_Male | Hammer, Axe |
| 5 | GnomeHammer | Warrior_Male | Hammer_War |
| 6 | GnomeGuard | Warrior_Woman | Shield, Axe_War |

Source textures include `Textures/Creatures/Dwarf_<source>_COL_2k.png`,
`Textures_Creatures_AO/Dwarf_<source>_AO_2k.png` and, except for Casual_Woman,
`Textures_Creatures_METAL/Dwarf_<source>_METAL_2k.png` under the same texture
directory. Unity imports these maps at up to 512 pixels for the scaled-down
models. The local files retain the full source resolution. Local assets live
in `Creatures/Gnome` under Models, Textures, Materials, Animations and Prefabs.
The skinned meshes separate clothing,
headwear and hair for recolouring. The pointed caps follow the head bone.
Each controller uses the model's Idle, Walk, Run, Attack1, Hit and Death
clips and reuses Idle for eating and resting.

## Fish - PolyPack — Alstra Infinite

School of Fish uses `Models/FishV1.fbx` through `Models/FishV4.fbx` and
`Texture/PolyPackFish.png` from `Assets/Alstra Infinite/Fish - PolyPack`.
Each source mesh forms one seven-fish school. The game supplies its own
swimming animation and shared URP material. The showcase, original prefabs
and original material are unused.

The project copies live in `Assets/Mythologicum` under `Models`, `Materials`,
`Textures` and `Prefabs`, each in `Creatures/FishSchool`. The conversion
tool is `Tests/Creatures/Unity/FishSchoolBake.cs`.

Isonade uses the same pack's `Models/SharkV1.fbx`. The conversion enlarges
the tail, adds curved hooks and amber eyes, and builds a custom palette
and two swimming blend shapes. The standalone assets live in
`Creatures/Isonade` under the same four project folders. To rebuild them,
copy the source FBX into `Assets/FishInput` in a disposable LocalCache
project and run `IsonadeBake.Run` from `Tests/Creatures/Unity/IsonadeBake.cs`.

## Poly Halloween Pack — polyperfect

The shared import stores the following 11 source prefabs under `Assets/polyperfect/Poly Christmas/Prefabs`.

| Source folder | Models used | In game |
| --- | --- | --- |
| Halloween | Gravestone_Old_Classic_Cross, Gravestone_Old_Classic_Broken, Gravestone_Old_Cross, Gravestone_Old_Small_A, Gravestone_Old_Small_B, Gravestone_Old_Small_C, Gravestone_Old_Tower | Seven gravestone variants |
| Halloween | Scarecrow_B, Scarecrow_A | Two scarecrow variants |
| Modular Parts/Fences | Wall_Graveyard_2m, Wall_Graveyard_Pillar | Park perimeter and opening posts |

Project copies live under `Assets/Mythologicum` in the `Environment/PolyHalloween` folders under Models, Prefabs and UI. The two menu images were rendered from Gravestone_Old_Classic_Cross and Scarecrow_B. All 11 models share the project's Poly Nature copy of M_Universal_A and Universal_A_Alb.

Yurei uses the adult ghost from Poly Halloween 1.1 (Unity Asset Store package
236625), imported as `Assets/polyperfect/Poly Christmas/Meshes/People/SKM_Man_Ghost_Halloween.fbx`.
The project copy in `Models/Creatures/Yurei` supplies the humanoid avatar.
`YureiGhost.asset` contains the skinned mesh with the hat and band removed.
`Prefabs/Creatures/Yurei/YureiGhost.prefab` uses that mesh and the shared
Poly Nature palette above.

Antjie Somers uses the **Man_Killer_Halloween** humanoid from the same
Poly Halloween package. The source file is
`Assets/polyperfect/Poly Christmas/Meshes/People/SKM_Man_Killer_Halloween.fbx`.
The local copy under `Models/Creatures/AntjieSomers` supplies the mesh and
avatar for `Prefabs/Creatures/AntjieSomers/AntjieSomers.prefab`. It shares
the Poly Nature material `M_Universal_A` and texture `Universal_A_Alb.png`.

## City People FREE Samples — Denys Almaral

Version 1.2.0, Unity Asset Store package 260446. Yurei and Antjie Somers reuse the existing
`Animations/Creatures/Yokai/Yokai.controller` with `idle_m_1_200f.fbx`,
`locom_m_basicWalk_30f.fbx` and `locom_m_running_20f.fbx` from
`Animations/People`. The project also holds their reference rig,
`Tpose_lpMale_rig.FBX`. Source folder `Assets/DenysAlmaral/CityPeople/Animations`.

## Poly Nature — polyperfect

The generated park, brush tools and construction menu use 350 models from the shared Nature library. Unity placed the prefabs, meshes, palettes and terrain textures under `Assets/polyperfect/Poly Christmas` and the tree wind shader under `Assets/polyperfect/Poly Nature`. The [model inventory](Poly-Nature-Models.csv) lists every source prefab. Winter, snow, ice and holiday props are excluded.

| Source group | Models | Use |
| --- | ---: | --- |
| Trees | 100 | 89 standing variants across 15 species, roots, twigs, logs and stumps |
| Grass and flowers | 66 | Meadows, ferns, clover, reeds, blooms and floating plants |
| Bushes, mushrooms and cactuses | 45 | Shrubs, forage, moss, woodland and dry ground |
| Rocks | 19 | Obstacles, scattered stones and standing stones |
| Freshwater | 24 | Marshes, water lilies, hyacinths and cattails |
| Corals and seawater | 90 | Aquarium ground cover and selectable reef decorations |
| Hedges | 6 | Formal gardens and topiary |

Project copies are in `Assets/Mythologicum` under `Models`, `Prefabs`, `Materials`, `Textures` and `UI`, each in `Environment/PolyNature`. Meshes use ground-level pivots. The 49 menu images were rendered from those models, including `Rock_B` for the Rocks tool. Surface maps use Grass A, Dirt A, Rock and Sand albedos. The models use Universal A–D and Foliage A–D palettes. Living trees use Polyperfect Shader Leaves, Compute Tree Sway, Compute Leaf Sway, Position Hash and PolylithicShaderUtils. Wind is shader driven.

The Kelpie also uses seven models from this inventory. `Kelpie Wetland.asset`
combines `Moss_Simple_A`, `Seaweed_Sea_Beech_A`, `Seaweed_Small_A`,
`Seawater_Water_Grass_Long_A`, `Seawater_Water_Grass_Long_B`,
`Waterlily_Single_Mature_A` and `Waterlily_Single_Flower_Mature_A`.
The foliage uses the project's Universal A palette and follows the Thoroughbred
rig. The original plant prefabs remain available for landscaping.

See the [nature guide](Poly-Nature-Guide.md) for placement and generation settings.

## Low Poly Brick Houses — Broken Vector

Used in the generated city outside urban parks. The original Unity import is `Assets/BrokenVector/LowPolyBrickHouses`. Keep the purchase record with the release paperwork and verify the publisher's preferred credit wording before shipping.

| Source prefabs | Use |
| --- | --- |
| House_1 through House_7, Church | Street frontages and landmarks |
| Birchtree, Foliage_1 through Foliage_3 | Street trees, planting and hedges |
| Lamppost, Bench | Pavement furniture |
| Table, Chair, Parasol | Outdoor cafés |

The city uses Houses Colorscheme 2, 3 and 6 for architecture and the original Houses Colorscheme for furniture. TreesColorscheme supplies the birch leaves. FoliageColor and FoliageNormal sets 1–3 supply planting. GroundTilesColor and GroundTilesNormal sets 1 and 2 supply pavements and streets. Houses Colorscheme 4 and 5 are unused alternates.

The project copies live in `Assets/Mythologicum` under `Models`, `Prefabs`, `Materials` and `Textures`, each in `Environment/BrickCity`. Meshes were combined by material, centered at ground level and packaged as static prefabs with URP materials. No animation clips were required. The asset list for generation is `Resources/Terrain/BrickCity.asset`.
