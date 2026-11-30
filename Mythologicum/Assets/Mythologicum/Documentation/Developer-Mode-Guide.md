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
