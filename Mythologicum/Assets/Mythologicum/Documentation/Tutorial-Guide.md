# First park tutorial

Choose **New Game > Tutorial** from the main menu. The manager welcomes the new
park director, explains one task at a time and leaves the current objective in
the top-left corner. **Continue** dismisses a briefing so the player can work;
**Briefing** reopens it. Gameplay objectives advance after their actual condition
is met. The initial welcome and final briefing advance with Continue.

The training park uses the same fixed 32 by 32 tile map preset on every launch:
seed 1851, gentle flat terrain, sparse vegetation, no ponds, a city boundary and
30,000 in finite starting capital. Construction, wages, research, expeditions,
staff jobs and creature needs use the ordinary gameplay systems.

## First playable lesson sequence

The list below describes the full sequence. Lessons 5 through 12 form the
Chupacabra exercise. While that species is inactive, the tutorial goes from
the rest area to finances. Loading a save during the exercise resumes at the
next available lesson. Set a lesson's **Species** to its required creature
asset name to apply the same rule to future lessons.

1. Move, rotate and zoom the camera. Right-drag counts as movement and dragging
   the middle mouse button sideways counts as rotation. Vertical tilt is optional.
   Prompts use the player's current bindings.
2. Place the boundary park entrance and connect its public access tile.
3. Build and connect the research centre, then hire a researcher.
4. Research food services and visitor comfort; build an open kiosk and rest area.
5. Research spiked fences and close a roomy, climb-resistant enclosure.
6. Build a zookeeper station, hire a keeper and connect a staff gate.
7. Prepare trees, open ground, a filled water trough and a goat dispenser.
8. Build the boundary expedition centre and send a Survey to Central America.
9. Await a successful capture, then claim and deliver two Chupacabras.
10. Inspect a creature, assign its species study at the research centre and read
    its encyclopedia entry. Technology research and species study are explained
    separately.
11. Inspect a visitor and learn about interests, food, thirst, rest and pricing.
12. Rehearse sedation and relocation inside the secure enclosure. The manager
    explains warning letters, fence repairs, alarms, bunkers and retirement for
    a real breakout.
13. Review park management, income, expenses, prices and weather. The closing
    briefing explains save/load and how to provide reproducible bug reports.

The expedition uses normal success chances. Its briefing tells the player to
retry after failure. The emergency exercise keeps the fence intact and requires
an inside-enclosure relocation destination. Players can use **End tutorial**,
confirm the choice and continue playing their training park.

During the lesson, research categories and subjects outside the current task
are greyed out. Species study permits the assigned species. Expedition tasks
permit the assigned region and configured difficulty, with a configurable team
limit (one Survey team by default). These restrictions are checked before
spending money as well as in the menus. The correct research subject and map
location are selected automatically when opening their screens.

Tutorial employees are invulnerable and excluded from predator hunting. This
applies immediately to hires and to employees restored from a tutorial save.
Visitors and exhibit creatures retain their normal health rules. Ending or
completing the lesson restores ordinary staff protection and progression choices;
Free Play never receives tutorial protection. Existing researched keeper
deterrents retain their normal effect.

## Designer adjustments

Select `Assets/Mythologicum/Resources/Tutorial/FirstParkTutorial.asset` in the
Project window. It exposes:

- The fixed map settings and training starting funds.
- Expedition difficulty and maximum training teams.
- Manager portrait, BebasNeue font, text sizes and panel/control rectangles.
- Objective polling interval and camera movement/turn/zoom thresholds.
- Minimum enclosure area.
- The ordered steps, their stable IDs, localization IDs, completion conditions,
  building kinds, staff roles, technology IDs, regions, species and quantities.

Edit English briefing text in `Resources/Localization/localization.csv`; all new
entries use the `tutorial.` prefix. The other language columns are left blank and
use the existing English fallback. The manager portrait currently references the
existing `UI/Art/Silhouette.png`; replace its reference on the tutorial asset when
the manager artwork is ready. Restart the lesson to preview asset layout edits.
Existing scenes and artwork are unchanged.

Keep step IDs stable when rearranging the lesson: saves store these IDs. If a
saved current step has been removed, loading chooses the first remaining
uncompleted step. Keep instructions consistent with the chosen species, research
requirements and expedition rewards. Habitat checks use that species' actual
space and tree requirements in addition to the tutorial's enclosure minimum.

## Save and runtime boundaries

`TutorialSave` is optional park data, with an explicit `hasTutorial` presence
flag for Unity JSON compatibility. It preserves current/completed steps,
briefing state, camera baseline and relocation destination. Loading a normal
park leaves tutorial mode off. Finished or ended tutorials stay finished after
loading, with their guidance UI and update loop disabled. Training funds are
granted only when starting a new training park.

`TutorialController` owns lesson progression. `BuildModeController.Tutorial.cs`
is the single adapter for gameplay queries. `TutorialPresentation` owns the
objective box, silhouette and manager dialogue. It has no scroll views and
hides while management screens or Pause cover the game. Goal checks run at the
configured interval; there are no additional creature or visitor AI loops.

The native integration fixture is `Tests/UI/Unity/TutorialNativeChecks.cs`. Run
`TutorialNativeChecks.Start` in a disposable `LocalCache` Unity project. It checks
the actual menu and fixed map, construction/research/staffing/enclosure goals,
creature inspection/study, JSON save/load, restored keeper transport, confirmation
handling, readable messages and separation from new and loaded Free Play parks.
