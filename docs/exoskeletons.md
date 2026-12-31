# Exoskeletons, power cores and slots

The mod's own additions to the packaged items ([catalogue](catalogue.md)). Records: `UpgradeData` (numbers 4000-4999), added in the data phase after
the catalogue's.

## Working exoskeletons

Setting **Working exoskeletons** (on by default), `ExoskeletonSystem`. A worn KLR Exoskeleton legs, TOP BETA or full Exoskeleton BETA (this
package's or the original mod's), a [Crazaku Storm Raider Cuirass](armour-models.md#crazaku-storm-raider-armour), a Powered Spike Cuirass or a
[Rocket Plate Cuirass](armour-models.md#rocket-plate-armour) gives its wearer:

- +20% carrying capacity and +2 strength per level of quality (Prototype 2 up to Masterwork 12) for a KLR Exoskeleton;
- what the [balance table](#balance) says for a powered armour cuirass: each worn piece's strength, by the cuirass's quality, and its carrying
  capacity, multiplied together;
- the Crazaku Storm Raider Cuirass also 10 swimming, with the race's swimming speed multiplier x1.1 (`SwimmingBonus`, `SwimmingFactor`).

A working **powered armour** cuirass (Crazaku Storm Raider, Berserker, Rocket Plate, Hatamoto, Chosen Plate, Holy Redeemer or Unholy Defiler) also
gives back what the armour's weight class takes from the set's running and from the speed of attacks and blocks. Bonuses and penalties written on
the pieces stay. The KLR Exoskeletons do not do this.

## Balance

Every number of every armour piece and of the Rocket Pack is one row of `ArmourBalance`, taken from the balance table
(docs/balance/power-armour.html). Where each column goes:

| Columns | Where they are applied |
| --- | --- |
| Coverage, cut to stun, attack, martial arts, dexterity, dodge, crossbows, perception, attack damage, assassination, combat speed, price, a loss of defence | The ARMOUR record's own fields, so the game's tooltip shows them. |
| Cut, blunt and harpoon resistance, stealth, weight | `ArmourStatsPatch`, a Harmony patch: the game would work them out from the material and weight class. Resistances are evenly spaced from the Prototype's value to the Masterwork's; stealth is the same at every grade. |
| A gain of melee defence (by the piece's quality), athletics, indoors | `ArmourBonusSystem`, while the piece is worn, powered or not. **Indoors** is added to melee attack, melee defence and martial arts inside a building. |
| Strength, carrying capacity | `ExoskeletonSystem`, while a powered armour cuirass is worn and powered. |

Materials and bench hours follow from coverage, as the game works them out.

## Abilities

A working cuirass (with a charged power core when that setting is on) also does this. The first row needs the cuirass alone; the others need the
set's greaves worn with it (`ArmourSets`). Helms and boots are not needed, as some races cannot wear them.

No ability harms the wearer or their own side: nothing that staggers, doubles damage or stops a block works on a character of the wearer's
faction.

| Set | Ability |
| --- | --- |
| Every one: Crazaku Storm Raider, Berserker, Rocket Plate, Hatamoto, Chosen Plate, Holy Redeemer, Unholy Defiler | Hits never stagger or knock the wearer back, and a blow's extra stun is taken off (`CuirassBracing`). |
| Crazaku Storm Raider | A blow of an attacker that the wearer blocks, or that does under half a point of damage after armour, staggers the attacker 10% of the time. |
| Hatamoto | An attack that lands has a 10% chance to stagger every enemy within 2 m of the wearer. |
| Holy Redeemer | A downed, living squadmember within 10 m has every part under 10 health brought up to 10 over 20 s. Once a minute. |
| Unholy Defiler | When an enemy within 10 m is knocked out, the wearer's worst part gains 10 health. Once a minute. |
| Berserker | The next attack that lands does twice the damage and lands on every other enemy within 1 m of the struck one too. The next one is ready 30 s after it. A miss or a block does not use it up, and allies are never hit. |
| Chosen Plate | No block stops the wearer's blows. A defender who would block dodges instead as often as their dodge allows. |

The abilities are `CuirassAbilitySystem` and `SetHealingSystem`; the engine has no call to stagger a character or
to fail a block, so it reaches the game's stagger by reflection and drops the block with a Harmony patch (`UnblockablePatch`). A strike's readiness is
not saved.

## Weight

Every piece of those sets, the Rocket Pack included, **weighs nothing while worn** and powered, with or without the set's cuirass. Carried in the
inventory or a bag it weighs what its record says, as does whatever the pack holds. It is out of the encumbrance factor and the inventory window's
Total Weight (`WeightlessPatch`, a Harmony patch of `Inventory.ContentWeight`: the engine has no hook for weight by who wears the item).

It works for everyone who wears one. Two suits do not add up: the better one counts. Each character is looked at every 60 ticks, so putting one on or
taking it off shows within a few seconds. The bonuses are engine modifiers (key `chocolate.robotics.exoskeleton`) and are never saved.

## Tooltips

`ArmourTips`. The game's own tooltip rows show what an item's record holds: resistances, coverage, the skill effects (its penalties too). What our
systems give is added under them, in the item's own quality: a suit's strength, carrying capacity and own extras, a piece's bonuses the record cannot hold, with "needs a charged power core" when
that setting is on (the other armour pieces show that line alone), and nothing with **Working exoskeletons** off; for the Rocket Pack, what it does while it has fuel, its boost, how fast it burns
fuel and the days left. The game keeps 8 such lines for all mods together, so new abilities should share a line where they can.

## Power cores

Setting **Exoskeletons and chips need power cores** (off by default; for chips see [limb chips](limb-chips.md#power)). The player's suits and
powered armour pieces then work only while the wearer carries a charged Exosuit Power Core (inventory or backpack). With the setting off they are
always powered.

- Powered armour (any piece) without a charged core costs its wearer 10 dexterity, 20 athletics (neither below 1) and leaves 0.9 of combat speed,
  once however many pieces, and weighs its full weight. A KLR Exoskeleton without one only stops giving its bonuses.
- A full core lasts 5 game days up to Standard, 6 in High, 7 in Specialist, 8 in Masterwork, by the best suit or piece worn. The emptiest charged core
  is used first, one rate per wearer however many pieces, and only while something that needs it is worn. The dead drain none.
- An empty core stays in the inventory, worth nothing, until a [furnace](power-core-furnace.md) charges it or it is thrown away. When the last one runs out, a message says whose suit stopped.
- Other people's suits and armour need no core.
- Both this and **Working exoskeletons** are server-wide: on a multiplayer game the host's or server's values rule, and a change takes effect at once.
  With **Working exoskeletons** off, suits and armour do nothing: no bonuses, no weight relief and no penalty.
- 8,000 cats before a shop's markup (the record's `value` makes up for the game's price factor for plain items); a partly used core is worth its
  share.
- Where: `UpgradeData.Stock`, weights in the game's own vendor lists (ancient labs, libraries, hi-tech junk, armouries; construction goods and the
  two better robotics lists). They are there whatever the setting, as is the furnace research: the game data is loaded before a player joins a
  host, and a host and a player whose data differ cannot play together.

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
its code runs: the game still loads the data of a mod whose code it refuses) and any mod that took it first. With Extra Inventory Sections
running, `CharacterWindow` makes the character window taller and puts its slots and these in a row below, since its places lie on these. Section names and slot numbers never change once released: saves hold the sections.
