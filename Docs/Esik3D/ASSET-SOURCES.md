# EŞİK 3D — external asset credits

**17 November environment follow-up:** 18 bevelled Kenney architecture/road derivatives and 5 smoothed Pandazole tree/bush derivatives now live in `Environment/RoundedKit`, with original/output hashes in its `PROVENANCE.json`. Original publisher files remain intact. Existing Kenney Nature Kit models were copied with their CC0 notice; rounded garden beds reuse supplied geometry. These mesh edits supersede older statements below that environment topology was unchanged. See [the environment record](ENVIRONMENT-2026-11-17.md).

**17 November cast:** The saved scenes now reference 19 rounded v2/v3/v4 derivatives in `Assets/Esik3D/Characters/ApprovedFamily`. Source provenance: Meshy 5 / CC BY 4.0; attribution **Model created with Meshy**. Source hashes, subsequent modifications and current verification are recorded in [the integration record](APPROVED-CAST-2026-11-17.md) and the character source/license files. Earlier candidate character notes below are historical; environment asset credits remain in force.

**Current status:** Kenney Mini Characters 2.0 remains in saved scenes but was rejected by the user as too angular. Cookii's free set was also rejected for insufficient variety. The Deprem family and Kenney Protagonists entries below are historical. See [the current environment record](ENVIRONMENT-REVISION-2026-11-15.md).

- **[RPG Tiny Hero Duo PBR Polyart](https://assetstore.unity.com/packages/3d/characters/humanoids/rpg-tiny-hero-duo-pbr-polyart-225148)**, Dungeon Mason: downloaded with the user-approved free EULA, visually reviewed and rejected. Isolated under `Editor/ReviewAssets/TinyHeroDuo`. New character implementation is stopped at the user's request; it is not a gameplay-scene dependency.
- **Pandazole City Town Pack, Prop_Tree_02**: existing project asset; volumetric tree chosen after reviewing eight source tree meshes. Saved in the converted scenes and inspected in portrait renders. No new model generated.

Additional free assets and changes in the current pass:

- **[Kenney Mini Characters 2.0](https://kenney.nl/assets/mini-characters)**, CC0 1.0: five supplied FBX files form four consistent roles. Cenk combines male-f’s daily outfit with male-d’s friendly head; mother uses female-c, teacher female-d, neighbor male-b. Native Generic rig and publisher animations; protective pose adjusted offline. Original geometry and atlas are retained. Sleeping/menu/ending/bag portrait use the same cast. License and archive hash: `ThirdParty/Kenney/mini-characters/SOURCE.json`.

- **IronFence**, Kay Lousberg, [Poly Pizza source](https://poly.pizza/m/MDROOJeCSQ), CC0 1.0. Original geometry is format-converted to FBX, scaled and tinted green. URL and SHA256: `ThirdParty/PolyPizza/IronFence-SOURCE.json`.
- **SmallBridge**, Quaternius, [Poly Pizza source](https://poly.pizza/m/j4KsIuJYnq), CC0 1.0. Review only; not placed. URL and SHA256: `ThirdParty/PolyPizza/SmallBridge-SOURCE.json`.
- **Kenney City Kit Suburban**, `building-type-r` and `building-type-k`: narrow supplied houses allow larger doors within the original street footprints; uniform scale and copied palette grading; existing package license/hash below.
- **Quaternius Ultimate Stylized Nature**, `NormalTree_1`: existing supplied mesh/leaf texture, copied palette grading; existing package license/source records below.
- **Kenney UI Pack**, `PNG/Grey/Double/button_rectangle_flat.png`: supplied flat panel/button image, CC0, native nine-slicing. The fetch script records this exact additional file.
- **ithappy Cute Furniture Free**: existing licensed project download, copied wood/textile palette; original publisher geometry and textures retained.

Original game and original game assets: https://github.com/MahmutErenCiftci/Gamejam (reference commit 477297422ccc054bcedc99821da03655202c4a9d). Original story, audio and gameplay credits remain with that project.

The external 3D models below were downloaded from their publishers or Poly Pizza. The current visual revision reuses ithappy Cute Furniture Free assets; the earlier use of Deprem family prefabs has been superseded by the chibi cast; see [the visual revision record](ART-DIRECTION-2026-11-15.md). These family models retain their existing project provenance; they are not claimed as newly downloaded or newly modelled art. Adjustments to external models include FBX format conversion, scale, orientation, material tint and scene placement; floor modules are combined for batching. One side of Quaternius Door_1's existing metal knob geometry was isolated for the handle inspection. Nour's shirt is tinted blue and shown from the front; Paul Spooner's snow-globe Glass material is transparent in Unity. The portable battery illustration uses moriarty's supplied charging-device housing with the mains connector omitted and its length adjusted.

License links: [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/), [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

## Interface and typography

- [Kenney UI Pack 2.0](https://kenney.nl/assets/ui-pack), CC0 1.0: nine supplied panel, button, circular-frame and symbol sprites, imported from the PNG/Double folders. Original license included. The panel borders use Unity nine-slicing; colors, layout and scale are scene data. `UI-SOURCES.json` records the source archive SHA256 and selected PNG paths.
- [Barlow](https://github.com/google/fonts/tree/main/ofl/barlow), Jeremy Tribby, SIL Open Font License 1.1: Regular and SemiBold are used for labels and headings. The original font files and OFL notice are included; Unity TextMeshPro builds the SDF atlases. Bold is retained as a source file but is not assigned to the interface.
- Kenney UI Pack Adventure was downloaded for comparison, but no assets from that pack are used or shipped.
- Item illustrations and chapter previews are live renders of the credited external 3D models below. No generated bitmap illustrations were added for this interface revision.

## Kenney 3D source assets

Downloaded from the publisher on 2026-11-13. License: CC0; each package's original License.txt is preserved.

| Package | Official page | Archive SHA256 |
|---|---|---|
| Furniture Kit 2.0 | https://kenney.nl/assets/furniture-kit | e67652d0932cee41683f74711c03d3e192a2af9979ef8e6b237711f5482d46b0 |
| City Kit Suburban 2.0 | https://kenney.nl/assets/city-kit-suburban | 5869c35cf30b1c87bdb2d197b6d325eebadd2ef08ea27f04797e8e08d77a9a39 |
| City Kit Roads 2.2 | https://kenney.nl/assets/city-kit-roads | 374a4552115cbd11b4ec5c930ee31a533562dc78a09af249a655d03f7ea3b959 |
| Car Kit | https://kenney.nl/assets/car-kit | fac7dacac5c7874348cf19729af3ef205f3d366493edaf0a827d93f4fdf3d0c4 |
| Building Kit | https://kenney.nl/assets/building-kit | b46e4fc873d02dad2ab2153846ede6cc242208e751b778d37f4e75bce23cb2be |
| City Kit Commercial 2.1 | https://kenney.nl/assets/city-kit-commercial | f8b09b081c2bb88bcc126e2dec1cb40fd0dad7e7e591b6c26aaefe96fb35276b |

Only the FBX models, their textures and license notices were imported. The untouched archives are in the local Esik-3D-Reference/AssetSources folder. Scene scale, material treatment and object selection are authored for EŞİK; these models are not claimed as original work.

The proportion revision uses Building Kit wall/window/door/floor/roof modules, combined offline into scene meshes. Window and doorway modules keep uniform scale; plain infill panels close small gaps. Street facades retain two floors and use the original facade width independently from building depth. City Kit Commercial supplies the shop awnings. These two archives were downloaded from Kenney's own OpenGameArt uploads because kenney.nl returned HTTP 403. Each package has a SOURCE.json recording its publisher page, download and SHA256. Earlier complete Poly Pizza townhouse replacements remain available as unused source assets.

The 0.2.2 character revision replaces the earlier Quaternius character meshes with [Kenney Animated Characters Protagonists](https://kenney.nl/assets/animated-characters-protagonists), CC0. The untouched `kenney_animated-characters-2.zip` archive came from Kenney's OpenGameArt upload; SHA256 `e92059003852b8e3f78cf50c2846480f8a93016f25f48a34c283d29d80d3e7e7`. The original characterMedium FBX, rig and face artwork are retained. Child beard/piercing, skating pads, outfit motifs and female lip piercing/ripped-jeans marks are hidden in copies of the supplied SVG paths. Clothing colors distinguish Cenk, mother and teacher. The reproducible SVG edits and resvg rasterization are in `tools/3d/adapt_supplied_character_skins.py` and `rasterize_supplied_character_skins.cjs`; no new mesh or face artwork was synthesized. Original body proportions are retained, with uniform world scaling. Cenk's cap remains J-Toastie's supplied model, recolored green and attached to the Head bone.

Animation source: [KayKit Character Animations 1.1](https://kaylousberg.itch.io/kaykit-character-animations), Kay Lousberg, CC0. The existing local download supplies humanoid walking, interaction and hit clips. Unity's native Humanoid retargeting and Animator bind them to Kenney's rig; Kenney's own idle clip is used. The earthquake protective hold is an offline pose adjustment on the supplied rig: lowered body, bent knees, hands at the head/neck, baked into a native animation clip by EsikCoverPose. It adds no mesh and no runtime behaviour. Original license and archive hash are recorded under ThirdParty/KayKit/Animations. Kenney Animated Characters Retro was evaluated and is not used in the game. Earlier Quaternius character files remain as unused source assets.

## Quaternius

Publisher: Quaternius. CC0 1.0. Original License.txt files included in LICENSES.

- https://quaternius.com/packs/ultimatedanimatedcharacter.html
- https://quaternius.com/packs/ultimatehomeinterior.html
- https://quaternius.com/packs/ultimatestylizednature.html

## Poly Pizza

- **Cap** — Cap by J-Toastie — CC-BY-3.0 — [original model](https://poly.pizza/m/aWxhfEnYwl). Adjustments: FBX conversion, green material tint, scale/orientation and attachment to Cenk's supplied rig. Original download SHA256 and URL: ThirdParty/PolyPizza/Cap-SOURCE.json.
- **SchoolFlag** — Flag by Arif — CC-BY-3.0 — [original model](https://poly.pizza/m/hCznL0BXnD). Adjustments: FBX conversion, silver pole material and Turkish flag texture on the supplied cloth mesh/UVs. The texture uses [flag-icons' supplied SVG](https://github.com/lipis/flag-icons/blob/main/flags/4x3/tr.svg), MIT, rasterized with resvg; no generated illustration. Original license and source record are in ThirdParty/Flags. The earlier Poly by Google flag download was evaluated and is not used in a scene.

- **Townhouse** — Large Town House - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/Sl3ZTrWRwn)
- **TownhouseSmall** — Town House - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/dtVrmnnCZn)
- **TownhouseB** — Town House - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/imVkxz7oZD)
- **Apartment** — Big Building - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/AVCS8jUd2l)
- **Building** — Building - Free 3D Model By Kay Lousberg - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/qOhhGLftam)
- **Backpack** — Backpack - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/vF7TuXCPDH)
- **Phone** — Smartphone - Free 3D Model By smallbigsquare - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/4DRZmTs3jq)
- **Clock** — Alarm Clock - Free 3D Model By CreativeTrio - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/y5f363OS9C)
- **Mailbox** — Mailbox - Free 3D Model By CreativeTrio - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/2olZ0G8iur)
- **Football** — Simple soccer football - Free 3D Model By Smirnoff Alexander - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/57u6P7Sr7K0)
- **Wardrobe** — Large Wardrobe - Free 3D Model By Zsky - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/BWgx6mJnAF)
- **Window** — Window - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/EY1zrFcme9)
- **Crate** — Cube Crate - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/YAghI6GBls)
- **Log** — Wood Log - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/L4E32Wee6C)
- **Sign** — Arrow Sign - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/dwmvPHHCdq)
- **Umbrella** — Closed Umbrella - Free 3D Model By CreativeTrio - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/o0CUgpt8pm)
- **Wall** — Normal Wall - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/Jrc0L53QYY)
- **WallDoor** — Wall Doorway - Free 3D Model By Kenney - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/8PcjloG3fl)
- **School** — Schoolhouse - Free 3D Model By Poly by Google - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/ftnL_OvlkCx)
- **Bottle** — Water Bottle - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/KpxDpidn1Z)
- **Slippers** — Slippers - Free 3D Model By J-Toastie - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/2wR1M99UwP)
- **Swing** — Swing set - Free 3D Model By Poly by Google - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/e-IJdcqZH4p)
- **BusStop** — Bus Stop - Free 3D Model By Zsky - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/OWczicNWhO)
- **Tent** — Tent - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/5Q7qIrfDxA)
- **Rock** — Rocks - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/OQvi8PIZ40)
- **Bird** — Flying gull - Free 3D Model By Poly by Google - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/eMNhHDZakYp)
- **ModernWindow** — Windows - Free 3D Model By Virna Medina - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/eL6qtwdSnpF)
- **Flashlight** — Flashlight - Free 3D Model By Bruno Oliveira - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/8t1DZLLvofk)
- **FirstAid** — First Aid Kit - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/Hp80p6148W)
- **FoodCan** — Can - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/YnowJvWqxE)
- **Radio** — Radio - Free 3D Model By Quaternius - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/TPqvwkyWdV)
- **Whistle** — Whistle - Free 3D Model By Poly by Google - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/2rytrpGfSz1)
- **Teddy** — Bear - Free 3D Model By jiang liu - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/3Eb9oLfZYIc)
- **GameConsole** — Videogame - Free 3D Model By Poly by Google - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/7jHiQIMZkRs)
- **Powerbank** — Battery - Free 3D Model By hat_my_guy - Poly Pizza — CC0-1.0 — [original model](https://poly.pizza/m/AnhRmF6bYL)
- **Documents** — Small Stack of Paper - Free 3D Model By Jarlan Perez - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/aiBozYlPe--)
- **Clothes** — T Shirt - Free 3D Model By Nour - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/oZOt671DyI)
- **Snowglobe** — Mountain Town Snow Globe - Free 3D Model By Paul Spooner - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/9VK0IbOMieA)
- **Screw** — Screw - Free 3D Model By Poly by Google - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/1zgZrMcC14_)
- **Tape** — Tape - Free 3D Model By Poly by Google - Poly Pizza — CC-BY-3.0 — [original model](https://poly.pizza/m/fu49rGO7Ukc)
- **ChargerHousing** — Phone charger by moriarty — CC-BY-3.0 — [original model](https://poly.pizza/m/LKHJcD9Ocy) — Charging-device housing reused as a portable battery illustration; mains pins excluded.

Powerbank.fbx derives from ChargerHousing.glb. The earlier cylindrical battery download is not used in the final scene. Exact source GLB/FBX hashes are retained in each source ledger.
