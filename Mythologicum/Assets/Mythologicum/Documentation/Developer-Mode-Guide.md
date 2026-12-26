# Developer Mode

In Unity, enter Play mode, open the in-game Pause menu and choose
**Developer Mode: Off**. The button changes to **On** and infinite funds are
enabled. Choose it again to disable both. The game stays paused until Resume.

Developer Mode starts off for every Play session, including when domain reload
is disabled. Within that session it survives scene changes and loading another
park. It is never enabled by a saved-game flag. Standalone builds, including
Development Builds, have no Developer Mode button and cannot activate the mode.
The old infinite-funds control has been removed from Park Management.

Turning the mode on or off does not grant, reset or remove existing money.
Infinite funds use the existing economy behavior: purchases and running costs
are recorded, but the bank balance does not change. Turning the mode off resumes
ordinary cash accounting. Legacy saved `unlimited` flags remain readable for
compatibility, but loading a park follows the current Editor session's mode.

## Testing unfinished creatures

After placing a park entrance, enable Developer Mode and open **Creatures**.
The developer menu uses **Manually Placeable** independently of **Active**.
All 28 current creatures, including School of Fish, support manual testing.
For species with multiple models, press **R** (Rotate Building) to cycle the
preview. The selected model stays selected for repeated placement. Fish
schools require deep water in an aquarium.
Habitat and spacing rules still apply. The Research Centre, encyclopedia,
expeditions and holding lists show only active species, even in Developer Mode.
Leaving Developer Mode takes inactive animals off the map. Saves retain their
data, stored specimens and research progress. Current jobs and study assignments
are cleared. Enabling Developer Mode again restores animals if their old cells
are usable. To release a species for normal play, check **Active** on its
asset and reload the park.

## Adding developer tools

`DeveloperMode.Available` identifies Editor availability.
`DeveloperMode.Enabled` is the shared visibility/behavior flag.
`DeveloperMode.SetEnabled(bool)` and `Toggle()` change the mode;
`DeveloperMode.Changed` notifies active controllers when it changes.

Use the shared state for future debug panels and unsubscribe event handlers
when their controller is destroyed. Keep the subscribing controller active
when its panel is hidden. Editor-only controls can additionally use
`#if UNITY_EDITOR`, as the pause button does, so they are not created in builds.
Developer tools should follow the UI's no-scrolling-text rule: split longer
information into tabs or pages.

Building inspection follows this rule: ordinary play shows amenity choices,
charge arrows and current profit per minute. Enable the mode, then choose
**Developer** on a building panel for lifetime accounts, upkeep, salaries,
staff activity, attraction diagnostics and care notes. Reports use previous/next
pages. **Back** returns to the normal controls; disabling the mode hides the
report and its button immediately.

Creature inspection uses the same **Developer / Back** control. Ordinary play
shows origin, species, activity and actions. Developer pages retain health,
damage/threat, needs, happiness, agitation, local habitat, shelter, escape and
research diagnostics. Disabling the mode hides these immediately. Ground
percentages and enclosure-wide space are ordinary enclosure information under
its **Overview** and **Ground & water** tabs.

Visitor and employee inspection also use **Developer / Back** in their vertical
panels. Ordinary visitors show identity, interests, current intent and
satisfaction; health and need values, patience, visit timers and attraction
diagnostics stay in Developer pages. Ordinary staff show role, actual work task,
job status, workplace and a workplace navigation action; target, vitals and job
timers stay in Developer pages. Neither inspector creates a scrolling field.

The full **Creatures (C)** construction catalogue is also a developer tool.
Ordinary play claims acquired specimens through an expedition centre and uses
temporary couriers to deliver them. Enabling Developer Mode restores direct
placement of every catalogue species for testing, with unlimited specimens
and no population cap for these placements. This neither requires nor consumes
expedition stock. A park entrance, suitable habitat, clear ground and normal
spacing are still required. Visitors, feeders and expedition claims keep their
normal population limit. Placed test creatures save normally. Turning the mode
off closes an open debug creature flyout and cancels direct placement.

No scene or art changes are required; the pause menu is constructed at runtime.

## Validation, 2026-11-28

Run `Tests/UI/RunDeveloperModeChecks.ps1` from the project root. The Editor
probe passed 8 checks, the player probe passed 6 exclusion checks, and the
complete player runtime compiled without Editor symbols or UnityEditor
references. The compile log is
`LocalCache/DeveloperModeValidation/CompileProbes.log`.

`DeveloperModeIntegrationValidation.Start` passed 93 Play-mode checks in the
ignored `LocalCache/SaveValidation` project. These cover the actual pause
button, localized state, seven non-overlapping actions without scrolling,
infinite funds, normal spending after disabling, and two real disk/scene load
round trips. Legacy saved cheat flags did not enable Developer Mode. The
result is `LocalCache/SaveValidation/DeveloperModeIntegrationValidationResults.txt`.
Run this fixture only in the disposable copy, never the designer's working
project.

The existing `SteampunkUIIntegrationValidation.Start` run also passed 5,193
checks with 63 GPU captures. The pause-menu capture was reviewed to confirm
that the new toggle fits inside the frame without overlapping other actions.
