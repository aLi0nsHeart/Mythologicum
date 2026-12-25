# Park operations guide

These tools help you run, inspect and balance a park. They use the existing
simulation and saved park data. No scene editing is required.

## Letters and safety alerts

Open **Mail** using the letter icon in the bottom toolbar. Its alert artwork stays
visible while unread letters remain. Opening the inbox leaves letters unread;
click an individual letter to read and delete it from the fixed **Unread** list,
or choose **Mark all read** to clear the list. The selected letter stays visible
until you close the inbox or select another. **View location** moves the camera
when a letter has a location. Old saved read letters are discarded on load.

Safety letters show **WARNING** or **CRITICAL** before their title. Alongside the
existing fence, expedition and research notices, the park now monitors:

- A creature leaving an area that previously contained it.
- A dangerous creature with an ordinary ground route to an entrance-connected
  visitor path.
- Injured visitors and visitor deaths.
- Goat feeders that stay empty.
- Staff members who stay blocked while trying to work.

Placing a creature outside a fence does not itself count as an escape. New
placements and transport receive a short grace period before public-path checks.
An unresolved problem sends one letter; recovery and a later recurrence can send
another after the cooldown. Loading a park establishes a fresh monitoring baseline
so existing conditions do not immediately flood the inbox.

Edit these thresholds, delays and individual alert switches in **Mythologicum >
Gameplay > Balancing Tools > Alerts**. The asset is
`Resources/Management/DefaultAlerts.asset`.

## Map overlays

Open **Park Management > Map overlays**, then choose a view. Park Management closes
so you can inspect the map. The temporary legend includes a **Hide** button.

| View | Colours and meaning |
| --- | --- |
| Path connections | Teal paths connect to the main entrance; red paths do not. |
| Enclosure space | Blue cells belong to a secured area; red cells belong to a breached area. |
| Staff access | Teal ground is reachable from open workplaces with hired staff; red ground is unreachable. |

The views follow actual path connections, enclosure detection and staff navigation,
including gates and terrain. An enclosure overlay describes the physical space; it
does not assign a creature to an enclosure.

Use **Balancing Tools > Overlays & history** to edit overlay colours, height above
ground, refresh interval and construction-history capacity. These settings live in
`Resources/Management/DefaultOperations.asset`.

## Named saves and autosaves

**Save game** in Pause opens the save browser. Enter a park name and choose
**Create new save** to add a manual slot. Select an existing manual save in the
left list and choose **Overwrite** at the bottom to replace it after confirmation.
Choose **New save** to clear that selection. Each replacement keeps the previous
version as that slot's backup.

**Load game** in Pause and **Load Game** in the main menu open the same browser.
Each row shows the name, save time, map dimensions and funds. Loading from inside a
park asks for confirmation because it replaces the current running park. When a
readable backup exists, **Load backup** loads that previous version. A damaged slot
does not hide the other saved parks. The earlier single `park-save.json` remains
available as a legacy save.

The selected park's details appear on the right, with its preview, save type,
funds, dimensions and population. New manual saves capture a small picture from
the unblurred paused park. Older saves and autosaves without a picture show a
labelled placeholder; pictures are optional and never required to load a park.
Only the selected preview is decoded. Autosaves do not add a camera capture or
image readback to the simulation.

**Delete** asks for confirmation before removing the selected slot, its recovery
backup and its preview files. Cancel or Escape dismisses the confirmation and
leaves the save intact. **Back** returns to the main menu or retained pause menu.
Only the save list scrolls; the selected details and actions remain fixed.

Select `Assets/Mythologicum/UI/Resources/ArtDecoSaveBrowser.asset`, or open
**Balancing Tools > Save browser**, to adjust the window. It shares the options
menu's control artwork and scrollbar, while its frame crops, positions, panel
sizes, rows, preview size, fonts, text colours and selection tint are independent.
Rectangles use X/Y measured from the reference layout's top-left corner. Source
crops use normalized bottom-left coordinates. Crops and nine-slice borders keep
the original purchased PNGs intact. Reopen the browser after editing its layout.

Autosaving is enabled by default. It rotates through **three separate autosave
slots every five minutes of active real play time**. Pausing and paused menus do
not advance the timer; choosing 2x or 3x simulation speed does not shorten it.
Autosaving briefly displays its result in the HUD. Manual saves keep their own
slots.

Adjust **Balancing Tools > Autosaves**, or select
`Resources/Saving/DefaultSaveSettings.asset`. Controls include the enable switch,
interval, number of rotating slots, failure retry delay and HUD message duration.
Saves use Unity's persistent data directory, separate from project assets.

## Play speed, shortcuts and interface scale

The small controls near the bottom centre pause or resume the simulation and
select its three speeds. The standard bindings are:

| Action | Default key |
| --- | --- |
| Pause or resume simulation | Tap Space |
| Show moods and activities | Hold Space |
| Normal / double / triple speed | 1 / 2 / 3 |
| Pause menu | Escape |
| Pan | W, A, S, D, arrow keys or right-drag |
| Pan while keeping a construction tool | Shift + middle-drag |
| Turn | Q / E or middle-drag sideways |
| Steeper / flatter view | Page Up / Page Down or middle-drag up / down |
| Reset tilt | Home |
| Zoom | Mouse wheel, or Shift + wheel with a terrain brush active |
| Resize terrain brush | Mouse wheel while painting or sculpting |
| Buildings / paths / fences / creatures | B / P / F / C |
| Enclosures / terrain / demolish | H / T / X |
| Staff gate / rotate building | G / R |
| Undo construction | Ctrl+Z |

Hold **Space** for 0.2 seconds to see what the creatures, visitors and staff
on screen are doing. Release to hide the bubbles. This works at any speed,
including while paused. Rebinding the simulation pause key moves both gestures.
The timing is adjustable under **Overview Hold Seconds** on
`Resources/Interface/DefaultPlayControls.asset`.

The portraits come from the [creature preview cache](CreatureProfiles.md).
Goats and schools of fish are excluded. People use the same icons as the HUD.
When space runs out, point at a small mood face to give that actor priority
for a full bubble. You can still select actors through the overlay.

The faces reflect creature happiness and agitation, visitor satisfaction and
immediate danger. Staff have no happiness score, so their expression reflects
fear and blocked tasks. The text uses the same activities as the inspection
panels. None of these indicators changes the simulation.

Camera movement and interface interaction remain responsive when the simulation
is paused. Escape first closes an open menu or cancels the active tool.

Start a drag over the park. Hold down the scroll wheel for a middle-drag.
You can turn and tilt together by dragging diagonally. Release to stop.
Pressing the right button still cancels the current construction tool immediately.
Hold Shift before pressing the middle button to pan without losing that tool.

Tilt ranges from 15° above the horizon to an almost overhead 80°. Home restores
the starting angle (35.264° in GameScene) and keeps the heading and zoom.
Each park saves its angle. Older saves open at the starting angle.
For gentler controls, lower **Camera movement** for panning and **Camera
rotation** for turning and tilting in Options. Both affect mouse and keyboard.

Open **Settings > Keyboard shortcuts** to change an action's primary key. Click
its binding, press the new key, and read the result in the capture window. Duplicate
bindings are refused. Escape cancels capture and remains available for closing
menus. Arrow keys remain alternate camera controls. **Reset defaults** restores
the standard settings and shortcuts.

Saved shortcuts are validated together on startup. Invalid values and duplicate
bindings are repaired, preserving valid explicit custom choices. This prevents
two rotation actions assigned to the same key from cancelling each other.
Camera headings are kept within one revolution, including when restoring older
parks, so accumulated rotation cannot lose precision.

For machine-specific rotation failures, the first four rotation/Q/E press events
per gameplay camera write `[CameraInput]` lines to `Player.log`. These record the
keyboard layout, resolved bindings, pressed states, input blocking, rotation
speed/sensitivity, frame time and heading change. They omit text-field contents
and do not log every frame. On Windows the log is normally at
`%USERPROFILE%/AppData/LocalLow/DefaultCompany/Mythologicum/Player.log`.

The **UI scale** slider in Settings changes the whole interface. Font, colour,
artwork and authored layout controls remain in the [UI designer guide](UI-Designer-Guide.md).
Settings persist on this computer through Unity's PlayerPrefs.

Design defaults for the three speed values, player UI-scale range and speed-dock
geometry are in **Balancing Tools > Play controls**, using
`Resources/Interface/DefaultPlayControls.asset`.

## Demolition and staff gates

Press **X** and hover over construction to see the refund. Click or drag to
remove it. Demolition returns **50% of the price paid** by default. Change
**Economy > Demolition Refund Percent** in `Resources/Management/DefaultParkBalance.asset`
to tune it. The finance report records the proceeds as other income.
Free scenery, creature-built shelters and unlimited-funds purchases have no resale value.

Each path tile or fence segment has its own price. A tunnel or highwalk sells
as one structure. Replacing a path or fence updates its price. Drawing over
an unchanged stretch costs nothing and preserves its original price.

Removing a staff gate refunds the gate alone. The fence keeps its material,
health and containment. Release and click again to remove the fence. Drawing a
different fence across a staff gate replaces the segment at its regular price.
The gate stays in place and takes on the new fence's material and protections.

Saved parks retain purchase prices. Older parks use current prices on first load.
Legacy parks with unlimited funds and legacy food plants that could have grown
naturally receive no backdated purchase value.

## Construction Undo

Click **Undo construction** or press **Ctrl+Z** to undo the most recent recorded
construction action. A path or fence route counts as one action; a continuous
terrain-brush stroke also counts as one. Building placement, gates and habitat
objects participate in the same history. Paid construction returns its original
purchase expense when successfully undone.

Undo checks the current park first. It refuses an action if a creature or person
is using the affected ground, a fence changed or took damage, a building gained
personnel, customers, animals or research, or restoring terrain would disturb a
foundation or make an existing path too steep. The button's hover text explains
the current reason. Clear the problem and try again when appropriate.

Undo changes construction only. Creature activity, staff jobs and ongoing park
expenses continue. **Demolition clears construction history**, and loading a save
starts a fresh history. History is limited to 20 actions by default and is not
stored in save files. There is no Redo control.

## Validate balancing data

Open **Mythologicum > Gameplay > Validate gameplay data**, or use the validation
button in Balancing Tools. It checks the current assets without changing them.
Click a result to select its source asset in the Project window.

Checks include missing references, invalid numeric values, species and progression
identities, building footprints and entrances, incompatible sleep requirements,
missing research prerequisites and prerequisite cycles. An unused future region
without species produces a warning so you can distinguish unfinished content
from data that prevents the current game from working.

Run validation after adding content or changing several related settings. Then
test the behaviour in Play mode: a valid configuration can still need balancing.
The [gameplay balancing guide](Gameplay-Balancing-Guide.md) explains the individual
settings categories.

## Repeatable performance measurements

Stop Play mode, then open **Mythologicum > Gameplay > Run large park benchmark**.
Save any untitled scenes first; the benchmark leaves your open scenes unchanged.
Choose a seed, map size, warm-up ticks, measured ticks and three population sizes.
Click **Run benchmark**. **Cancel benchmark** stops it and removes its temporary
objects. The benchmark creates a temporary additive scene and cleans it up when
finished; it does not replace the authored park scenes or their assets.

The defaults use 51, 142 and 274 total actors across creatures, visitors and staff.
The report records each subsystem's mean, median, 95th percentile and maximum CPU
tick time, together with the hardware, Unity version and actual populations.
Results are JSON and CSV files in `LocalCache/Performance` inside the project;
`LatestBenchmark.txt` points to the newest report. These generated files are local
working data.

The fixture uses connected paths, flat ground and placeholder actors. It exercises
movement, perception, navigation and staff work with stable populations. Rendering,
the interface, imported artwork, combat effects and large construction changes
are outside this measurement. Use it to compare simulation changes under the same
conditions; inspect a representative playable park separately for frame rate and
visual performance.

## A short Unity test session

1. Start Play mode, create a park and place the entrance plus a short path. Open
   each map overlay, inspect its legend, then hide it.
2. Add another short path route and press Ctrl+Z. Confirm that the route disappears
   while the earlier entrance and paths remain.
3. Select 2x speed, pause with Space, resume, then open and close Pause. The selected
   running speed should return. Change UI scale and one shortcut in Settings,
   test the new key, then restore your preferred settings.
4. Save to a new named slot, make a visible construction change, and load that
   slot after confirming. Check that the saved construction returns. Overwrite the
   slot once to make its previous version available through **Load backup**.
5. For a quick autosave test, stop Play mode, temporarily reduce the autosave
   interval in Balancing Tools, save the asset, and start a new session. Leave the
   park running until its HUD message appears, then inspect Load game for the
   autosave. Restore the desired interval afterwards.
6. When a safety or operations letter arrives during normal play, open Mail and
   confirm it remains unread until clicked or marked read. Click a located letter
   to inspect the affected area.

Stop Play mode before running the data validator or benchmark for your next
balancing comparison.

## Building inspection appearance

Building popups share the Art Deco frame, burgundy control rows, central building
emblem and operating-profit footer. Personnel and study selectors, amenity choices,
price arrows, expedition holding and developer report pages retain their existing
behaviour. Close dismisses the selection and releases camera following. Reports
remain restricted to Editor Developer Mode; no scrolling text fields are added.

Select `Assets/Mythologicum/UI/Resources/ArtDecoBuildingPopup.asset`, or open
**Balancing Tools > Building popups**, to adjust artwork, colours, reference size,
header/content/profit positions, opaque pattern crop, status badge, BebasNeue font, title/profit sizes
and text scale. Rectangles use top-left coordinates in the popup's logical layout.
The popup scales uniformly to fit the screen. Restart Play mode after changing
its constructed layout or artwork.

Building emblems retain the existing golden UI theme icons. The badge beneath
the emblem shows the actual Open/Closed path-connection state; water troughs
show Ready/Empty. Burgundy artwork uses an opaque source crop and a concentric
mask overlapping the gold trim. Value surfaces remain transparent so they do
not paint over the shared row border.

## Creature, visitor and staff inspection appearance

Creature inspection uses a tall Art Deco frame, blue species title plaque, paired
golden birds, burgundy Info box and four stacked actions. Normal play shows only
origin, species and current activity. Staff availability and sedation still
determine which actions are enabled. Developer Mode exposes the optional
Developer button; its detailed reports use explicit pages without scrolling.

Visitors and staff use that same frame, title plaque, bird niche, typography and
button styling. Visitors have one larger Info card for their type, interests,
activity, satisfaction and current intent. Staff have an Info card for their
role, actual task/status and workplace, plus an Actions card with **Go to
workplace**. Diagnostics remain behind Editor-only Developer Mode. The shared
asset's **People inspection sections** rectangles size these cards separately;
changing their layout does not change the creature's four-action layout.

Select `Assets/Mythologicum/UI/Resources/ArtDecoCreaturePopup.asset`, or open
**Balancing Tools > Creature popups**, to adjust artwork, source crops, colours,
font, font sizes, section rectangles, frame width, screen margins and maximum
scale. BebasNeue is the default, with the existing localization font fallbacks.
Rectangles use top-left coordinates in a 450 by 900 reference layout; the
content rectangle scales the existing 350 by 520 controls as a group. Restart
Play mode after changing artwork or constructed layout. The panel fits the
screen uniformly and the selection camera keeps the creature visible beside it.

## Game HUD appearance

The Art Deco HUD shows stars, funds, the four visitor types, zookeepers,
mercenaries and living animals in its top bar. Visitor and staff actors are
excluded from the animal counter. Dead actors are excluded from all counts;
feeding goats count as animals. Hover the visitor counter for the total, including
legacy guests from older saves. Population counts are sampled together every
quarter second in real time; money and stars follow the existing simulation.

The pause-bars icon at the upper right opens the pause menu. Visitor counters
form a compact group with larger gaps to money and staff. The left box permanently
holds the eight construction categories. Its four side tabs open management,
encyclopedia, research and expeditions; mail sits above the box and retains its
unread icon and red badge. Developer creature placement has a separate button
above the categories, visible only in Developer Mode.

A category opens its item catalogue in the bottom centre. Clicking the same
category, its X button, Escape, or choosing an item closes that catalogue.
Placement then stays active until right-click as before. Large catalogues use
explicit pages; construction unlocks and placement rules are unchanged.

The right sidebar stays accessible while its larger panel is tucked off-screen.
Click Speed or Map Overlays to slide it in, and click the selected tab or press
Escape to slide it out. Animations use real time and work while simulation is
paused. Closing the panel preserves an active overlay; Off switches it off.
The extra Hide popup is removed. Undo remains an immediate sidebar action.
Opening construction or management closes the right panel. Keyboard speed and
undo controls remain available. Inspection and management panels appear above
the HUD.

Select `Assets/Mythologicum/UI/Resources/ArtDecoGameHud.asset`, or open
**Balancing Tools > Game HUD**, to change PictoIcon assignments, frame artwork,
BebasNeue font, type sizes, colours, offsets, maximum scale and count refresh
interval, visitor-group spacing, construction cell size, slide duration and
tooltip typography. Hover text uses a burgundy fill and gold outline with
BebasNeue and localization font fallbacks. Changes to constructed artwork and geometry require restarting Play
mode. Existing corner art is cropped to its alpha bounds and retains its aspect
ratio. Header metrics and both docks fit smaller screens independently.

## Shared database windows

Park Management, Encyclopedia, Research and Letters share
`Assets/Mythologicum/UI/Resources/ArtDecoDatabase.asset` (also available from
**Balancing Tools > Database screens**). It controls the native gold frame,
burgundy quilted header, bird bookends, banner image, navigation/content
rectangles, colours, BebasNeue typography and proportional screen fitting.
Frame halves use sliced artwork so the corners and gold trim retain their
shape. Restart Play mode after editing constructed layout or artwork.

The left catalogue can scroll and its groups expand/collapse. Articles, reports,
research descriptions and letter bodies scroll vertically when they exceed their
viewport. Both columns use the same Options scrollbar artwork, draggable thumb
and arrow controls, and hide their scrollbars when their content fits.
**Frame alignment** in the shared asset exposes the title's optical offset,
ornament width/overlap and footer height/overlap. The ornaments keep their native
aspect and meet the footer directly. Live
updates preserve the reading position; selecting a different entry starts at the
top. The inverted gold footer has one centered Exit action using the same artwork
as Reset defaults in Options. Exit closes the current window.
Management keeps Statistics, Finances, Prices & Budget and Star Rating. Its
redundant map overlay, expedition and research shortcuts have been removed;
those actions stay on the HUD. Long lists of editable building prices use
one scrolling list, preserving finite-price validation and the actual building
price setter.

The Encyclopedia uses the existing research-gated species descriptions. Opening
an entry does not grant knowledge. Research keeps the actual centre selection,
staffing/path requirements, costs, prerequisites, progress and unlocks. Its
expanded category lists show an individual icon beside each technology. Assign
future technology icons in `Assets/Mythologicum/UI/Resources/ResearchPresentation.asset`;
every existing technology has a distinct PictoIcon sprite there. Technology IDs
and progression save identities are unchanged.

Letters have one fixed Unread category. Selecting a letter removes it from
the saved inbox and keeps a copy visible in the reader. Mark all read clears
the remaining entries. Viewing a message leaves the camera in place; its
location action performs that explicitly when available.
Letters block construction shortcuts while open, like the other database
windows. Long message bodies retain all text in the scrolling reader.

Building information blurs the live park with two Gaussian passes on the camera's
existing colour buffer. Moving visitors and creatures remain visible every frame;
there are no extra world renders, frozen snapshots or periodic capture stutters.
The HUD and inspector stay sharp and responsive. Blur Radius, Backdrop Darkening
and Maximum Backdrop Height (720 by default) on ArtDecoBuildingPopup.asset control
the effect. The temporary renderer feature is removed when the scene ends and
never saved into renderer assets. Both URP Render Graph and compatibility mode
are supported. Simulation speed and building controls are unchanged.

Database windows retain their existing interval-based park/HUD captures. Adjust
their Blur Radius, Backdrop Darkening and Backdrop Refresh Seconds on
ArtDecoDatabase.asset. Reopen the game after changing constructed UI settings.

## Expedition world map appearance

`Assets/Mythologicum/UI/Resources/ArtDecoExpeditions.asset` controls the new
expedition window. Its full world-map image, 23 flag-icon pins, selected-region
plaque, team strip, permit purchases, difficulty and assigned-team selectors,
mission briefing, Send action and progress rail are presented together without
scrolling. Busy teams are greyed out. The same location can have only one new
mission; selecting another marker shows that region's independent progress.
The park and HUD blur behind the panel while simulation speed remains unchanged.
BebasNeue is the default, with the existing localization fallback system.
See World-Regions-Guide.md for artwork anchors, flush image fitting and Antarctica.

## Small panels and confirmations

Visitor, staff, enclosure and terrain panels now use the shared Art Deco utility
frame. Their information, actions, terrain brush settings and developer pages
are unchanged. Construction hints and autosave feedback use matching native
button artwork, and remaining theme defaults use BebasNeue. Explicit text-style,
per-label font overrides and localization fallbacks remain available.

Quit, return-to-menu, overwrite, load and delete confirmations share one compact
Art Deco layout. Cancel has initial keyboard focus; confirming executes the
pending action once. Escape keeps its existing cancel-first behavior. Save
browser confirmations still disable and restore the underlying actions.

Adjust `Assets/Mythologicum/UI/Resources/ArtDecoUtilityPanels.asset` through
**Mythologicum > Gameplay > Balancing Tools > Utility panels & confirmations**.
It contains artwork, colours, frame proportions, safe content insets and the
standard confirmation size. Reopen Play mode after changing constructed panels.

The persistent unsecured-enclosure message above the park has been removed.
Fence opening still creates its unread letter, and a selected enclosure still
shows its actual containment status. Autosave messages appear at the bottom
centre, clear of the HUD's corner docks.
