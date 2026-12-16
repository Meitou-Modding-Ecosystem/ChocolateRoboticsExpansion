# Surgery

## Surgical Table

`SurgicalTable`, records 4020 (building), 4021 (part), 4022 (material) and 4023 (research).

- In the build menu under `INTERIOR`, indoors only: 2 Building Materials, 4 Fabrics, 2 Iron Plates. Unlocked by the research **Surgical Table** (tech
  level 3, 2 Engineering Research, after Beds).
- To the game it is a bed with the Bed's healing (800%). A right click sends someone to lie on it, or lays a carried one on it. Nobody picks it on
  their own when looking for a bed (an `IBedFilter`).
- It has one use node where the Bed has two, so the patient's head is always on the pillow.

The model is in `ChocolateRoboticsExpansion/items/surgery/`. `tools/fit-surgery-bed.py` fits the source model to the game's Bed: the bed itself as
long and as high, 1.1 times as wide, the tool table past the head, so the whole is a quarter longer. Then `tools/StructureImport`
([structures](structures.md), textures 1024, `collisionTriangles` 600) made the mesh, textures and collision. The record scales it by 0.99,
a tenth less than the Bed's 1.1, so that a patient lies on the mattress and not in it.
