# Customizing limbs at a limb bench

`LimbBench` (the right-click row, the rules, the skill check), `LimbConsole` (the window) and `LimbChoice` (the list of choices, shared with
[limb chips](limb-chips.md)).

- Benches: every building whose functionality is in `ChipData.Benches`: the game's Skeleton Limb Bench and the Adamantium Limb Bench, this package's
  or Age of Ashtron's. It must be finished and the player's own. It needs no power and no worker.
- Select people and right-click the bench: **Customize Limbs** shows one person's robotic limbs, worn ones first, then carried ones, eight at most,
  each with its two chip slots. **Next person** is there when more of the selected people have limbs. It reaches as far as the furnace's rows: 1000
  units.
- A click on an empty slot lists the chips that fit and that the selected people near the bench carry. A click on a chip offers to take it out or
  swap it. The rules of [limb chips](limb-chips.md) hold: never two of the same in one limb, and a skill counts once on worn limbs.
- The limb's owner puts a chip in with the [10 seconds of work](limb-chips.md#installing) of a right click; the slot reads "Installing..." until then.
  In a swap the old chip stays in until the new one is ready. Taking a chip out is instant.
- A chip that comes out, also in a swap, may break: 60% without skill, 1% less for each point of Robotics, never under 2%. The best Robotics among
  the selected people near the bench counts, after injuries and hunger. Whole, the chip goes to whoever has the limb, a Skill Chip with its skill.
  With no room for it nothing happens. The limb is never harmed.
- A bench is used only by its own clan's people. The window opens on the screen of the player who gave the order, and only they can click it
  ([multiplayer](multiplayer.md)).

Record numbers 4032 and 4033 were used by a separate workbench in beta builds only; leave them free.
