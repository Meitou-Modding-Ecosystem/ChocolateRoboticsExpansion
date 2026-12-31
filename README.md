# Chocolate Robotics Expansion

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod: the robotics and cybernetics of the Kenshi modding
community's mods in one package, for Meitou only. GPL-3.0-or-later for the code; the models and item data are their authors' work, used with
permission ([CREDITS.md](CREDITS.md)).

- **Power armour: every set's stats and abilities, with pictures: [docs/power-armour.md](docs/power-armour.md).**
- What it carries and how it stays out of the way of the same mods when they are installed too: [docs/catalogue.md](docs/catalogue.md).
- What it adds of its own (working exoskeletons, power cores, equipment slots): [docs/exoskeletons.md](docs/exoskeletons.md).
- The chips that go into robotic limbs: [docs/limb-chips.md](docs/limb-chips.md).
- Customizing limbs at a limb bench: [docs/limb-bench.md](docs/limb-bench.md).
- Making a prosthetic arm from a model, and the Tentacle Arm: [docs/limb-models.md](docs/limb-models.md).
- Making worn armour from models, and the Crazaku Storm Raider armour: [docs/armour-models.md](docs/armour-models.md).
- The surgical table and elective surgery: [docs/surgery.md](docs/surgery.md).
- The power core furnace: [docs/power-core-furnace.md](docs/power-core-furnace.md).
- Its loading screen picture, and switching it off: [docs/loading-screens.md](docs/loading-screens.md).
- How it works for every clan in a shared game: [docs/multiplayer.md](docs/multiplayer.md).
- Build and run locally with Visual Studio, VS Code or the terminal (this repo's engine or the installed launcher, deployed to the game): [docs/play.md](docs/play.md).
- Setting up the repos on your machine: [docs/local-development.md](docs/local-development.md).
- Instructing agents on a change that spans repos: [docs/agents-across-repos.md](docs/agents-across-repos.md).
- Agent rules for the engine pin, versions, CI and releases: [CLAUDE.md](CLAUDE.md) (same as `AGENTS.md`); step-by-step procedures:
  `.claude/skills/meitou-engine-release`.
- Checking a built mod against the newest Meitou release (CI does it on every PR): [docs/refcheck.md](docs/refcheck.md).
- Publishing the mod to the Steam Workshop for the first time, then on every release: [docs/steam-workshop.md](docs/steam-workshop.md).

## Numbers

Block 5500-5599 ([mod number blocks](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/numbers.md)); `NumbersTests` checks this
section.

| Number | Pool | Use |
| --- | --- | --- |
| 5500 | Task type | Operating on a patient (`SurgerySystem.Row`) |
| 5501 | Task type | Installing a chip (`ChipWork.Row`) |

## Equipment slots

Primary equipment slot numbers are claimed among every loaded mod like the numbers above, listed in GutenStructure's registry
([equipment slots](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/numbers.md#equipment-slots)); `EquipmentSlotTests` checks
this section. The neck slot (11) is the game's own and is added only when no other mod adds it.

| Slot | Section | Use |
| --- | --- | --- |
| 8141 | `cre_exohands` | Exohands (`EquipmentSlots.Hands`) |
| 8142 | `cre_exoboots` | Exoboots (`EquipmentSlots.Boots`) |

## Layout

- `engine/`: MeitouClient as a git submodule, pinned to the engine commit the mod builds against. `git pull` does not move it: after
  every pull run `powershell -ExecutionPolicy Bypass -File tools\Update-Local.ps1 -Clean -Build`
  ([keep clones current](docs/local-development.md#keep-clones-current)).
- `ChocolateRoboticsExpansion/`: the mod's project, its `Catalogue/` and `items/` ([docs/catalogue.md](docs/catalogue.md)), `Locale/` (its translations, [docs/catalogue.md](docs/catalogue.md#translations)), `meitou.json` and `changes.json` (the What's new list, newest first). `ChocolateRoboticsExpansion.Tests/`: its tests (synthetic worlds, no game install needed).
  `<Mod>.Data/` (optional): a generator that writes `<Mod>.mod` from the installed game. `<Mod>/Structures/` (optional): `.glb` models
  imported as buildable structures on deploy ([docs/structures.md](docs/structures.md)).
- `meitou.lock.json`: the framework releases the mods build against
  ([framework lock](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/framework-lock.md)); the Framework update workflow moves it
  to new releases and merges when CI passes ([framework update](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/framework-update.md)).
- `Play/`: one-click build, deploy and run.
- `tools/`: `CatalogueImport/`, the catalogue import ([docs/catalogue.md](docs/catalogue.md#importing)); `WikiExport/`, the records for the Kenshi Wiki ([docs/catalogue.md](docs/catalogue.md#the-wiki)); `make-core-icon.py`, the power core's icon; `make-chip-icons.py`, the limb chips' icons; `Update-Local.ps1`, the local pull and engine-pin check ([keep clones current](docs/local-development.md#keep-clones-current));
  `Switch-Engine.ps1` and `Use-ForkEngine.ps1`, local engine switching ([play every mod on the fork](docs/local-development.md#play-every-mod-on-the-fork));
  `refcheck.sh` and `RefCheck/`, the engine-reference check ([docs/refcheck.md](docs/refcheck.md)); `Import-Armour.ps1`, worn armour from a Blender rig file with the newest Blendshi ([docs/armour.md](docs/armour.md)); `ArmourImport/`, the fit specs, part maps and the older hand weight painting ([docs/armour-models.md](docs/armour-models.md)); `LimbImport/`, the prosthetic arm import ([docs/limb-models.md](docs/limb-models.md)); `StructureImport/`, the model import ([docs/structures.md](docs/structures.md)); `model-info.py` and `prepare-model.py`,
  model checks and texture shrinking ([docs/model-prep.md](docs/model-prep.md)).
- `Directory.Build.props` imports the engine's, so mods build with the game's settings (warnings are errors).
- `Directory.Build.rsp` stamps the engine references as the oldest Meitou release the mods support, equal to each `gameVersion` floor: the
  game refuses a mod referencing a newer engine stamp, and the submodule builds `1.0.0.0`
  ([versioning](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/versioning.md)). The Meitou compatibility workflow checks the
  mods daily against new Meitou releases ([meitou compat](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/meitou-compat.md)).

## Branches

PRs into `beta`; CI (build and tests) must pass. `beta` is promoted to `main` once tested in play, and production goes through a PR to
`release`. Each merge into `release` tags it `<slug>-v<version>` and publishes the mod's zip (`.github/workflows/release.yml`) unless that
tag exists; `tools\Tag-Release.ps1` is the manual fallback.

- A new repo gets only `beta` from the template; its first push runs `.github/workflows/branches.yml`, which creates `main` and `release`
  from `beta` (without publishing anything). Run it by hand (Actions > Permanent branches) if a branch is ever missing.
- New-repository branch protections and permanent beta/main/release reviews: [docs/branch-policy.md](docs/branch-policy.md). Templates copy source; GutenStructure applies settings through reconciliation.
