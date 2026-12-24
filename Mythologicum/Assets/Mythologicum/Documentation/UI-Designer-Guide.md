# UI designer guide

Use **Mythologicum > UI > Designer Tools** in Unity's top menu. This window links
to the active appearance and layout assets and lets you save exceptions for a
selected UI control. No C# changes are needed for these adjustments.

## Where to change things

| What you want to change | Where |
| --- | --- |
| Fonts, general text size, headings, button captions | **Select Active Theme > Typography** |
| Text colours, disabled/warning colours, backgrounds, opacity, stars | **Theme > Colours** |
| Panel artwork, buttons, input fields, sliders and scrollbars | **Theme > Artwork** |
| Icon artwork, icon colour/spacing and the cursor | **Theme > Icons** |
| The appearance of one particular label | **Designer Tools**, or **Theme > Overrides** |
| Panel widths, screen positions, anchors, margins and frame safe areas | **Select Layout Settings > Panels** |
| Bottom dock positions/sizes, money/stars, construction flyout rows and gaps | **Layout > HUD & menus** |
| Current Art Deco HUD, attached action sidebar, top-bar decorations and Pause tab | **UI/Resources/ArtDecoGameHud.asset** |
| Construction category, terrain, enclosure, decoration and basic-building icons | **UI/Resources/ConstructionIcons.asset** |
| Scroll speed, scrollbar width, hover delay and tooltip dimensions | **Layout > Scroll & hover** |
| The position or size of one particular control | **Designer Tools**, or **Layout > Individual controls** |
| Which theme the game uses | **Layout > Active Theme** |
| Amenity menu/programme options, their costs/effects/icons and price-arrow increments | **UI/Resources/AmenityCustomization.asset** |
| Main-menu artwork, font, action positions, colours and background animation | **UI/Resources/ArtDecoMainMenu.asset** |
| Pause action positions, font sizes, game blur and darkening | **UI/Resources/ArtDecoPauseMenu.asset** |
| Options frame/header, scrolling list, footer actions, fonts, colours and gold controls | **UI/Resources/ArtDecoOptions.asset** |
| Creature, staff and visitor portrait spacing, fact headings/values, divider thickness and red-card opacity | **UI/Resources/ArtDecoCreaturePopup.asset** |
| Enclosure cards, occupant icons/count refresh interval, text sizes and biome-bar colours | **UI/Resources/ArtDecoEnclosurePopup.asset** (Frame links the shared building popup style) |

The default assets are:

- `Assets/Mythologicum/UI/Resources/SteampunkTheme.asset`
- `Assets/Mythologicum/UI/Resources/ExhibitionLayout.asset`

**Select Active Theme** follows the Active Theme reference, so it also works if
you have switched to a duplicate theme. The existing theme's saved fonts, colours
and artwork are preserved.

## Main-menu background images

Add images to `Assets/Mythologicum/UI/MainMenuBackgrounds` in the Project window.
Unity automatically updates the background catalogue after importing, moving or
deleting images, including images in subfolders. The same catalogue is refreshed
before a player build, so new backgrounds also appear in the released game.
No scene references or manual list entries are needed. Keep this folder's name
and location; edit its images rather than the generated
`UI/Resources/MainMenuBackgroundCatalog.asset` list.

Open `Assets/Mythologicum/UI/Resources/ArtDecoMainMenu.asset` to adjust the main
menu independently of the in-game theme. **Frame** selects the gold artwork;
**Text** controls its font and normal, highlighted, pressed and disabled colours.
**Actions** controls each caption's localization ID, position, size and font size.
Coordinates use the top left of the **1920 x 1080 reference layout**. The layout
scales uniformly to fit other resolutions; the source artwork stays in proportion.
Continue loads the newest usable save, while Load Game opens the save browser.
**Game title** controls the localized name, its rectangle, font override and size.
**Menu placement beneath the title** moves and scales the artwork and all its
controls together; the game title stays in place. Negative panel-offset Y moves
the panel down. **New-game modes** defines the mode heading and option positions.
New Game shows The Grand Exhibition, Free Play and Tutorial in the same frame.
Only Free Play is currently available and opens map setup. Story and Tutorial
are greyed out. Back or Escape returns to the main actions; cancelling
map setup returns to mode selection.

Under **Background slideshow**, adjust how long images remain visible, crossfade
time, blur, drift speed, pan, zoom and darkening. Motion runs independently of
simulation speed. Added images appear the next time the menu is created; restart
Play mode to preview a changed folder. Existing images are never resized or
rewritten by this system. Save the settings asset to keep your adjustments.
Blur uses a cached, two-pass Gaussian convolution at display resolution, with
bilinear filtering. It is regenerated on an image, resolution or blur-strength
change; panning does not run the convolution every frame. Game modal backgrounds
share the same Gaussian filter and re-blur only when their capture changes.

## Pause menu

`Assets/Mythologicum/UI/Resources/ArtDecoPauseMenu.asset` shares the main menu's
gold frame, font and colours through **Appearance**. Change its **Actions** to
adjust pause-specific positions, sizes and captions. The Developer Mode action
is created only in the Unity Editor; player builds have the six ordinary actions.

**Blur Radius Pixels**, **Darken** and **Max Capture Height** control the paused
park background. Opening Pause captures the world once on the GPU, without the
HUD. It stays frozen while using Settings, Save/Load or a confirmation. Resume
releases the image and restores the previous simulation speed, including a park
that was already held at zero speed. Opening Pause again captures the new view.
Save asset edits and reopen Pause to preview changed blur settings.

## Options menu

`Assets/Mythologicum/UI/Resources/ArtDecoOptions.asset` controls the blue frame,
green header, gold sliders and dropdowns, fonts, colours and bottom action buttons.
Its geometry uses the same top-left 1920 x 1080 reference coordinates as the main
menu. Viewport and scrollbar positions are relative to the body rectangle;
individual controls use the row rectangles in the stacked-list settings.
Section headings are centred; **Section Heading Font Size** adjusts them
independently of setting labels. **Row Height** and **Section Gap** control the
compact spacing. Sliders use `slider_round_2` with its matching track and fill;
their source crops and track area align the moving handle with the frame.
Source-image crops remove transparent PNG padding while retaining the original
art files. Reopen Options after editing its control geometry or typography.

All preferences and key bindings appear beneath one another, with section
headings and a gold scrollbar on the right. The mouse wheel, draggable thumb,
arrow buttons and keyboard navigation move through the list. This Options screen
intentionally permits scrolling following the updated design.

**Cancel** discards every pending edit. **Reset defaults** selects default values
and bindings in the draft; it does not change the live game or saved preferences.
**Apply** validates and saves the complete draft, then closes Options. Language,
audio, graphics, interface scale and keyboard bindings take effect together when
applied. Escape cancels a pending key capture or closes an open selector first,
then cancels Options. Opening or closing Options never changes simulation speed.
The main menu's animated backdrop or Pause's frozen game image stays visible.

## Change fonts, sizes and colours

1. Choose **Mythologicum > UI > Select Active Theme**.
2. Open **Typography**. The default fonts cover body text, headings and titles.
3. Expand a text category: **Body Text**, **Heading Text**, **Title Text**,
   **Button Text**, **Input Text**, **Small Text**, or **Hud Text**.
4. Enter a positive **Font Size**, such as `20`, to give that category a fixed
   base size. `0` keeps each label's original designed size. **Size Scale** changes
   a category proportionally; **Global Text Scale** changes all categories.
5. For a category-specific colour, enable **Override Color** in that category.
   To change the shared palette instead, open **Colours > Text palette**.
6. Save the asset with the theme's **Save theme asset** button or save the project.

An empty font in a category inherits the default font. Category settings can also
control line spacing, font style, alignment and text fitting. **Fixed Size** turns
off automatic shrinking; **Shrink To Fit** allows captions to shrink within their
controls. A larger font may need a larger control. Building developer reports and research descriptions use pages rather than scrolling text.

Building panels now use the horizontal frame, with selection arrows and selected-item icons, plus one profit-per-minute footer. **Building information** in the layout asset controls their width and placement (default: 800 UI units, bottom centred). Price/option values and the profit footer use Body Text; arrow captions use Button Text.

**Creature needs**, **Visitor needs** and **Staff information** share the portrait artwork and 450-by-900 reference layout in `UI/Resources/ArtDecoCreaturePopup.asset`. Creature identity sits above its actions; visitor and staff panels keep their ordinary summaries separate from Developer pages. Longer reports use measured pages that adapt to font and layout changes, without scrolling. The camera frames creatures, visitors and employees to the left of their portrait panel, and centres buildings above their horizontal panel using the same close zoom as a visitor. Large buildings can extend beyond that space; selection no longer zooms out to fit every corner. The staff workplace action switches to the selected building's frame and camera target with that same zoom.

With **Preserve Status Colors** enabled, warning, positive and disabled states use
the shared danger/accent/muted colours. Disable it when your custom text colours
should take precedence over those states.

Shadows and outlines have their own toggles, colours and offsets. HUD outlines
are separate from ordinary text outlines. Background colour fields include alpha:
lowering alpha makes a surface more transparent.

## Adjust one label or control

1. Start Play mode and open the screen you want to adjust.
2. Select the UI object in the **Hierarchy**. Select the object containing a
   **Text** component to edit its typography. You can pause the Unity Editor to
   keep the game still while editing.
3. Open **Mythologicum > UI > Designer Tools**. Its matching path identifies the
   selected object.
4. Edit the **Saved text exception** fields. For example, enable **Custom colour**
   and choose a colour, or set **Size** to `22`. Changes save to the theme asset
   and preview immediately, including while the Editor is paused.
5. For geometry, enable **Override position** or **Override size** and enter the
   saved values in the same window. These save to the layout asset. Editing these
   saved fields works even when a generated screen normally controls its layout.
6. Stop Play mode and start it again to confirm the saved result.

Illustrated panels expose **Logical panel width** and an optional position rather
than an independent width/height pair. Their source image proportions stay intact.
To adjust the artwork, lining or body safe area, use the layout asset instead of
editing the generated `Panel artwork` child.

**Save current visible text appearance** records the selected label's currently
resolved font, colour and other text settings. **Save selected position and size**
records the current RectTransform; this is useful after directly moving a control
while the Editor is paused. Use the removal buttons to return that control to its
shared settings. These actions support Unity Undo.

Generated Hierarchy objects are recreated when Play mode ends. Direct changes to
their Text or RectTransform components alone do not persist and may be replaced
by the running layout. Save them through Designer Tools, or edit the assets.
For authored scene/prefab labels, `UIThemeElement` also offers a local appearance
override; save that scene/prefab normally. A local override takes precedence over
theme exceptions.

## Matching and precedence

Individual exceptions can match an exact object name, such as `Park funds`, or a
hierarchy suffix, such as `Building information/Panel content/Building name`.
Designer Tools captures a specific path automatically. **Screen Name** can limit
a rule to one ancestor panel or Unity scene. Later matching rules take precedence.
Use stable names when making rules for dynamically created rows.

Text resolves in this order: screen's original design, shared category, matching
theme exception, then an authored local override. Global text scale is applied
last; preserved status colours still apply if enabled.

Geometry resolves from the screen/HUD layout, then an individual control override.
Native frame parts use the panel and safe-area settings to retain their proportions.

## Panels and screen sizes

Expand a named entry in **Layout > Panels**. Built-in entries include buildings,
creatures, visitors, enclosures, mail, terrain tools, Pause, confirmations, the main
menu, Settings, map setup, park management, encyclopedia, expeditions and research.

- **Preferred Width** is the logical width before fitting to the screen. `0` uses
  the screen's original width. **Width Scale** multiplies that width.
- Turn on **Override Position** to use the saved position.
- Turn on **Override Anchor** to change which screen point anchors the panel.
  `(0,0)` is bottom left, `(1,1)` is top right, and `(0.5,0.5)` is the centre.
- Safe-area fields are fractions: `0.1` reserves ten percent of that edge. Keep
  body text clear of the artwork's ornament.
- Panels automatically shrink to remain inside the screen margin. At a small
  resolution, increasing logical width may leave the visible width unchanged
  because the panel has already reached its maximum fitting height.

Bottom dock positions use positive Y upwards. Funds Position is relative to the
top-left corner, with negative Y downwards. Stars Position is an inset inside that
display, with positive Y downwards. Individual RectTransform positions follow the
selected object's existing anchors.

Scrolling remains disabled while content fits. Scroll settings change genuine
overflow behaviour; they do not force short reports to scroll.

The dark panel backing automatically follows the frame artwork's enclosed inner
outline, including curved corners and the gaps beside ornaments. Its colour and
transparency remain under **Theme > Colours > Panel Lining Color**. In
**Layout > Panels**, leave **Match Frame Backing To Artwork** enabled. **Frame
Backing Overlap Pixels** extends the backing slightly underneath the frame to hide
seams; the default is two source-image pixels. These controls do not move the text.
The vertical/horizontal **Lining Insets** apply only when automatic matching is
disabled or replacement artwork has no enclosed interior.

## Variants, saving and repairs

Duplicate the theme asset in the Project window, rename the duplicate, then assign
it to **ExhibitionLayout > Active Theme** to make a new visual variant. Leave Active
Theme empty to fall back to `Resources/SteampunkTheme`. The layout itself is loaded
from `Resources/ExhibitionLayout`; keep this active layout asset's name and location.

Asset edits made in Play mode persist when saved. Designer Tools saves immediately;
for ordinary Inspector edits, save the project before closing Unity. Scene-object
edits made during Play mode are temporary.

**Mythologicum > UI > Repair Missing Steampunk References** supplies missing default
art references. It preserves existing fonts, colours, text settings and overrides;
it does not reset your design. Scenes are not rebuilt by these tools.

## Existing gameplay data

The new controls above cover interface appearance and layout. Existing gameplay
ScriptableObjects remain separate, including creature profiles in
`Resources/Creatures`, `Visitors/DefaultVisitors`, `Staff/DefaultStaff`,
`Progression/DefaultProgression`, and `Terrain/DefaultTerrain`. Changing UI text
sizes or colours does not change simulation rules or saved park values.

Open **Mythologicum > Gameplay > Balancing Tools** to edit gameplay values. The
[gameplay balancing guide](Gameplay-Balancing-Guide.md) lists park/economy,
building, fence, creature, visitor, staff, research, expedition and terrain assets,
including units and when changes take effect.

## Construction icon tiles

The permanent construction categories use square icon buttons with their names
and current shortcuts in hover tooltips. The opened catalogue uses square tiles
with an icon above a compact name; prices, footprints and lock requirements are
in the tooltip. Pagination keeps large catalogues within the panel.

Edit `UI/Resources/ConstructionIcons.asset` or open **Mythologicum > Gameplay >
Balancing Tools > Construction icons** for items without research. Entries use
stable IDs such as `category.Terrain`, `terrain.Raise`, `building.ParkEntrance`
and `decoration.streetlamp`. Research-linked buildings and fences automatically
use the icon of the technology that unlocks them; change that sprite in
`UI/Resources/ResearchPresentation.asset` to update both menus together.

Category columns, square size, padding, spacing, caption height and font size
are in `UI/Resources/ArtDecoGameHud.asset`. **Category Side** is shared by the
category buttons and item tiles. Items stay in a single compact bottom ribbon;
**Choices Height** controls its backing. Icons use a centred pivot so preserved
aspect ratios do not push narrower artwork towards the left edge.

Placement instructions sit at the bottom between the navigation dock and the
controls sidebar. **Placement Hint Size**, **Bottom**, **Dock Gap** and **Padding**
in `ArtDecoGameHud.asset` control their available area. The backing is opaque
and dark, with gold only on its outer trim. The text keeps its theme typography,
designer overrides and localization fallbacks, and can fit over two lines.
Empty instructions hide the backing as well as the text.

## Encyclopedia guides and Park Management reports

The handbook chapters and park reports share centered gold headings with divider
lines, short introductory paragraphs and outlined metric cards. Creature pages
retain their research-gated care sections. Park Management separates visitor
statistics, financial accounts, editable prices, reputation and weather; the
figures still come from the simulation and its existing accounting window.

Edit `UI/Resources/ArtDecoDatabase.asset` for the shared font, text sizes, colors,
**Handbook Article Rect**, **Management Article Rect**, section/paragraph spacing
and card padding. **Report Action Buttons** controls the blue normal pattern and
gold hover pattern used by the price arrows. Designer text and layout overrides still
apply. Reports flow to fit their text, with a scrollbar only when needed.

Chapter copy lives in `Resources/Localization/localization.csv`. Guide sections
use the original article ID followed by `.section.0.heading` and `.section.0.body`,
then consecutive section numbers. Entries without sections retain the plain
article fallback. New translations may remain empty to use English.

Visible park metric cards refresh four times per second while open; weather
refreshes with its next-change countdown. Closed reports do not update their
cards. Price arrows apply immediately, using the same per-building step and limits
as building inspection, configured in `AmenityCustomizationDefinition`.

## Research window

Research uses a landscape version of the shared frame. Fixed category buttons
sit on the left, a three-column icon grid in the middle, and the selected
technology's description, requirements, cost and Start Research button on the
right. The bottom strip shows the selected research centre's current project and
progress; arrows at the top switch workplaces when more than one exists.

There are no scroll views or scrollbars in this menu. All current projects fit
on one icon page per category. Longer future catalogues, extra categories and
unusually long descriptions use explicit page arrows; those controls remain
hidden when only one page is needed. Clicking a category again keeps it open,
and choosing an icon never purchases research.

Edit `UI/Resources/ResearchPresentation.asset` for the research window geometry,
grid columns/rows, tile spacing, padding, status colors, category order and unique
technology icons. Its window layout is independent of the encyclopedia and park
reports. Existing research costs, prerequisites, effects and work remain in
`Progression/DefaultProgression`.

The research frame reuses the loading screen's background texture and tint outside
its opaque cards. Change those in `Resources/Interface/DefaultLoadingScreen` or
disable **Use Loading Background** in the research window layout. **Icons Card
Rect** and **Details Card Rect** share aligned lower edges. The selected subject
title, Overview, Availability and cost/effort facts sit inside the details card.
Shared blue-and-gold action buttons, including map setup, keep white captions on
their gold hover and selected states.

Research icon tiles use that same patterned button treatment while keeping square
shapes. The top strip groups the selected centre, researcher count and funds in
three columns. Both bottom sections use matching headings; the idle project label
is centered, and progress is shown by the bar without a percentage label.

## Enclosure occupant counters

The enclosure window retains total area, open space, gates, biome composition and access/containment status. Its five occupant rows count living carnivores, herbivores, zookeepers, mercenaries and visitors physically inside the selected boundary, using current world positions rather than navigation destinations or park-wide totals. Fish eaters belong to the carnivore count; fear feeders and creatures requiring no food do not belong to either food-based count. Suspended expedition stock and temporary delivery couriers are not hired staff.

`UI/Resources/ArtDecoEnclosurePopup.asset` exposes the five sprites, icon size/gap, metric row height and census interval. The default sample interval is 0.25 real-time seconds, and rosters are sampled only while an enclosure is inspected. Counts refresh when actors enter, leave or die without needing an enclosure geometry change.

## Portrait information cards

Creature panels display a cached three-quarter portrait in the existing gold arch.
The paired birds remain on visitor and staff panels and serve as the fallback
when a creature image is unavailable. See [Creature profiles](CreatureProfiles.md)
for model framing, scale and the encyclopedia comparison.

Visitors, staff and creatures share `UI/Resources/ArtDecoCreaturePopup.asset`. **Section Gap** controls the vertical rhythm from the title through the portrait, facts, actions and footer controls; section Y positions follow that gap while the authored widths and heights remain adjustable. **Fact Padding**, row/column gaps, heading/detail/minimum text sizes, divider height and **Info Pattern Opacity** control the encyclopedia-style facts. Keep divider height large enough to survive scaling on small Game views.

Creature taxonomy uses a compact two-column layout with activity across the bottom. Staff show role, actual task/status and workplace. Visitors show type, interests, activity, satisfaction and feedback when applicable. Normal information stays on one page; technical reports remain behind the existing Editor Developer control. Existing action availability, workplace navigation, localization fallback fonts and per-control designer overrides continue to apply.

## Shared exhibition skin and the game HUD

The game HUD now uses the portrait action style: teal patterned surfaces, burgundy patterned buttons, cream captions and gold trim. Hover brightens the foreground, pressing adds the gold highlight, and unavailable actions are muted. Selected construction categories, speed and overlay choices gain a thicker gold border and a small corner marker. The compact icon grid, item ribbon, top counters, tooltips, placement hints and sliding controls use this skin; their existing actions and keyboard bindings remain unchanged.

Use `UI/Resources/ExhibitionSkin.asset` for button/panel rounding, trim thickness, selected trim, transition duration and disabled artwork tint. Its **Palette** references `ArtDecoCreaturePopup.asset`, so artwork and colours remain shared with the portrait panels. `ArtDecoGameHud.asset` references the skin and retains HUD geometry, fonts, icon assignments and spacing. Old frame/tab and colour fields retain their serialized references for compatibility; the HUD uses the shared skin instead. The same skin is now used by the remaining menus and inspectors.

The skin reuses the imported textures, crops their UVs to preserve their proportions, and creates its graphics once. State changes update only affected foregrounds and trim; idle buttons do not rebuild their artwork each frame. It adds no screen blur or render-texture pass to ordinary gameplay.

HUD refinements: the top information strip stays teal, with burgundy reserved for its clickable weather control. Construction ribbons close by deselecting their category or using the existing cancel controls; they have no extra X. Paging targets sit beside the item row and match its tile height. **Choice Page Arrow Width**, **Choice Panel Padding**, **Choice Page Arrow Gap**, **Choice Gap** and **Choice Dock Gap** control the compact ribbon; the default layout fits ten tiles. **Construction Frame** uses the cropped "menu_frame" artwork rotated clockwise behind the lower-left dock. Crop, border, artwork scale and overhang are adjustable in ArtDecoGameHud.asset. The decorative image never intercepts input.

## Standardized menus

Settings, map setup, Save/Load, confirmations, park management, encyclopedia, research, letters, expeditions and the inspection panels share the exhibition styling. Main and pause menus deliberately retain their original golden frame and plain gold lettering. Their original layout assets still control geometry and typography. The shared ExhibitionSkin palette controls teal surfaces, burgundy actions, gold trim and cream foregrounds. Legacy per-window action-art and colour fields remain serialized for compatibility, but no longer select a different button style.

Dropdown Arrow selects the field caret sprite. Non-interactive information strips stay teal. Research status markers, operational statuses, visitor needs and expedition permits retain meaningful status colours. Geographic pins, scroll-rail arrow hit areas, map images and decorative frames retain their specialized shapes. Button states use the same hover, pressed, disabled and selected feedback throughout.

UI templates and dropdown clones retain their own serialized skin references, so creating or refreshing controls reuses their artwork rather than layering duplicate backgrounds. Fonts, localization fallback fonts, dimensions, bindings and callbacks remain owned by the existing controls and designer layouts.

Options category headings use centered, localized captions with matching gold divider lines. In ArtDecoOptions.asset, Section Heading Inset, Section Divider Gap, Section Divider Thickness and Section Heading Maximum Width control that treatment. Long captions shrink within the reserved center area so they do not collide with the lines. Sliders and dropdowns share the same column boundaries and vertical center; row and category spacing remain configurable in the same asset.

The research icon catalogue and selected-project description use outline-only cards: their interiors reveal the parent teal surface. The smaller research status, cost and action panels retain their burgundy styling.

Expedition location summaries separate the region name, permit and mission status from the creature roster. The roster shows four names in two columns by default, with page arrows only when required; switching regions returns to the first page. Adding species to the existing regional pools automatically updates the count and pages. The mission briefing shows an eligible-species count rather than repeating the full roster. The map closes through the centered bottom Close button.

In UI/Resources/ArtDecoExpeditions.asset, the Selected Region and Paged Creature Roster fields control the plaque, heading, roster bounds, columns, rows, gaps, minimum text size, symbol and page controls. These are presentation settings; the 23 geographic regions, capture provenance and save migration remain owned by the progression data.
