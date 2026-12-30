# Fence art

## Victorian park fences

The playable park generates the seven fence designs from the same terrain samples used by the physical barriers. Each bay has its own mesh. Repainting, adding a staff gate, fitting a window or loading a saved park rebuilds the appropriate design. There is no new save data.

| Kind | Visual cues |
| --- | --- |
| Wooden | Oak rails, turned cedar balusters and brass bands |
| Spiked | Dark iron pickets with staggered gold spearheads |
| Reinforced | Riveted steel plates, crossed straps and brass wheels |
| Sanctified | Ivory arcades, crosses and patinated plaques |
| Deep | Copper pipes, a heavy plinth and the buried footing |
| Aquarium | Glazed observation bays, teal frames and copper sills |
| Aviary | Teal railings and gilded arches under a vaulted wire canopy |

Staff gates carry a red enamel lock plate and brass braces. They retain the underlying fence kind, health and protections. Viewing windows use the matching frame around a separate transparent pane. The aquarium ladder and Deep foundation remain independent pieces.

## Aviaries

Completing a loop adds a single mesh with columns, arches, a wire roof and corner finials. Roof ribs rise with distance from the perimeter so they follow irregular loops, including inside corners. A one-tile pavilion uses radial ribs. The upper roof and lantern are decorative. Flight containment ends at the eaves, 8 m above the highest ground by default. Opening the loop removes the canopy.

## Editing the designs

- Edit the shared colour swatches in `Scripts/Building/IronworkMesh.cs`. A point-filtered palette lets the different finishes share an opaque material.
- Edit the railings, braces and trim in `Scripts/Building/FencePanelMesh.cs`. The placement ghost uses the same geometry with the build tool's valid or invalid tint.
- Edit the completed cage in `Scripts/Enclosures/AviaryIronwork.cs`. `Resources/Enclosures/DefaultSpecialEnclosures.asset` sets the eave height, wire spacing, thickness and colour. Thin wire uses the RGB colour and casts shadows.
- Edit the Deep foundation dimensions in `Resources/Fences/FenceVisuals.asset`. Gameplay heights, barriers, selection, demolition and health remain under the fence construction and layout systems. See [Creature profiles](CreatureProfiles.md) for fence protections.

## Legacy grids without a terrain field


The fallback fence models come from **Low Poly Fence Pack** by BrokenVector, version 1.1, Asset Store product 61661. Original asset GUIDs and origin metadata are retained.

| Role | Selected source |
| --- | --- |
| Normal/wooden fence | Fence Type1 01 |
| Spiked fence | Fence Type2 03 |
| Fence door/gate | Fence Type2 01 |
| Heavy/reinforced fence | Fence Type6 Big |
| Sanctified fence | Fence Type4 Small |

The five DAE meshes in `Models/Fences` and their URP wood palette in `Materials/Fences` and `Textures/Fences` support the catalog in `Resources/Fences/FenceVisuals.asset`. Heavy and Sanctified prefabs live under `Prefabs/Fences/Future`. Unconfigured grids without terrain use primitive fallback panels. The park perimeter has its own art.

## Validation

Run `FenceAssetValidation.Start` in the isolated Unity project without `-quit` for model fallback, health, slope, gate, demolition and scene checks. `SpecialEnclosureNativeChecks.RunChecks()` runs inside a Play Mode fixture and covers roof construction and removal, flight containment, saved layouts, aquarium excavation and waterline alignment.
