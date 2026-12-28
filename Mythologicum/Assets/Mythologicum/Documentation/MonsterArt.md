# Yokai and Halloween creature art

The original tt-3d **Low Poly Japanese Yokai Stater pack**, Asset Store product 386276,
supplied three prototype models. Oni and Yurei now use polyperfect rigs.
The former `Prefabs/Creatures/Oni/Oni.prefab` and
`Prefabs/Creatures/Yurei/Yurei.prefab` remain in the project pending cleanup.

| Gameplay species | Visual prefab | Gameplay definition |
| --- | --- | --- |
| Hitotsume | `Prefabs/Creatures/Hitotume/Hitotume.prefab` | `Resources/Creatures/Hitotsume.asset` |
| Yurei | `Prefabs/Creatures/Yurei/YureiGhost.prefab` | `Resources/Creatures/Yurei.asset` |
| Antjie Somers | `Prefabs/Creatures/AntjieSomers/AntjieSomers.prefab` | `Resources/Creatures/AntjieSomers.asset` |
| Oni | `Prefabs/Creatures/OniRed/OniRed.prefab` and `Prefabs/Creatures/OniBlue/OniBlue.prefab` | `Resources/Creatures/Oni.asset` |

Chupacabra has returned to the capsule placeholder: its species asset has no visual prefab. Its climbing, tree sleep and hunter identity remain independent of the humanoid models.

## Yurei

The current model is the Poly Halloween adult ghost. Its humanoid avatar
comes from the local `SKM_Man_Ghost_Halloween.fbx`. The prefab renders
`YureiGhost.asset`, a skinned mesh with the hat and band removed. Keep that
mesh assigned when editing the rig. The original FBX mesh includes the hat.

## Legacy Yurei rename and source assets

The former Kuchisakeonna folders and asset filenames under **Models**, **Prefabs**, **Materials** and **Textures** were renamed to **Yurei**. Prefab and material display names were updated. All original `.meta` GUIDs were preserved, keeping mesh, material, texture, avatar and prefab references intact.

Original source FBX embedded material identifiers and `AssetOrigin` publisher paths still contain the source name. They are retained for correct source material matching and provenance; changing them is not required to rename the playable species. Publisher documentation remains in `Documentation/ThirdParty/tt-3d`. The Hitotume source folder spelling is retained while the playable profile uses Hitotsume.

Original textures/colors remain intact. The imported materials use URP Lit, and imported visual colliders are disabled so gameplay owns movement, collisions and barrier permissions. Each species' **visualScale** controls art size independently of **bodyScale**, which describes the simulation body.

## Animation coverage

The Halloween ghost and killer have humanoid rigs and no supplied clips.
Yurei and Antjie Somers use
`Animations/Creatures/Yokai/Yokai.controller`, sharing civilian idle, walk
and run clips from `Animations/People` with the original prototype rigs.
Root motion stays off so the simulation controls movement. The two current
Oni models use their own controllers.

Antjie Somers uses Hitotsume's procedural jump for scares. Adjust the jump
height, forward distance, squash and duration on `AntjieSomers.asset`.
The same motion plays for people and scarecrows.

Yurei uses the existing simulation effects for phasing and disappearing
inside a gravestone. Death uses the lying-down fallback.

## Validation

`Tests/Creatures/RunChecks.ps1` compiles current runtime code and runs logic suites, including health checks. Separate Unity harnesses under `Tests/Creatures/Unity` exercise imported art and gameplay in an isolated project. Asset validations written for the previous Chupacabra-to-Hitotume mapping must use the current independent species and Yurei paths; older validation totals are not evidence for the new gameplay rules.

Check the game visually for individual model scale, ground alignment, locomotion, death fallback and preserved materials. Creature gameplay testing is described in [CreaturePrototypeTesting.md](CreaturePrototypeTesting.md).
