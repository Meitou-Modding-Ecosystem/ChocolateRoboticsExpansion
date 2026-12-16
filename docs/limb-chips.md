# Limb chips

Chips that go into robotic limbs, this package's, the game's or another mod's. Code: `ChipData` (records 4010-4014), `LimbChips` (what a limb
holds), `ChipGrades` (the grades), `LimbChipSystem` (what chips do), `ChipInstall` (right-click, names, tooltips), `LimbChoice` (the "which limb?"
window), `ShockGlow` (the Shock Palm's glow).

A Standard chip:

| Chip | Limbs | What it does | Price | Power core |
| --- | --- | --- | --- | --- |
| Shock Palm | arms | each adds 15 stun to every unarmed hit; the hand glows blue | 12,000 | yes |
| Overclock | arms | each adds 15% attack speed, past the game's own limit | 12,000 | yes |
| Reinforced Frame | any | that limb has 25% more health | 8,000 | no |
| Skill Chip: (skill) | any | +20 to one skill; of the same skill in two limbs only the better counts | 40,000 | no |

Prices are before a shop's markup. A limb holds two chips, never two of the same kind, whatever their grades. A [limb bench](limb-bench.md) takes one out again.

## Grades

| Grade | Shock Palm | Overclock | Reinforced Frame | Skill Chip | Price | Found or sold | Made from Robotics |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Shoddy | 10 | 10% | 15% | +15 | x0.5 | 30% | 0 |
| Standard | 15 | 15% | 25% | +20 | x1 | 40% | 20 |
| High | 20 | 20% | 35% | +25 | x1.75 | 18% | 50 |
| Specialist | 25 | 25% | 45% | +30 | x3 | 9% | 75 |
| Masterwork | 30 | 30% | 55% | +35 | x5 | 3% | 95 |

A chip is graded when it is found, sold, made or already in a found limb. Shops pay and ask by grade (`ITradePriceFilter`); outside a trade window the tooltip's
Value is still a Standard chip's, and the Grade line gives the factor. A name shows the grade
unless it is Standard.

## Installing

Right-click a chip in the inventory. With one robotic limb that can take it, the chip goes in at once. With more, a window (`LimbChoice`) lists them,
each with its place and its chips: fitted right arm, left arm, right leg, left leg, then limbs carried in the inventory, ten at most and carried
limbs that read the same only once. A click on a limb installs the chip; closing the window keeps it. A skill that a fitted limb already has goes
only into a carried limb. A message names the limb, or says why no limb can take the chip. The limb's tooltip lists its chips.

In co-op the window opens on the host's screen, also for a chip that a guest of the same faction clicked; a guest's chip with a faction of its own
goes into the first limb of the list.

## Where chips come from

- Loot of ancient labs, libraries, hi-tech junk and armouries, and the two better robotics vendor lists (`ChipData.Stock`). Skill Chips are the
  rarest and only the best robotics shops sell them.
- Limbs with chips already in them: 8% of the limbs found as loot, 3% of those in shops; a quarter of these have a second chip. A quarter of the
  chips are skill chips. Any limb can have them, a cheap one too.
- The research Limb Upgrade Chips (tech level 5, 2 AI Cores, 18 hours, after Skeleton Arms) lets the limb benches make the three plain chips.
  Skill Chips cannot be made yet.

## Skill Chips

There is one Skill Chip record. The skill is a mark on the item, drawn when the item is made from every skill of the game and every skill that a mod
registers (`ModSkills`), so a new mod's skills get chips without a change here. A Skill Chip without a skill (given by a debug menu) draws one at
the first right-click and is installed at the second.

## Power

With the setting **Exoskeletons and chips need power cores** on, each Shock Palm and Overclock of a player's character drains a carried
[power core](exoskeletons.md#power-cores) at a suit's rate: 5 days on a full core for a limb up to Standard, a day more for each grade above it.
Without a charged core they do nothing. Other people's chips need no core.

## Saves

The codes of a limb's chips are the item's mod tag (`shock`, `overclock`, `frame`, `s:<skill>`, `m:<mod skill id>`, joined by `|`), each followed by `#` and the grade's number (1 Shoddy to 5 Masterwork) unless it is Standard, so
chips saved before 0.11.0 are Standard. A loose plain chip has a tag only when it is not Standard. Never rename a
released code or record. The game saves the tags of carried items but not of fitted limbs, so `FittedChips` saves those by the wearer's lasting id
and puts them back the first time the wearer is seen after a load. The skill bonus is an engine modifier (key `chocolate.robotics.chips`), worked out again every 60 ticks and not saved.

The icons and the glow's dot are made with `tools/make-chip-icons.py`; the glow's particle system is `items/particles/cre_shock_palm.pu`.
