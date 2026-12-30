# Catalogue

Chocolate Robotics Expansion carries the cybernetics of several community mods in one package. Each source mod is a **package**:
`ChocolateRoboticsExpansion/Catalogue/<key>.json` (its records and its changes to the game's records) and
`ChocolateRoboticsExpansion/items/<key>/` (its models, renamed `cre_<key>_<file>`). Icons of every package go in `items/icons/`, the one folder of
a mod's `items` the game looks for them in (by bare name). The mod embeds the JSON and makes the records in the data
phase (`RoboticsMod.EditData`, `RoboticsData.Build`); the shipped `ChocolateRoboticsExpansion.mod` is empty.

| Key | Source | Workshop | Record numbers |
| --- | --- | --- | --- |
| `vre` | Vanilla Robotics Expansion | 3801026894 | 0-999 (the source's own numbers) |
| `uwe` | Universal Wasteland Expansion: Hive prosthetics, crab limbs and their research, its icons and stats for the game's limbs | 2142406806 | 1000-1999 |
| `ash` | Age of Ashtron: ASH-W and ASH-X limbs, Adamantium Robotics research and limb bench | 1753113694 | 2000-2999 |
| `bionic` | Bionic Arm: FSA, HH FSA and BR arms and legs with their research | 3728710776 | 3000-3999 (the source's own numbers) |

Numbers 4000-4999 are the mod's own records ([exoskeletons](exoskeletons.md), [limb chips](limb-chips.md)).

A record's string id is `<number>-ChocolateRoboticsExpansion.mod`. Numbers never change once released: saves hold them. A new package gets the
next free block of 1000 (`firstId`).

## Translations

The mod shows its text in every language Kenshi ships ([GutenStructure docs/translations.md](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/translations.md)):
`ChocolateRoboticsExpansion/Locale/<code>.json` maps each English text to its translation. A package record a player reads (limb, armour,
research, building) gets its name and description from the game's language's catalogue in the data phase (`RoboticsData.Translate`); looks,
vendor lists and bench workings keep their English. A record taken from an installed source mod keeps that mod's text. After an import that
changes a name or description, add the new text to all nine catalogues: `TextTests` fails until they have it.

## Conflicts

Each package record lists `match`: the string ids of the same record in the source mod and in other mods that copy it. While the data loads:

- A record with a loaded match is not added; the loaded one is used in its place (references to it, vendor lists, research), so the other
  mod's stats are what players get. A change to a vendor list or bench leaves out such records: their own mod places them.
- A record with no loaded match is added as ours, so a partly installed or older source still gets the rest. A record carried by several
  mods (UWE's crab limbs, also in HTD Crab Raider and FU Crab Raiders) matches all their copies; the first one found is used.
- A package's changes to the game's own values (UWE's icons and stats for the vanilla limbs) apply only while its source file (`sourceFile`)
  is not loaded, or the player chose ours; while it is loaded, its own changes stand.
- The player's **Use ours over &lt;source&gt;** switch (`RoboticsSettings.UseOurs<Key>`, Settings > Mods) adds ours even when a match is loaded, and
  moves every vendor list, bench, research, character and squad reference from the other copy to ours. The other mod's records stay loaded,
  so its saves keep working. The data phase has no settings object, so it reads the saved value from `meitou.user.json`; a change takes effect
  at the next start.

## Placements

`Placements` (data phase, after the catalogue) puts items where no source does. It uses whichever copy of an item is loaded, ours or another mod's.

- Shops: Thief's Arm (left) and Steady Arm (right) in the best and the middling robotics shops, at the weights of the game's own for the other side;
  Steady Exohands and Robotic eye in the best ones.
- Limbs (`robot limbs`, each limb rolled apart): 3% hive limbs at level 40 on Soldier Drones, Royal Soldier Drones and the three Droneguards; 2% KLR
  Series, Humanlike KLR and Industrial Lifter limbs at level 50 on Tech Hunters and mercenaries. A character another mod gave limbs is left alone.
- On purpose nowhere: the Tentacle Arm (unfinished). Bionic and ASH limbs are only in shops and ruins.

## Importing

`tools/CatalogueImport` writes a package from an installed source mod as `tools/CatalogueImport/specs/<key>.json` says:

```powershell
dotnet run --project tools\CatalogueImport -- tools\CatalogueImport\specs\vre.json
```

It reads the Kenshi install and the Workshop folder (Steam's default paths; `--kenshi`, `--workshop` and `--repo` move them). A spec names the
source data file (`mod`, below the Workshop content folder), the records to keep (`include`, in order; empty for every record the file adds),
records to leave out (`skip`), extra `match` ids per record (references to those copies become references to the kept record), the
game's records whose changed values to carry as well as their references (`fieldEdits`), references to add to the game's records, or to a kept record, that the source does not (`addEdits`), `firstId`, and `keepNumbers` (number records by the source's own numbers). The tool
copies every file a kept record names that the source mod ships, keeps paths to the game's own files, writes `@N` for references between kept
records, and keeps the source's changes to the game's records cut down to references to kept records. It replaces the package's `items/<key>/`
folder and its icons.

`bionic` adds the right Bionic Arm BR to its research, which in the source unlocks only the left one.

`vre` skips the source's records 26 to 28: unfinished drafts that nothing sells or researches, two naming models the mod does not ship.

`uwe` keeps the Hive Prosthetics limbs, the five crab limbs with their three materials and the Crab Limb Technology research, and its changes to the 20 vanilla limbs. Its other cybernetics are stumps for its races, which stay with UWE. UWE makes these limbs at benches of its own, so ours go to the Skeleton Limb Bench (`addEdits`). A crab person's `robot limbs` keep UWE's entries for the natural limb (v0 below 0): without them every one would have metal in each limb.

`ash` keeps only the cybernetics: the race, its armour and its towns stay with Age of Ashtron, so its three vendor lists come along but only that mod's towns use them. Without that mod the best robotics vendors sell the ASH-W and ASH-X limbs and the blueprint-only Adamantium Robotics research instead (`addEdits`, this package's own placement). FU (Crab Raiders) has no package: its only cybernetics are HTD's crab hands, which `uwe` matches.

## The wiki

The [Kenshi Wiki](https://kenshiwiki.com/mods/chocolate-robotics-expansion) shows the mod's records in its data viewer. The shipped `.mod` is
empty, so `tools/WikiExport` writes the records the data phase makes over the base game alone (every package as ours, the faster dodge copies
left out) as a `.mod` the wiki's build reads:

```powershell
dotnet run --project tools\WikiExport -- "C:\Program Files (x86)\Steam\steamapps\common\Kenshi\data" ChocolateRoboticsExpansion.mod
```

Then add it to the wiki as its docs/fcs-viewer.md "Mods" says, drawing the pictures from an install whose `mods\ChocolateRoboticsExpansion`
holds a release's `items` and this file. Run it again when a release changes the records.
