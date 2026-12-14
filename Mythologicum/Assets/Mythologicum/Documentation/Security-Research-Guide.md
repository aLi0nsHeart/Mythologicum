# Security research and evacuation

Four projects are available in the Staff research category. Each uses the existing
research-centre workflow, costs money and requires researcher work.

- **Shotgunners:** headquarters gain a Unit Type selector. Choose Rifleman or
  Shotgunner before hiring with the Personnel control. They share the workplace's
  capacity. Shotgunners have shorter range, a stronger single shot, slower firing
  and higher hiring/salary costs. Mobile groups combine each employee's strength.
- **Watchtowers:** unlock a path-connected security tower. Its first sniper is
  stationed automatically when the tower opens. Initial hiring is included in
  construction, while salary is charged normally. The sniper stays on the
  platform and attacks exposed creatures or retirement targets within sight and
  range. It never joins mobile patrol groups. Dismissed or lost snipers can be
  replaced through the tower's Personnel control.
- **Bunkers & park alarm:** unlock visitor bunkers and the alarm under
  **Park Management > Park safety**. Visitors leave attractions, then run towards
  the shortest reachable route to an open exit or bunker with capacity. Bunker
  places are reserved while visitors approach. Admissions stop during an alarm.
  Sheltered visitors are hidden from predators and remain safe until the
  all-clear. Disconnection prevents new arrivals but keeps existing occupants
  sheltered. Demolition releases occupants so they can seek another exit or
  shelter. Visitors without a route report that they
  are stranded. The all-clear releases occupants at the public door.
- **Predator deterrent:** all existing and future zookeepers cease to be selected
  as prey by carnivorous creatures. Active predation claims are cancelled when
  protection is applied. Other staff and visitors remain huntable. Gates,
  swimming research and physical care access are still required. This is target
  protection, not general damage immunity.

The former Visitor Attractions base project is hidden and no attraction requires
it. Other dependencies, such as aquariums or viewing towers, remain. Its ID is
retained for older saved research and projects.

## Designer settings

- `Resources/Progression/DefaultProgression.asset`: project costs, work, prerequisites,
  building unlocks and security effect flags.
- `Resources/Staff/DefaultStaff.asset`: specialist range, damage, shot interval,
  strength, hiring/salary multipliers and watchtower platform offset. Existing
  riflemen continue to use the Mercenaries fields.
- `Resources/Buildings/DefaultBuildings.asset`: watchtower and bunker footprints,
  heights, construction/upkeep costs, employee salaries, garrison capacity and
  bunker capacity. Watchtowers default to one guard.
- `UI/Resources/ResearchPresentation.asset`: research category and icon assignments.
  Construction and inspection panels reuse those same research icons.
- `Resources/Localization/localization.csv`: English security text and handbook
  sections. Other language columns remain available for the designer.

Mercenary types, the tower's initial-garrison state, active alarm and occupied
bunkers survive save/load. Older saves default to riflemen and no active alarm.
Specialist salaries feed both the building's operating ledger and the park-wide
salary totals. Terrain, scenes and imported artwork are not replaced.

## Quick check in Unity

1. Enter Play mode with a research centre, researchers and the usual path access.
   Complete the four projects in the Staff research category.
2. Select mercenary headquarters, change Unit Type to Shotgunner and hire with
   Personnel `+`. Check the employee's role and the workplace headcount.
3. Place a watchtower and connect its door to the park paths. Its sniper appears
   on the platform. An exposed creature or a retirement order within sight and
   range gives it a target.
4. Place and connect a visitor bunker. Open Park Management, select Park safety
   and activate the alarm. Guests run to an available bunker or the exit. Give
   the all-clear to resume admissions and release sheltered visitors.
5. Let a zookeeper enter a carnivore enclosure through a staff gate. After
   deterrent research, hungry predators should continue seeking other food
   without hunting that keeper. Save and reload during an alarm to check the
   sheltered visitors and employed specialists.
