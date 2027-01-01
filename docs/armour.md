# Armour from 3D models

Worn armour is made with [Blendshi](https://github.com/Meitou-Modding-Ecosystem/Blendshi), a Blender extension: its Kenshi tab puts the game's
man in a Blender file and binds each piece to his skeleton ([Blendshi's guide](https://github.com/Meitou-Modding-Ecosystem/Blendshi/blob/beta/docs/guide.md)).
`tools\Import-Armour.ps1` then turns the bound pieces into the item's files for the game, with the newest Blendshi, without opening Blender.

## Before you start

- Blender 4.2 or newer, git, and Kenshi installed. Blendshi finds Kenshi through `KENSHI_PATH`, Steam or GOG.
- The Blendshi extension in Blender, for the Kenshi tab ([Blendshi's README, "Install"](https://github.com/Meitou-Modding-Ecosystem/Blendshi#install)). The import script needs no extension: it uses a clone of
  Blendshi beside this repo (`..\Blendshi`), cloned on the first run and pulled to Blendshi's newest `beta` on every run.
- A rig file with the pieces bound (Blendshi's guide, "The steps", 1 to 6), saved.

## Import an item

One run makes one item from the pieces named in `-Pieces` (every bound piece in the file without it). Set the folders once per PowerShell
window:

```powershell
$Rig   = "$env:USERPROFILE\Documents\Armour\plate\armour-rig.blend"
$Items = "MyMod\items\plate"
powershell -ExecutionPolicy Bypass -File tools\Import-Armour.ps1 -Blend $Rig -Item mymod_plate_cuirass -Out $Items -Pieces cuirass,pauldrons
powershell -ExecutionPolicy Bypass -File tools\Import-Armour.ps1 -Blend $Rig -Item mymod_plate_helm -Out $Items -Pieces helm
```

Each run writes `<Item>_male.mesh`, `<Item>_female.mesh`, `<Item>_d.dds` and `<Item>_n.dds` into `-Out`, prints each piece's `hide body`
list, and fails if Blender wrote nothing.

| Option | Default | Meaning |
| --- | --- | --- |
| `-Pieces` | every bound piece | the objects that make up the item |
| `-Size` | `2048` | the most pixels a side of the item's texture: `512`, `1024`, `2048` or `4096` |
| `-Glow`, `-GlowAlpha` | `none`, `170` | green glass that glows: `lenses` or `vials` (Blendshi's guide, "Glowing glass") |
| `-Kenshi` | found by Blendshi | the Kenshi folder |
| `-Blender` | newest under Program Files | `blender.exe` |
| `-Blendshi`, `-NoUpdate` | `..\Blendshi`, pulled | another checkout, used as it is with `-NoUpdate` |
| `-Branch` | `beta` | the Blendshi branch to pull |
| `-DryRun` | | print Blender's command line and run nothing |

A Blendshi clone with local changes is used as it is and not pulled.

## The item's records

In the mod's data phase add, per item, a `MATERIAL_SPECS_CLOTHING` record naming `texture map` (`_d.dds`) and `normal map` (`_n.dds`), and an
`ARMOUR` record naming `mesh` (`_male.mesh`), `mesh female` (`_female.mesh`), that material and its `slot`. Paths are
`.\mods\<Mod>\items\<folder>\<Item>_male.mesh`. Slot numbers and hiding the body under the armour: Blendshi's guide, "Slots" and "Hiding the
body". `dotnet run --project Play` deploys the `items` folder with the mod ([play.md](play.md)).
