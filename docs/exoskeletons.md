# Exoskeletons, power cores and slots

The mod's own additions to the packaged items ([catalogue](catalogue.md)). Records: `UpgradeData` (numbers 4000-4999), added in the data phase after
the catalogue's.

## Working exoskeletons

Setting **Working exoskeletons** (on by default), `ExoskeletonSystem`. A worn KLR Exoskeleton legs, TOP BETA or full Exoskeleton BETA (this
package's or the original mod's), a [Crazaku Storm Raider Cuirass](armour-models.md#crazaku-storm-raider-armour), a Powered Spike Cuirass or a
[Rocket Plate Cuirass](armour-models.md#rocket-plate-armour) gives its wearer:

- +20% carrying capacity;
- +2 strength per level of quality: Prototype 2, Shoddy 4, Standard 6, High 8, Specialist 10, Masterwork 12;
- the Rocket Plate Cuirass only: 10 more strength and 10 athletics (`RocketBonus`);
- the Crazaku Storm Raider Cuirass only: melee defence by its own quality (`DefenceOf`): Prototype 6, Shoddy 10, Standard 14, High 18, Specialist 21,
  Masterwork 25; 10 swimming, with the race's swimming speed multiplier x1.1 (`SwimmingBonus`, `SwimmingFactor`); and with the Crazaku
  Storm Raider Boots worn, the dodge they take (`BootsDodge`: their `dodge mult`, a multiplier of its inverse on dodge).

A working **powered armour** cuirass (Crazaku Storm Raider, Berserker, Rocket Plate, Hatamoto, Chosen Plate, Holy Redeemer or Unholy Defiler) also carries the armour: the worn
pieces of those sets add their own weight to the carrying capacity, and what they take from running and from the speed of attacks and blocks is given
back. Bonuses and penalties written on their records stay. The KLR Exoskeletons do not do this.

It works for everyone who wears one. Two suits do not add up: the better one counts. Each character is looked at every 60 ticks, so putting one on or
taking it off shows within a few seconds. The bonuses are engine modifiers (key `chocolate.robotics.exoskeleton`) and are never saved.

## Tooltips

`ArmourTips`. The game's own tooltip rows show what an item's record holds: resistances, coverage, the skill effects (its penalties too). What our
systems give is added under them, in the item's own quality: a suit's strength, carrying capacity and own extras, with "needs a charged power core" when
that setting is on, and nothing with **Working exoskeletons** off; for the Storm Raider Boots, what a working Storm Raider cuirass gives them; for the Rocket Pack, what it does while it has fuel, its boost, how fast it burns
fuel and the days left. The game keeps 8 such lines for all mods together, so new abilities should share a line where they can.

## Power cores

Setting **Exoskeletons and chips need power cores** (off by default; for chips see [limb chips](limb-chips.md#power)). The player's suits then work only while the wearer carries a charged Exosuit Power Core
(inventory or backpack).

- A full core lasts 5 game days in a suit up to Standard, 6 in High, 7 in Specialist, 8 in Masterwork. The emptiest charged core is used first, and
  only while a suit is worn.
- An empty core stays in the inventory, worth nothing, until a [furnace](power-core-furnace.md) charges it or it is thrown away. When the last one runs out, a message says whose suit stopped.
- Other people's suits need no core.
- 8,000 cats before a shop's markup (the record's `value` makes up for the game's price factor for plain items); a partly used core is worth its
  share.
- Where: `UpgradeData.Stock`, weights in the game's own vendor lists (ancient labs, libraries, hi-tech junk, armouries; construction goods and the
  two better robotics lists). They are made while the game data loads, so a change of the setting reaches ruins and shops at the next start.
- The core's record always exists, so a save that holds one loads with the setting off.

The model is in `ChocolateRoboticsExpansion/items/core/`, the icon in `items/icons/`. The mesh and textures were made with `tools/StructureImport`
([structures](structures.md) "Item models", size 0.35, textures 512); the icon with `tools/make-core-icon.py`.

## Slots

`EquipmentSlots`, under the character window's information box:

| Item | Section | FCS `slot` |
| --- | --- | --- |
| Robotic eye | `cre_neck`, or the neck slot of another mod | 11 |
| KLR Exohands, Steady Exohands | `cre_exohands` | 8141 |
| Stealth Exoboots, Scout Exoboots | `cre_exoboots` | 8142 |

The change applies to the original mod's copy of these items too. The neck slot is left to Extra Inventory Sections, The Wasteland Remembers (when
its code runs: the game still loads the data of a mod whose code it refuses) and any mod that took it first. Section names and slot numbers never change once released: saves hold the sections.
