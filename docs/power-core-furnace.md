# Power core furnace

`PowerCoreFurnace` (records 4024 to 4031, charging) and `FurnaceControls` (menu rows, panel bar, drawn core).

- In the build menu under `POWER`, indoors and outdoors: 6 Iron Plates, 3 Copper, 4 Electrical Components. Unlocked by the research **Power Core
  Furnace** (tech level 3, 2 Engineering Research, after Fuel Generator Theory), which exists only with the setting "Exoskeletons and chips need
  power cores" on.
- It holds 10 Fuel and one power core. An empty core takes 8 game hours and 2 fuel, so a full load charges five. A partly
  drained core charges on from what it has, for its share of both, and can be taken out at any charge.
  Out of fuel it stops and goes on once there is some. With no core, or a full one, it burns nothing.
- Right-click: **Put In Power Core** takes the emptiest core the selected characters carry, **Take Out Power Core** gives it to the first with
  room. Both reach as far as the game's own item moves between your buildings and characters. Only the furnace's own clan sees the rows and moves
  its core ([multiplayer](multiplayer.md)). The panel shows the core's charge.
- Fuel goes in through the Inventory row, or a worker on Auto-Haul brings it.

To the game it is a fuel generator with a power output of 0: workers fill it and the engine burns nothing in it. The core lies in the building's
own storage (2 x 3, one core), so the game saves it with its charge. The game's window for such a building shows only the fuel.

The model is in `ChocolateRoboticsExpansion/items/furnace/`, made by `tools/StructureImport` ([structures](structures.md), textures 1024,
`collisionTriangles` 600) at its own size. The frame draws the core on the rim of the socket: record 4029 is the core as a building, which no
research unlocks.
