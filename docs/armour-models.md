# Armour models

New armour is made with [Blendshi](https://github.com/Meitou-Modding-Ecosystem/Blendshi) and `tools\Import-Armour.ps1` ([armour.md](armour.md)):
Blendshi's Kenshi tab binds each piece in Blender, and the script writes the game's meshes for men and women and the textures with the newest
Blendshi. Its files match `tools/ArmourImport`'s on the same pieces. The item's records are a `Piece` in the set's class, as for the sets below.

The sets below were made the older way, kept to export them again: Blender puts each piece on a man's body and weights it, then
`tools/ArmourImport` writes the game's meshes for men and women and the textures. Blender does it one of two ways: `fit.py` fits each piece
from a spec (below; the crab raider set), or you place and weight the pieces by hand in the rig template and write them with `export.py`
([placing and weighting by hand](#placing-and-weighting-by-hand); the Hatamoto, Chosen Plate, Holy Redeemer and Crazaku sets).

**Fit** each piece of a spec with Blender, against the Meshy kit's man (TotalMeitou `art/meshy-kit/body/greenlander_male.glb`):

```powershell
blender -b --python tools\ArmourImport\blender\fit.py -- <kit>\body\greenlander_male.glb tools\ArmourImport\specs\crab.json chest <models folder> <out>\chest.json
```

`tools\ArmourImport\blender\view.py` draws the body with fitted pieces from four sides, to check a fit before importing.

**Import** the fitted pieces that make one item, their models' textures side by side (each at most `<size>` pixels a side; pieces from one model share its place):

```powershell
dotnet run --project tools\ArmourImport -- cre_crab_chest ChocolateRoboticsExpansion\items\crab 2048 <out>\chest.json <models folder>\chest-v3-low.glb <out>\ball.json <models folder>\chest-v3-low.glb <out>\plate.json <models folder>\chest-v3-low.glb
```

It needs the game (`KENSHI_PATH`, or Steam's default path) for its skeletons and bodies, and writes `<name>_male.mesh`, `<name>_female.mesh`,
`<name>_d.dds` and `<name>_n.dds`.

## Painting the weights

When the fit's weights move a piece badly, paint them by hand in Blender, with the game's own clips playing on the man.

1. **The clips**, from the man's skeleton: each `<lower>+<upper>` is a movement whose trunk and arms come from the second clip, as in the game.

   ```powershell
   dotnet run --project tools\ArmourImport -- clips "<Kenshi>\data\character\meshes\male_skeleton\male_skeleton.skeleton" <out>\clips.json 30 "jog lower+jog upper" "run lower+run upper" "walk lower+walk upper" "crouch walk" "sitting chair" idle_stand_normal
   ```

2. **The file**: the man, each fitted piece skinned to his skeleton with its texture, and one action a clip.

   ```powershell
   blender -b --python tools\ArmourImport\blender\rig.py -- <kit>\body\greenlander_male.glb <out>\clips.json <out>\armour.blend <out>\chest.json <models folder>\chest-v3-low.glb [<fit.json> <model.glb>...]
   ```

3. **Paint** in Blender: click the skeleton, Shift-click a piece and switch to Weight Paint. Each bone is a vertex group: Ctrl-click a bone (or pick its group under Object Data) to
   paint it. Pick an action in the Action Editor (Dope Sheet) and play or scrub it while you paint; the timeline starts as long as the first clip, so set its End for a longer one. Keep Auto Normalize on. The game takes
   the four heaviest bones of each vertex. Plates that must not bend take one bone; a plate between the legs takes the pelvis, not the thighs.

4. **Write** the pieces with their painted weights (`<piece>.json`, the format `fit.py` writes), then import them as above:

   ```powershell
   blender -b <out>\armour.blend --python tools\ArmourImport\blender\export.py -- <out>
   ```

A painted piece's JSON is its source from then on. Fitting it from the spec again replaces the painting.

## Placing and weighting by hand

For a new piece, use Blendshi's Kenshi tab instead: it is this template's, as a Blender extension.

For a piece the spec cannot fit well, place it and weight it yourself in Blender, then hand over the `.blend`. Work in a copy of the
template `tools\ArmourImport\template\armour-rig.blend`: build it with `tools\ArmourImport\template\Build-ArmourRig.ps1`, and again after
`bind.py` or `rig.py` change ([its README](../tools/ArmourImport/template/README.md): building it, every Kenshi tab button, notes for agents).
It holds the man, his skeleton (`Skeleton`) posed in the T-pose action, the game's clips as actions, his body hidden as the game hides it
under a cuirass (the Kenshi tab's *Hide body as in game*: by the part map, upper, under the crab cuirass, on, and hips, under the crab greaves,
off; by region, what each shown piece's region buttons name), and a **Kenshi** tab in the 3D view's
sidebar (N). If Blender asks, allow its scripts; if the tab is missing, open `bind.py` in the Text Editor and click Run Script.

1. **Leave the skeleton's rest alone.** Its rest (Edit Mode) is the game's bind pose; edit it and the armour no longer matches the game.
   Change only the pose, in Pose Mode.
2. **Import** each model (File > Import > glTF 2.0). Fit it to the man in Object Mode (G, R, S), or rotate the man's bones in Pose Mode
   (R on `Bip01 L UpperArm`, `L Forearm` and so on, never G) until his arms lie in the sleeves. Blender's X mirror cannot pair the game's bone names; pose one
   side, then *Mirror pose L to R* (or *R to L*) in the Kenshi tab. The bind uses the pose showing: don't change
   frame or action between posing and binding, or key the pose (I) first.
3. **Split off rigid parts** (pauldrons, bracers, plates that must not bend): in Edit Mode hover over the part, L selects it, P > Selection
   makes it its own object. Name each object: its name becomes its file name.
4. **Bind** in the Kenshi tab, with the pieces selected (not the Body):
   - *Worn: weights from body*: each vertex takes the weights of the man's nearest skin (the fit's way). Use it for the garment.
   - Both worn binds then even out the weights over *Smooth over* (10 cm by default): each vertex takes the mean of the weights
     around it, so a pauldron, the cloth under it and the collar beside it bend together instead of tearing where the nearest skin
     changes bone. Larger is smoother but stiffer; 0 keeps each vertex's own. *Weights from body* reads the whole body, whatever Hide
     body shows.
   - Both worn binds leave the head and neck out: their weights go onto `Bip01 Spine2`, so turning the head bends nothing. Tick *Head and
     neck move it* to keep them (a hood, a collar that should turn).
   - *Worn: automatic weights*: Blender's own (bone heat). Smoother on clean, closed meshes; Meshy meshes often have loose or open parts,
     where it gives no weight (the tab warns). Merge them first (Edit Mode, A, Mesh > Clean Up > Merge by Distance), or use the body's.
   - *Rigid: on this bone*: pick the bone, then bind. The whole piece follows that bone and never bends, like parenting it to the bone. Pauldrons go on
     `Bip01 L UpperArm` / `R UpperArm` to swing with the arm, or `L Clavicle` / `R Clavicle` to stay on the shoulder. Don't use Blender's own
     Ctrl+P > Bone: the export reads weights, and would leave the piece out.

   - **Marked vertices** (Edit Mode, the tab's buttons for the selected vertices): *Hold stiff (on the chest)* puts them on
     `Bip01 Spine2` alone, so they keep their shape however the arms move (canisters, packs on the chest); *Rigid: on this bone* puts them
     on the bone picked alone. Mark before binding and every bind keeps them on that bone; mark a bound piece and they move onto it at once,
     staying where the pose shows them. The marks are vertex groups named `kenshi hold` and `kenshi rigid: <bone>`, which the export
     skips; *Unmark* drops a mark (the weights stay until the next bind). Mark the whole of a part: a triangle with some corners marked and
     some not still stretches between them.
   - *Weights from neighbours* (Edit Mode): each selected vertex takes the mean weights of its nearest unselected neighbours and stays where
     the pose shows it, so a few stray stiff or loose vertices move with the surface round them again (and lose any mark).
   - Weights from neighbours and Blend on bones treat the vertices on one spot (a mesh split along its UV seams has several) as one:
     selecting one takes its twins along and they get one result, so a seam can't open when the bones move.
   - *Blend on bones* (Edit Mode): every selected vertex gets the same mix of up to three bones (by default Spine2 0.7, L UpperArm 0.2,
     L Clavicle 0.1; *Swap L/R* flips the sides) and stays where the pose shows it. A whole part on one mix moves as one piece, part of the
     way with each bone, so it doesn't stretch inside: select a canister and its hose with L, then blend. A bind redoes them from the body.
   - *Restore selection to .glb* (Edit Mode): pick the piece's source `.glb`, and the selected vertices go back to where it has them, in
     the shape and place they had on import (a fit or an edit warped them), marked *Hold stiff*. Vertices are matched by their triangles'
     UVs, and the `.glb` is lined up on the rest of the piece as the pose shows it; the report gives how closely (a few hundredths of a mm
     when nothing else moved).

   A bound piece can be bound again another way, and a part split off one can be bound on its own.

   Each piece stays where it is in the pose shown and from then on follows the skeleton. Don't use Blender's Ctrl+P > With Automatic
   Weights here: it treats the piece as placed on the rest pose (arms hanging), so the pose moves it again as soon as it is bound.
5. **Check** with the clips: Dope Sheet > Action Editor, pick an action (jog, run, walk, crouch walk, sitting chair, idle), Space plays.
   Set the timeline's End to the clip's length.
6. **Edit the weights.** Click the Skeleton, Shift-click the piece, switch to Weight Paint (Ctrl+Tab). Every bone is a vertex group: Ctrl+click
   a bone to paint its group. Blue is 0, red is 1.
   - Draw paints towards the header's Weight; Ctrl while drawing takes away. F sets the brush size, Shift+F its strength. Blur and Average
     even out a seam; Gradient shades across a band.
   - Keep Auto Normalize on (header, Options), so each vertex's bones add up to 1.
   - To paint only some vertices, click the vertex selection mask in the header and select them (click, or B to box select).
   - Exact numbers: in Edit Mode select vertices, sidebar (N) > Item > Vertex Weights; or Object Data properties > Vertex Groups, pick a
     group, set Weight, Assign (Remove takes them out of it).
   - Weights menu: Smooth, Normalize All, Clean (drops tiny weights), Limit Total 4 (the game keeps the four heaviest bones of each vertex).
   - A plate that must not bend takes one bone at 1; something between the legs takes the pelvis, not the thighs.
   - Below the crotch the export moves a vertex's weight on the other leg's bones onto its own leg's, so a greave never stretches from leg
     to leg. A piece that hangs in front of both legs (a tabard) keeps both: give its object the custom property `spans legs` (Object
     properties > Custom Properties, a checkbox) before exporting. The import then moves it out of a woman's body only forward, never wider.
7. **Hand over** the `.blend` with its textures packed (File > External Data > Pack Resources), or write the pieces yourself:
   `blender -b <file>.blend --python tools\ArmourImport\blender\export.py -- <out>` writes `<piece>.json` and, with the textures as they are in
   the file, `<piece>.glb` for the import. Each is named as its object is, and stands where the object was moved after it was bound.

## The models

Y up, the front to -Z in glTF (the kit body's way), any size. Use the low-poly versions: the game wants a few thousand triangles a piece. A rig in the
file is not used: the game moves worn armour with the wearer's bones, and the fit gives each vertex those of the skin nearest it.

## The spec

`tools/ArmourImport/specs/<set>.json`, one entry per piece under `pieces`; `fit.py`'s header describes the kinds and steps.

Make new body armour in the A-pose (the template README, "The steps": its sleeves start nearer where the clips hold the arms, and the shoulders still need Ease where the clips stretch), or in a T-pose on the Meshy kit's T-posed man (`body/greenlander_male_tpose.glb`, its `kenshi-armour` skill says how) and
leave `arms out` at its default. Hard arm plates on a T-pose model (pistons, bracers) are better cut off
and worn rigidly: `blender\split.py` (`-- <kit body .glb> <in.glb> <out.glb>`) cuts the crab cuirass (`chest-v4`) into a chest and rigid
upper arms and forearms (its header says how to set the bounds for another model). A model whose metal map Meshy left empty (the rocket greaves) (or only faintly metal: the rocket boots) is dull in game: `blender\metalize.py`
(`-- <in.glb> <out.glb> [<a model whose metal map to compare with>]`) paints metal where its colour map is plate (unsaturated, not dark). Sleeves modelled hanging lie against the hips, where the fit cannot always tell sleeve from trunk (the crab
and spike sleeves); raised clear of the trunk they are fitted and weighted on the arm alone.

- `worn`: a garment. `at` and `scale` put the model on the body with its arms held out (a T-pose model's arms then lie along the body's; `"arms out": false`
  for a model already on the man with its arms hanging, or a number of degrees for one made with its arms half raised); the weights come from the nearest skin, and the pose is undone. `"arms only"` in `sleeves`, for
  hanging sleeves: what lies out past the trunk's side below the shoulder takes its weights from the arm's skin only, and triangles joining a forearm
  to the trunk are cut, so the sleeve does not stretch from the hip as the arm swings; with `arm line` (`from`, `radius`, `out`) the sleeve is instead what lies within
  `radius` of the line from the shoulder (moved `out` sideways) to the wrist, past `from` of the way along it, and nothing else takes the arm's weights. Trousers and boots keep the arms out, or the hanging hands lend
  them their weights. Then, band by band up the body: `torso` pulls the trunk in to `margin` off the skin (`stiff skirt` gives what hangs below the belt to the pelvis instead of the thighs, so a flap between the legs does not lift with them);
  `sleeves` and `legs` pull each limb onto the body's own, or with `centred` only move it onto the body's limb at the model's own size (`"centred": "whole"` in `sleeves`: the upper arm and the forearm each
  moved as one piece onto its bone, so the sleeve keeps the model's shape when the arm rises; slice by slice, a sleeve sagged under a raised arm) (for armour
  over a hidden body: `torso` without `from` leaves the trunk at its size too; `depth` scales its front-to-back depth about the body's middle; `taper` narrows a flared skirt, side to side, from none at `from` to `least` at `to` and below) (`end at the wrist` leaves the hands bare, as the game's own armour does: a glove
  that does not bend with the fingers shows them through it; `stiffer`, in `sleeves` or `legs`, makes plates bend at the joints rather than stretch along the limb, and with `with the hips` in `legs` counts the pelvis as a joint too, so a piston up the thigh stays straight; `crotch` in `legs` (`below`, `wide`) blends what lies between the legs towards half the pelvis and a quarter each thigh, so the seam spreads as the legs part instead of tearing; `off the arms` keeps the sleeves that far off the arm's skin, which shows through a sleeve resting on it); `lift` stretches trousers whose crotch hangs low between `knee` and the crotch (`crotch`: the model's height, then the height to raise it to), raising all above; `boots` lengthens the toes forward; `off the skin` pushes anything under the skin out.
- `pauldrons`: one model with a ball pauldron (x > 0) and a shoulder plate (x < 0), each placed by `at` and `scale` and moving only with its
  upper arm, so neither bends with the forearm. The plate stands along the arm, strap end up.
- `rigid`: the whole model on `bones` (a helmet on the head, a pauldron on its upper arm). A bone named with `{side}` takes `L` or `R` by the side
  each vertex is on, for a pair of pieces in one model (the rocket shin thrusters).

`object` picks one object of a model with several (the crab cuirass's chest and its two pauldrons).

The woman's mesh is the man's moved bone by bone onto her skeleton. Her trunk is then kept as far off her skin as the man's is off his, and every
trunk plate at least 2.5 cm off, room for heavier builds, whose bodies swell with no change to the armour. Plates that follow the arms, hands,
thighs or head are left out of this (a forearm by the waist pushed off the trunk crushed its sleeve's inner side into the arm).

## Hidden bodies

Armour too large to fit a body without shrinking it hides the body under it instead. A worn item's `hide parts` hides the body regions its
bits name in the race's part map, an image whose colours mark regions of the body texture (MeitouClient docs/characters.md, "Hidden body
parts"). The game's maps mark only the chest, the shoulders and a hip band, so `HiddenBodies` points each race still on the game's map, whose
body mesh we have a map for, at ours in `items/partmaps`: the game's map with regions added by each vertex's heaviest bone.

| Bit | Region | Hidden by |
| --- | --- | --- |
| 0x10 | the pelvis, and the trunk below the Spine1 bone (the waist) | greaves, the Rocket Plate Cuirass (a cuirass leaves it to the greaves) |
| 0x80 | the last 40% of the forearm | cuirasses with bracers; the crab cuirass leaves it bare, so the skin starts inside its cuffs |
| 0x100 | the rest of the trunk and the arms | cuirasses |

The head, neck, hands, legs and feet are never marked. Teal (0x200), the last colour, is Kenshi Races': it paints its races' ears and horns
with it and has every hat hide it, so on our maps a hat would hide whatever it marked. Greaves hide the thighs and shins by name instead, with
the pelvis (`hide body` `HiddenBodies.LegRegions`, MeitouClient docs/characters.md "Hidden body regions"); an engine without named regions
ignores the key and shows the legs inside the greaves. In Blender, a piece's region buttons on the Kenshi tab set its `hide body` and show it on the man; `export.py` writes it into the
piece's `.json` and ArmourImport prints it, for the item's `HideBody`. A triangle with one hidden corner is hidden whole, so a region must end inside the
armour's edge. The waist belongs to the hips so that the hidden trunk ends inside a short cuirass's hem
(the Hatamoto's, 8.5 cm above the pelvis bone; the man's waist rows are 5 to 6 cm apart): `PartMaps.Waist`, and bind.py's `WAIST` to match.
The Berserker cuirass's hem rides higher at the back, so a sliver of the hidden trunk still shows there under it without greaves. No other installed mod's item hides those three bits (some use 8, 32 and 64, which the game's maps leave unmarked).

```powershell
dotnet run --project tools\ArmourImport -- partmaps ChocolateRoboticsExpansion\items\partmaps "<Kenshi>\data\character\skins\masks\MaleMask_Default.png" "<Kenshi>\data\character\meshes\human\human_male.mesh" ...
```

The maps cover the game's human, Shek, Hive and Fishman meshes, male and female. A race of another mod on another mesh keeps its map, and its
body shows under such armour.

The game reads worn plate as metal by the diffuse alpha (MeitouClient docs/character-renderer.md, "Metal"); the import writes the model's metal map
there.

## Armour frame

Armour too bulky for the body's own movements holds its wearer in a frame (`ArmourFrame`, `FramePose`): a pose change laid over every
animation on the engine's pose hook (MeitouClient docs/modding.md "Pose modifiers", Meitou 0.49.0), display only, before the IK, the skin and
the held items follow it. A cuirass names its `FrameShape` in `ArmourFrame`; who wears one is read from the drawn looks twice a second, so a
multiplayer client poses its wearers too. In order:

- **Shoulders out** (`ShoulderOut`): each shoulder joint and its arm moved out along the line between the shoulders.
- **Legs apart** (`LegSpread`): each thigh turned out about the hips' forward line and its shin turned back, so the foot keeps its line and
  turn; the pelvis comes down by what that lifts the feet, and the leg that rose less bends its knee to reach the ground.
- **Hanging wrists out** (`WristNarrowest`, `WristPerThigh`): a hanging arm leant out from the moved shoulder until the wrist is at least that
  far from the middle (narrowest plus per thigh unit of the thigh joint's distance from the middle), at most 45 degrees past the animation;
  raised arms are left alone.
- **Off arm clear** (`OffArmClear`): in the clips that hold a weapon (guards, attacks, blocks, walking with it drawn; `ArmourFrame.WeaponClips`)
  the left arm is held by the chest, `OffArmOut` out and `OffArmBack` back from hanging, the elbow bent `OffArmElbow` forward, by those clips'
  blend weight. A weapon only ever sits in the right hand, so the wearer swings every weapon one-handed with the weapon's own moves.

| Shape | Wrists | Shoulders | Legs | Off arm | Worn on |
| --- | --- | --- | --- | --- | --- |
| `Redeemer` | 2.3 + 1.6 per thigh unit | | | | the Holy Redeemer and Unholy Defiler cuirasses |
| `Chunky` | | 2.5 | 12 degrees | 30 out, 10 back, elbow 70 | nothing yet: a domed torso's measures |

The console's `armourframe` turns frames off and on, sizes them in percent of the shapes (`armourframe 50`), and tries a shape on the
selected characters (`armourframe try chunky`, `armourframe try none`), not saved.

## Power Armour Bench

`PowerArmourBench`, records 4083 (building), 4084 (part), 4085 (material), 4086 (crafting function) and 4087 (research). The only bench
that makes the powered armour below; the plate armour bench no longer does.

- In the build menu under `CRAFTING`: 10 Iron Plates, 5 Building Materials, 4 Robotics Components. The Heavy Armour Smithy's numbers otherwise.
- Its crafting function is a copy of the plate armour bench's (`2296-gamedata.base`: function, skill, what it consumes) with its own lists.
  Each armour adds its pieces with `PowerArmourBench.Makes`.
- Unlocked by the research **Pre-Collapse Armor Patterns**, which also unlocks the [Hatamoto](#hatamoto-armour) armour there: tech level 5, 6 hours, 1 Engineering Research and 8 Books, after Skeleton Arms
  (`1533521-rebirth.mod`). Each powered armour's research needs it in place of Skeleton Arms.
- The model is `ChocolateRoboticsExpansion/items/powerbench/`, made from a `.glb` by `tools/StructureImport` (height 2 m, textures
  2048, `collisionTriangles` 800). The metalness map is then scaled to 0.35 and the material's `specular mult` is 0.5: as imported it shines
  like chrome.
- One worker, at a use node on the long side towards +Z, 33 units out: the navmesh is cut to about 30 out there, and a node inside the hole is
  ignored. Three spots, along the front only, each turned a quarter back (the node figure faces -X unturned) so the ghost's figures face the bench. The `use range` is 6 (the plate bench's 20 stops the worker short of the node).

## Hatamoto armour

`HatamotoArmour`, the default powered armour: grey steel plate over quilted padding, a cloth sash, and a riveted helm with a bronze face mask
and two horns. It has no research of its own: Pre-Collapse Armor Patterns unlocks it with the [power armour bench](#power-armour-bench),
which makes it. The cuirass, helm, greaves and boots are low-poly Meshy models with their high polys' colour baked on, placed on the T-posed
man and weighted by hand in Blender ([placing and weighting by hand](#placing-and-weighting-by-hand)), the helm rigid on the head, written
with `export.py` and imported at 2048 (the two boots, one object each, share one item and one texture). The stats are the set's own ([balance table](exoskeletons.md#balance)). The cuirass is an exoskeleton ([exoskeletons](exoskeletons.md)) and hides the trunk and arms to the wrists (`hide parts` 0x187),
leaving the hips to the greaves, which hide the pelvis (0x10) and the thighs and shins (by name); the helm and boots hide nothing.

| Piece | Record | Material | Slot | Covers |
| --- | --- | --- | --- | --- |
| Hatamoto Cuirass | 4089 | 4088 | body | chest, stomach, arms |
| Hatamoto Helm | 4091 | 4090 | hat | head |
| Hatamoto Greaves | 4093 | 4092 | legs | legs, stomach |
| Hatamoto Boots | 4095 | 4094 | boots | legs |

## Chosen Plate armour

`ChosenPlateArmour`: ivory plate over a ribbed grey bodysuit, a skull-faced plate below the belt, and an ivory helm with six horns on a gorget
closed over the neck. Placed, weighted and textured by hand
in one `.blend` (the template's), written with `export.py` and imported at 2048; the two boots, one object each, are one item and one texture
(both fits name the same `.glb`). The helmet and horns are rigid on `Bip01 Head`, so they turn with the head; the gorget below them
keeps the spine and clavicle weights,
except near the head's part: there its weights blend into `Bip01 Head` (fully where the two meet, none 0.8 units away). No edge joins
the two parts, so without the blend a turned or nodding head opens a hole in the neck. The stats are the set's own ([balance table](exoskeletons.md#balance)). The cuirass is an exoskeleton.

The research Powered Armor (Chosen) (record 4120: level 5; 1 Engineering Research, 1 AI Core and 6 Books; after Pre-Collapse Armor Patterns) adds
the pieces to the [power armour bench](#power-armour-bench).

- `hide parts`: the cuirass 0x187 (`HiddenBodies.Cuirass`), the greaves 0x10 (hips), the helm and boots 0; the helm hides hair and beard.
- `hide body` (body regions, MeitouClient docs/characters.md "Hidden body regions"; an engine without it ignores the key): the cuirass `trunk`
  and both upper arms and forearms, the helm `head, neck`, the greaves `pelvis` and both thighs and shins, the boots `feet`.

| Piece | Record | Material | Slot | Covers |
| --- | --- | --- | --- | --- |
| Chosen Plate Cuirass | 4097 | 4096 | body | chest 90, stomach 70, arms 75 |
| Chosen Plate Helm | 4099 | 4098 | hat | head 90 |
| Chosen Plate Greaves | 4101 | 4100 | legs | legs 90, stomach 40 |
| Chosen Plate Boots | 4103 | 4102 | boots | legs 20 |

## Holy Redeemer and Unholy Defiler armour

`RedeemerArmour`: one set in two finishes with the same stats. The Holy Redeemer is grey steel plate edged in brass over quilted brown padding,
with a cream flame on a brown shield at the breast and a closed great helm; the Unholy Defiler is the same in darker gunmetal, its flame upside
down. Made and unlocked as the [Hatamoto armour](#hatamoto-armour) is. The pieces are low-poly Meshy models with their high
polys' colour baked on, placed and weighted by hand in one `.blend`, written with `export.py` and imported at 2048. Each cuirass carries its two
pauldrons, rigid on `Bip01 L UpperArm` and `R UpperArm` (one model, so they share one place in the cuirass's 6144 by 2048 texture), and the same
tabard; the Defiler's cuirass is a model of its own, its pauldrons the Redeemer's mesh in its own material. The tabard is a cloth panel hung from
the belt, its top tucked under the belt plate on `Bip01 Pelvis`, a little of both thighs blended across its hem (`spans legs`). Without LEAF
(`pza.leaf`) it hangs with the hips and the belt plate cuts into its top mid-run; with LEAF it swings as cloth: LEAF moves a piece of armour at
least 2.5 times as tall as it is wide, under 0.8 deep and under a third of the mesh as a strip, with no `leaf.json` (`AutoRig.h`), so the
tabard must not get wider or deeper; the tests keep 3% to spare. The helms are rigid on `Bip01 Head`. The boots wear the
Hatamoto boots' meshes and normal map (`Piece.Shape`) with a colour map of their own: the Hatamoto boots' metal recoloured to match the set's
cuirass (colour, roughness and metal, mean and spread), the leather and soles left as they are. The stats are the set's own ([balance table](exoskeletons.md#balance)). Both cuirasses are exoskeletons.

- `hide parts`: the cuirasses 0x107 (`HiddenBodies.Cuirass` without the wrists, as the cuffs stop short of them), the greaves, helms and boots
  0: neither set hides the hips.
- `hide body`: the cuirasses `trunk` and both upper arms (`HiddenBodies.UpperArmRegions`), the greaves both thighs and shins
  (`HiddenBodies.Legs`). The helms hide hair and beard.
- The cuirasses' hip plates reach past the hanging forearms, so they hold the [`Redeemer` frame](#armour-frame): hanging wrists out past them.

| Piece | Record | Material | Slot | Covers |
| --- | --- | --- | --- | --- |
| Holy Redeemer Cuirass | 4105 | 4104 | body | chest, stomach, arms |
| Holy Redeemer Helm | 4107 | 4106 | hat | head |
| Holy Redeemer Greaves | 4109 | 4108 | legs | legs, stomach |
| Holy Redeemer Boots | 4111 | 4110 | boots | legs |
| Unholy Defiler Cuirass | 4113 | 4112 | body | chest, stomach, arms |
| Unholy Defiler Helm | 4115 | 4114 | hat | head |
| Unholy Defiler Greaves | 4117 | 4116 | legs | legs, stomach |
| Unholy Defiler Boots | 4119 | 4118 | boots | legs |

## Crazaku Storm Raider armour

`CrabArmour`, heavy plate in rusted copper and iron. Its stats are the set's own
([balance table](exoskeletons.md#balance)); armour of one class and material type is priced by `relative price mult` times its slot's factor.

| Piece | Record | Material | Slot | Covers |
| --- | --- | --- | --- | --- |
| Crazaku Storm Raider Cuirass (with the ball pauldron and the shoulder plate; the wrists and hands bare) | 4054 | 4053 | body | chest, stomach, arms |
| Crazaku Storm Raider Helmet | 4056 | 4055 | hat | head |
| Crazaku Storm Raider Greaves (the feet bare) | 4058 | 4057 | legs | legs, stomach |
| Crazaku Storm Raider Boots (the game's Crab Shoes) | 4081 | 4082 | boots | legs |

The boots are a copy of the loaded Crab Shoes (`64890-Newwworld.mod`, as rebirth.mod changes them): their look, with the balance table's stats,
made like the rest. Their material (4082) is the Crab Shoes' with our colour map, `items/crab/cre_crab_boots_d.dds`: the
game's `Tank_Iron-Clad_DIF_HI.dds` at 2048 pixels with the soles (the mesh below 0.05, fading out by 0.10) steel grey and metal (alpha 235).

The cuirass is an exoskeleton ([exoskeletons](exoskeletons.md)): worn, it gives the suits' carrying and strength bonuses and its own melee defence by quality, and needs a
charged power core when that setting is on. While it works it braces its wearer and counters blows ([abilities](exoskeletons.md#abilities)). The pieces keep their models' own size: the cuirass hides
the trunk and arms under it, to inside its cuffs, the greaves the pelvis, thighs and shins ([hidden bodies](#hidden-bodies); `hide parts` 0x107 and 0x10, the legs by name).
The cuirass, pauldrons and greaves were placed, weighted and textured by hand in one `.blend` and written with `export.py`; the crab spec now
makes only the helm.

The research Powered Armor (Carcinized) (record 4059: level 5; 1 Engineering Research, 1 AI Core and 6 Books; after Pre-Collapse Armor Patterns) adds the pieces to the
[power armour bench](#power-armour-bench). Each is made of Armour Plating and Skeleton Muscle in place of the bench's Armour Plating and Fabrics, each as much
as the game asks of plate armour (coverage / 100: cuirass 3.65, helm 1, greaves 2.5, boots 0.5). A bench draws at most two kinds of material, so Motors
cannot be added too. Nothing sells it. Worn boots show under the greaves.

`CrabBosses` puts the whole set on every new boss of the Crab Raiders (faction `62806-rebirth.mod`), in place of what they wear there and at the
quality their record's `armour grade` gives: the Crab Queen, the captains of Universal Wasteland Expansion and FU Crab Raiders, FU's Queen's
Treasurer, and any other leader (squad role Leader) of a squad of theirs without `vendors`, except the ranks Crab Raider, Crab Raider Civilian and
Crab Patron. The base game gives their patrols no leader, so there only the Queen has it.

## Berserker armour

`SpikeArmour` (the powered spike armour until it was renamed): blackened plate with green fuel cells, and a spiked ball helm
(`specs/powered-spike.json` for the helm and boots: Meshy models made on the man, arms hanging). The cuirass and greaves are low-poly Meshy models
with their high polys' colour baked on, placed on the T-posed man and weighted by hand in Blender ([placing and weighting by
hand](#placing-and-weighting-by-hand)), written with `export.py`: the cuirass's shoulder cells on one even blend from the collar's Clavicle out to
the sleeve's UpperArm, so they move with the arm without tearing. The stats are the set's own ([balance table](exoskeletons.md#balance)). The cuirass is an exoskeleton
([exoskeletons](exoskeletons.md)), and hides the trunk and arms to the wrists (`hide parts` 0x187); the greaves hide
the pelvis (0x10) and the thighs and shins (by name); the boots hide nothing.

| Piece | Record | Material | Slot | Covers |
| --- | --- | --- | --- | --- |
| Berserker Cuirass | 4061 | 4060 | body | chest, stomach, arms |
| Berserker Helm | 4063 | 4062 | hat | head |
| Berserker Greaves | 4065 | 4064 | legs | legs, stomach |
| Berserker Boots | 4067 | 4066 | boots | legs |

The research Powered Armor (Berserker) (record 4068: after Pre-Collapse Armor Patterns, the crab research's cost) adds them to the power armour bench, made of the same materials.

## Rocket plate armour

`RocketArmour`: riveted white plate, a cone helm and thrusters (`specs/rocket.json`; Meshy models made from front, side and back sheets, each
placed on the man in Blender). The hip thrusters are part of the cuirass mesh (on the pelvis), the shin thrusters part of the greaves (on each calf).
The greaves hide the thighs and shins (by name) and leave the hips to the cuirass, which hides them.
The helm's lenses and the Berserker Cuirass's fuel cells glow (Meitou 0.50.0 or newer): their materials are emissive and their normal maps'
alpha is lowered on them. An import writes a normal map without that, so after importing either piece run
`tools\ArmourImport\glow.py <_d.dds> <_n.dds>` (the cuirass: `... 190 vials`).
The greaves' shape and weights were then edited by hand in Blender and written with `export.py`: importing them from the spec again
loses that edit.
The stats are the set's own ([balance table](exoskeletons.md#balance)). The cuirass is an exoskeleton ([exoskeletons](exoskeletons.md)). The helm is made roomier than the
template head behind and at the sides, because the game's heads are bigger than the man's.

| Piece | Record | Material | Slot | Covers |
| --- | --- | --- | --- | --- |
| Rocket Plate Cuirass | 4070 | 4069 | body | chest, stomach, arms |
| Rocket Plate Helm | 4072 | 4071 | hat | head |
| Rocket Plate Greaves | 4074 | 4073 | legs | legs, stomach |
| Rocket Plate Boots | 4076 | 4075 | boots | legs |
| Rocket Pack | 4078 | 4077 | backpack | |

The Rocket Pack is a backpack (CONTAINER, the game's Small Backpack's fields, 18 kg) with the tanks rigid on the upper spine, worn in the backpack
slot. Its record gives and takes nothing; `RocketPackSystem` (key `chocolate.robotics.rocket-pack`) does, and only while there is fuel in it:

- **Tank:** 3x3 cells, one stack of three Fuel (ITEM 1514, 3x3, which stacks nowhere else; `stackable bonus minimum`). The engine has no filter for
  what goes in a bag, so anything else is moved to the wearer's main grid within a second or so of game time (it stays while there is no room).
- **Burning:** a player's pack burns one fuel in 3 days of wearing, tracked as the fuel's charge; another faction's needs fuel but burns none.
- **Flames:** while the boost runs, `RocketFlames` draws jets from the tanks and the hip thrusters and a smoke trail (`items/particles`).
- **Armour:** with the Rocket Plate Cuirass and greaves worn (the boost needs neither) it gives back what the rocket pieces take from attack, defence, unarmed skill, dexterity, dodge, crossbows, assassination, the speed of
  blows and running speed. Stealth and weight stay.
- **Boost:** once per fight, for 10 seconds: at once when the wearer's target is faster than they are, else once they are within 1 m of it or have
  begun to swing at it. Someone loaded or given the pack in the middle of a fight still has that fight's boost; taking the pack off and on gives no
  second one. Attacks are 30% faster. The game cuts running speed by the load after every modifier, and the set is heavy, so the boost makes
  up for the load: 30% faster than the wearer would run unloaded.
- Ditch items leaves the fuel in a worn pack.

The research Powered Armor (Rocket) (record 4079, after Pre-Collapse Armor Patterns, the crab research's cost)
adds the pieces and the pack to the power armour bench. So does the Rocket Plate Armour Schematic (record 4080), a blueprint-only research with no
requirements: the game refuses to read a blueprint before its research's requirements are met, so 4079 itself would need Pre-Collapse Armor Patterns. The bench still needs that research.

`RocketRaiders` puts the whole set with the pack on 5% of the leaders of new cannibal squads (squad role Leader, faction Cannibals; named ones
never), at the quality their record's `armour grade` gives. In the base game a raid's leader is an ordinary Cannibal and a village's a Chief, and
packs of Scrawny Cannibals have none; Universal Wasteland Expansion gives raids a boss of its own. One roll for the set: the game's `clothing` lists
roll each slot apart and would give single pieces. The pack comes with one fuel. One wearer in ten carries the schematic (`SchematicChance`).
