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

## Operating

`SurgerySystem` (the operation), `SurgeryNumbers`, `SurgeryRecovery` and `SurgeryControls` (menu rows, panel line).

The patient, one of the player's people, lies on the table. Select someone else of the same clan and right-click the patient or the table (in a
shared game each clan operates only on its own people, with its own surgeons and prosthetics, [multiplayer](multiplayer.md)):

- **Fit (prosthetic)**: the limb comes off and the prosthetic goes on in its place. One row for each prosthetic that the patient's clan's people within 300
  units carry, for a limb that is still there.
- **Amputate (limb) (risk)**: the limb comes off and a treated stump stays. The patient's Limbs window fits a prosthetic on a stump, as always.

With several selected, the one with the best skill operates. The surgeon walks to the side of the bed and works there under an "Operating" bar. It is
an order: another order, a fight or a knock-out calls it off, with nothing done to the patient. So does a save loaded in the middle of it.

### Numbers

The skill is Medic, or Robotics on a robot, after injuries and hunger. Between the ends it goes in a straight line, and above 100 it stays.

| | Skill 0 | Skill 100 | Botched |
| --- | --- | --- | --- |
| Risk of botching | 60%, less 1% a point | 2% (from 58 on) | |
| Time | 1.5 hours | 0.5 hours | the same |
| Blood lost (none for a robot) | 30 | 5 | twice that, and an open wound |
| Recovery | 48 hours | 12 hours | twice that |

A botched operation still takes the limb: the stump is raw and bleeds until someone treats it, and the prosthetic stays with its owner. The surgeon
gains the XP of giving first aid for as long as the operation takes.

### Recovery

Until it has passed, Strength, Dexterity, Athletics, Melee Attack, Melee Defence and Dodge are 30% lower, and the character panel shows
"Recovering" with the hours left. It passes twice as fast in a bed, the table included. After a second operation the longer of the two counts. Saved by
lasting id.

The engine API is `LimbSurgery`. A lost leg knocks out someone who stands, which the engine also takes a patient in bed for, so the patient is kept
low (`StayingLow`) for the tick of the cut and stays on the table.
