# Meshy Family Character Set

The aid desk uses Aylin, Ali, Kemal, Meral, Ege and Nermin from the Eşik 3D approved cast. Their meshes, textures, prefabs and idle, walking and pick-up clips come from `Assets/Esik3D/Characters/ApprovedFamily`. The rounded characters have 39 bones, eight expressions and two levels of detail. The dialogue portraits are the original `Front.png` renders from `ArtDirection/ChibiFamily_Expansion_v3/Review` and `ArtDirection/ChibiFamily_Cyprus_v4/Review` in this project.

Model created with Meshy. [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/)

## Upstream generation record

These character models were generated for the Deprem project from the approved
reference images in `ArtDirection/CharacterReferences`.

- Generator: Meshy
- Generation model: Meshy 5
- License selected during generation: CC BY 4.0
- Attribution: Model created with Meshy
- Generated roles: Deniz, Can, Anne, Baba, Komsu

## Rig status

- `Deniz/Extracted`: Meshy humanoid rig and walking animation.
- `Can/BlenderRigged/Can_Rigged.fbx`
- `Anne/BlenderRigged/Anne_Rigged.fbx`
- `Baba/BlenderRigged/Baba_Rigged.fbx`
- `Komsu/BlenderRigged/Komsu_Rigged.fbx`

The four Blender-rigged FBX files use the same 21-bone Unity-friendly naming
scheme, embedded PBR textures, a maximum of four bone influences per vertex,
and no unweighted vertices. Their optimized meshes are approximately 55,000
triangles each. Matching review renders are stored beside each FBX.

These are source/review assets outside Unity's `Assets` tree. Copy them into
the project only when scene character replacement and animation retargeting
are ready to begin.
