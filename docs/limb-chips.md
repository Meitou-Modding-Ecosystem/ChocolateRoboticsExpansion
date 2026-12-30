# Limb chips

Chips that go into robotic limbs, this package's, the game's or another mod's. Code: `ChipData` (records 4010-4014 and 4034-4049), `LimbChips` (what a limb
holds), `ChipGrades` (the grades), `LimbChipSystem` (what chips do), `ChipInstall` (right-click, names, tooltips), `FastDodges`
(the dodges of leg Overclocks), `ChipWork`
(the work of installing), `LimbChoice` (the "which limb?" window), `ShockGlow` (the Shock Palm's glow).

A Standard chip:

| Chip | Limbs | What it does | Power core |
| --- | --- | --- | --- |
| Shock Palm | arms | each adds 15 stun to every unarmed hit; the hand glows blue | yes |
| Overclock | any | each adds 15%: in an arm to attack speed, past the game's own limit, in a leg to [dodge](#dodges) speed | yes |
| Reinforced Frame | any | that limb has 25% more health | no |
| Skill Chip: (skill) | any | +20 to one skill; of the same skill in two limbs only the better counts | no |

A chip takes 2 x 2 cells and never stacks: a number of its own in its mark keeps it apart even in a backpack that
stacks other items. A limb holds two chips, never two of the same kind, whatever their grades. A [limb bench](limb-bench.md) takes one out again.

## Grades

| Grade | Shock Palm | Overclock | Reinforced Frame | Skill Chip | Price | Found or sold | Made from Robotics |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Shoddy | 10 | 10% | 15% | +15 | 600 | 30% | 0 |
| Standard | 15 | 15% | 25% | +20 | 1,600 | 40% | 20 |
| High | 20 | 20% | 35% | +25 | 2,500 | 18% | 50 |
| Specialist | 25 | 25% | 45% | +30 | 4,500 | 9% | 75 |
| Masterwork | 30 | 30% | 55% | +35 | 11,000 | 3% | 95 |

Prices are in cats before a shop's markup, the same for every kind of chip. Each kind has one record for each grade, with its own picture. Vendor
lists and benches name only the Standard ones; `LimbChipSystem.Created` turns each new item into a graded one (`LimbChips.Become`) when it is found,
sold or made. A found limb's chips are graded too.

## Dodges

A dodge always plays at the same speed in the game, and mods are not asked about it. So `FastDodges` adds copies of every dodge technique in the data
phase, other mods' too, 10% to 60% faster in steps of 5, with ids `cre-dodge<percent>-<dodge>`. They are disabled, so nobody picks one by itself;
`LimbChipSystem.Defence` swaps a dodge for the copy that fits the leg chips. Against a slow blow it takes the fastest copy that still evades it: a
dodge that is over before the blow lands would not. A fighter who dodges faster strikes back sooner.

Kenshi's rules say who dodges: people who fight unarmed, or whose right arm is out, and anyone who breaks out of a stumble. Armed fighters block.

## Installing

Right-click a chip in the inventory. With one robotic limb that can take it, its owner starts installing the chip. With more, a window (`LimbChoice`) lists them,
each with its place and its chips: fitted right arm, left arm, right leg, left leg, then limbs carried in the inventory, ten at most and carried
limbs that read the same only once. A click on a limb starts the work; closing the window keeps it. A skill that a fitted limb already has goes
only into a carried limb. A message names the limb, or says why no limb can take the chip. The limb's tooltip lists its chips.

The work takes 10 seconds at normal game speed (`ChipWork.Seconds`), at a limb bench too: the limb's owner kneels with the first aid animation and a
bar "Installing chip". Only then does the chip go in, and the limb is repaired in full, its wear too, worn or carried. Another order, a fight, a
knock-out or a load before that calls it off: the chip stays in the inventory and the next try starts from nothing. More chips wait their turn.

In a shared game the window opens for every player of the clan whose character clicked the chip (the engine does not say which of them clicked),
and the first answer counts ([multiplayer](multiplayer.md)). A chip of a character nobody plays goes into the first limb of the list.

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
chips saved before 0.11.0 are Standard. A loose chip's grade is its record's, and its tag holds `~` and its own number, after the skill for a Skill
Chip; loose chips of 0.11.0 have the Standard record and the grade in the tag, which is still read. Never rename a
released code or record. The game saves the tags of carried items but not of fitted limbs, so `FittedChips` saves those by the wearer's lasting id
and puts them back the first time the wearer is seen after a load. The skill bonus is an engine modifier (key `chocolate.robotics.chips`), worked out again every 60 ticks and not saved.

The icons (from the boards in `tools/chip-boards/`) and the glow's dot are made with `tools/make-chip-icons.py`; the glow's particle system is `items/particles/cre_shock_palm.pu`.
