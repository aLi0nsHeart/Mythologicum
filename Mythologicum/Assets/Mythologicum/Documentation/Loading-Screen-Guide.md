# Loading screen settings

Select `Assets/Mythologicum/Resources/Interface/DefaultLoadingScreen.asset` in
Unity's Project window to adjust the screen. It is also available under
**Mythologicum > Gameplay > Balancing Tools > Loading screen**.

New games, saved parks and returning to the menu share this screen. It also
protects park preparation when entering Play mode directly in GameScene.
The incoming park stays paused and input is blocked until its systems are ready.
Loaded saves retain their Pause menu; Resume restores the selected speed.

## Layout and artwork

The Art Deco presentation follows the designer's mockup: a teal fan-pattern
background, gold trim and statue niches, a crest, a framed park picture,
a gameplay tip and a wide patterned progress bar. No scenes or prefabs need
changing. The background covers the screen; the composition scales uniformly
to fit smaller and differently shaped displays.

In **Exhibition artwork**, each layer has a sprite, colour, rectangle and optional
source crop. Rectangle X/Y specify its centre relative to the centre of the
1920 x 1080 reference layout. Width/height specify its available area. Keep
**Preserve aspect** enabled for pictures and statues; gold divider lines may
stretch. Crops remove transparent padding without modifying the purchased PNGs.
Gold borders, niche dimensions and colours are also adjustable. The ornaments
use the existing `UI/Art Deco GUI` assets. Borders and capsule shapes are drawn
by the UI so that thin trim stays clear at different resolutions.

The statue layers use separate tight source crops, keeping the visible figures
centred in their niches and large enough to fill them. Their rectangle centres
match **Left/Right Statue Panel Position**; preserve aspect stays enabled.

Under **Central picture**, **Use Main Menu Pictures** shares the automatically
collected images in `Assets/Mythologicum/UI/MainMenuBackgrounds`. Add images
there to make them available to both screens without creating sprites or
editing a list. A different picture is selected per loading screen, without
consuming gameplay randomness. It stays sharp and still throughout that load.
**Picture Rectangle**, corner radius and trim thickness control its frame.
Images are cropped to fill it without stretching. **Picture Fallback**, or the
main menu's fallback, handles an empty folder.

Under **Gameplay tips**, add localization IDs to **Tip IDs**, then add their
English source text and translations in `Resources/Localization/localization.csv`.
One tip is selected per transition without advancing Unity's gameplay random
generator. Stage updates keep that tip steady. **Tip text** controls its font,
size, colour and fit independently of other menus. The supplied tips describe
existing ground, water, fence, research, path and staff systems.

The **Exhibition progress bar** controls its teal pattern, source crop, inset,
rim and decorative wings. Its position, width, aspect ratio and fill colour are
under **Progress through loading stages**. The rounded mask contains both the
empty track and the live fill. Progress comes directly from the coordinator;
the artwork does not invent progress or delay scene loading. Percentage and
small loading labels are optional and hidden by default. Errors always show
their title and explanation, even when **Show loading labels** is disabled.

The older frame/fill-bounds and activity-spinner settings remain available for
the non-exhibition presentation if **Exhibition style** is disabled.

## Loading and recovery

**Transition timing** uses real seconds, including while paused. Defaults fade
in over 0.15 seconds, fade out over 0.2 seconds and keep the screen visible for
at least 0.4 seconds. Preparation has a 180-second timeout. These controls do not
accelerate loading or change reported progress.

Titles, tips, stages, error messages and the return button use `ui.loading.*`
localization IDs. Translate their cells like the rest of the interface. Errors
replace the tip and progress bar with an explanation and a return-to-menu
button. Input remains blocked until loading finishes or the player chooses
recovery. Text profiles retain localization font fallbacks.

## Illustration source

`Assets/Mythologicum/UI/Loading/ExhibitionParchment.png` was generated using the
built-in image-generation tool for the earlier screen. It is retained as source
art but is no longer displayed; the central picture now uses the shared main-menu
background folder.

Generation prompt:

> Use case: stylized-concept. Create a single game loading-screen illustration asset, NOT a complete UI screenshot. Wide landscape, aspect ratio about 2.2:1, finely painted bright mythological zoo at a Victorian World Exhibition: grand ivory and gold exhibition buildings, glass conservatory domes, strolling visitors on curving stone walkways, lush trees and pink flowering branches, distant classical hilltop temple, a golden griffin resting beside an ornamental pool. Warm sunny daylight, rich natural greens, tasteful detailed fantasy concept art. The entire park scene is printed on an aged cream parchment sheet with irregular torn edges and lightly weathered corners, four small round brass pins near its four corners. Parchment and printed scene occupy nearly the full wide canvas. Background OUTSIDE the torn paper is genuinely transparent. No text, no letters, no logos, no surrounding frame, no statues, no progress bar, no UI elements. Deliver only this standalone horizontal parchment picture, to be composited into existing Art Deco game UI.
