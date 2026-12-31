# Aquarium feeding and keeper swimming

## Playing

1. Research **Aquariums**, then close a tank using aquarium fences. It receives real water; swamp stays a ground biome.
2. Under **Enclosures**, place a **Fish dispenser** in the tank. Rotate it if needed: its release/access tile must also be in water.
3. Add a **staff gate** to the aquarium boundary. A ladder appears on the water side once the pool exists. Provide reachable ground between the keeper station and the gate.
4. Research **Keeper swimming training** in the Staff research category and hire a zookeeper. Trained keepers use the ladder, swim to empty feeders and deliver supplies. Mercenaries and researchers retain their normal ground movement.
5. In Developer Mode, select **School of fish** and use **R** (Rotate Building) to cycle the four models before placing a school in deep water.
6. Look for **Isonade** on dangerous expeditions to East Asia. Keep one per tank with at least 300 m² of reachable water. Stock the dispenser before introducing it. It can hunt swimming keepers as well as fish schools.

Illhveli is a basic Nordic whale with a procedural placeholder body. It hunts fish schools and sleeps in water. It cannot be placed on land, travel onto land or use swamp as its aquatic habitat. It currently prefers 400 square metres of space and 300 square metres of reachable water, and is solitary. Its diet also permits accessible goats and people, but it never leaves water to pursue them.

Each school contains seven fish of the same kind and uses **one creature agent and one skinned mesh renderer**. The dispenser and feeding platform pick one of four models at random per school. The profile portrait matches the school. The encyclopedia and research centre share a single species entry.

One successful feeder release consumes one supply unit. The feeder pauses at four living schools of its own and resumes as those schools are eaten. It never consumes stock for failed or capped releases. Initial capacity is six schools, release interval is 35 simulation seconds, and a keeper delivery costs 15.

Keeper swimming also supplies hands-on access to aquatic patients and relocation jobs. Fully aquatic creatures can be moved through connected water; carrying one across dry land is not supported. Ordinary gates remain barriers to creatures, and a keeper can enter or leave a tank only through an intact aquarium staff gate. Removing or breaking the gate removes its ladder and access. Avoid trapping staff in a tank without a usable exit.

## Designer settings

- `Resources/Creatures/Isonade.asset` uses the Predator tag. Keep the Fish tag for feeder prey. The paired swimming blend shapes run at `swimCycleRate` radians per simulation second. Isonade uses 4.5 and schools use the default 10.

- `Resources/Creatures/Illhveli.asset`: whale health, damage, threat, needs, space, herd, swim speed, appearance, water-only restriction and aquatic shelter.
- `Resources/Creatures/FishSchool.asset` controls prey health, fear, movement and visuals. Its Fish tag marks it as domestic feeder prey, outside expedition rewards. The primary model is variant 0 and is used by older saves. Keep **Additional Visuals** in order when adding new variants. The swim cycle uses the paired SwimSin and SwimCos blend shapes.
- `Resources/Buildings/DefaultBuildings.asset`, **FishDispenser**: price, upkeep, stock, interval, release radius, living-school cap and the released profile. `Requires Water` preserves the pool floor and places the building at the water surface.
- `Resources/Progression/DefaultProgression.asset`: aquarium building unlock, swimming research price/work/prerequisites and the `Keepers Can Swim` capability. Existing region IDs and migration schema remain unchanged.
- `Resources/Staff/DefaultStaff.asset`: swim speed, ladder travel speed, swimming body offset and shared feeder restock time/threshold.
- `Resources/Enclosures/DefaultSpecialEnclosures.asset`: ladder width, rung spacing, inset and handrail height.
- `UI/Resources/ConstructionIcons.asset` and `ResearchPresentation.asset`: feeder and staff research icons.

Feeder stock, school dispenser ownership, whale needs, completed swimming research and swimming keeper positions use the normal park save system. New saves do not need a separate feeding save format. A save taken during ladder travel resumes the keeper at its last completed tile.

## Validation

`Tests/Creatures/Unity/CreatureAvailabilityValidation.cs` checks Isonade's East Asia expedition and encyclopedia entry, model dependencies, dry-land rejection, separate swimming rates for predator and prey, tail strike and feeding on a live school.

`Tests/Creatures/AquariumFeedingChecks.cs` checks placement, stock, water-only navigation, swamp distinction and research-gated staff access. `Tests/Creatures/Unity/AquariumFeedingNativeChecks.cs` checks imported resources, actual ladder geometry, keeper traversal/restocking, school spawning and whale hunting in Unity Play mode. `NorthAmericanExpansionValidation` also round-trips the feeder, school, whale and swimming keeper through disk and scene loading, in the disposable validation project.
