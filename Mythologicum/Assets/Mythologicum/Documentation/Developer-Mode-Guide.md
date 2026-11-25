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
