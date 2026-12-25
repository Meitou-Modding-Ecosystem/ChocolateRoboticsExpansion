# Multiplayer

Every clan in a shared game (Meitou's Clans) uses surgery, the power core furnace, the limb bench and limb chips as a single player does, on its
own people and buildings only. On a joined player's game the mod's systems do not run: orders cross to the server as commands and what the
interface shows crosses back in the snapshot.

## Commands

`Network/Commands.cs` registers every command the interface sends (`RegisterCommand`, API 9), each with its codec and the check a server runs on
one a joined player sends. The systems check the same again for every command, the host's included: the sender is the seat the command came
from (`World.Players.SeatOf`), never the host's faction.

| Command | Taken when |
| --- | --- |
| `operate` | the surgeon, the patient and the prosthetic's carrier are all of the sender's clan |
| `move-core`, `customize-limbs` | the building is the sender's clan's and every named character is of that clan |
| `limb-slot`, `choose-limb` | the window or question is the sender's (below) |

## Views

`Network/Views.cs` registers each view the interface reads (`RegisterSnapshotExtra`). Each holds every clan's; the interface shows only the
viewer's (`WorldSnapshot.Viewer`):

- `SurgeryViews`: the patients on the tables, each with its clan, the surgeons and prosthetics of that clan; the menus list the viewer's clan's.
- `FurnaceViews`: every finished furnace with its owner. Every game draws the cores; only the owner gets the rows.
- `LimbConsole.Views`: the limb window open on each seat. It opens on the screen of the seat that gave the order, and only that seat clicks it.
  Closing the window tells the server, which forgets it.
- `LimbChoice.Questions`: the questions waiting for an answer, each asked of one seat (from the limb bench) or of every seat of a clan (a chip
  clicked in an inventory, as the engine does not say which seat clicked it); only a seat it was asked of answers.
- `ShockArms`: the arms whose Shock Palm works, which every game lights.

Messages go to the clan they are about (`Network/Clans.cs`): a refused order to the sender's clan, a character's news to its clan.
