# Armour rig template

`armour-rig.blend` is where a worn armour piece is placed on Kenshi's man, weighted to his skeleton and written out for
`tools/ArmourImport`. It holds the man (`Body`), his skeleton (`Skeleton`, its rest the game's bind pose, arms down), a one-frame
**T-pose** action, the game's clips as actions, and the **Kenshi** tab (`bind.py`) in the 3D view's sidebar (N). The full method and
its background: [docs/armour-models.md](../../../docs/armour-models.md), "Placing and weighting by hand".

## Getting the template

The template holds the game's own body, skeleton and clips, so it is not in the repository: build it from your Kenshi install.

You need Kenshi, the .NET SDK this repository builds with, Blender 5.0 or newer and git. From the repository's folder:

```powershell
powershell -ExecutionPolicy Bypass -File tools\ArmourImport\blender\make-template.ps1
```

It writes `tools\ArmourImport\blender\armour-rig.blend` (git-ignored). Options: `-Kenshi <install>` (default `KENSHI_PATH`, else Steam's
folder), `-Blender <blender.exe>` (default the newest under `C:\Program Files\Blender Foundation`), `-Out <file>`, and `-MotionLab <clone>`:
the man's `.mesh` is read with [PZA's Kenshi Motion Lab](https://github.com/Meitou-Modding-Ecosystem/PZAKenshiMotionLab), cloned beside
this repository when missing. Run it again after `bind.py` or `rig.py` changes to get the newest tab; a file you already work in keeps its
own copy of `bind.py`, so replace that copy too (below).

Keep the template unchanged and save each set's work as a new file. If Blender asks, allow its scripts. If the tab is missing, open
`bind.py` in the Text Editor, tick Text > Register (it then loads with the file) and click Run Script. A file should hold one copy of
`bind.py`: delete an older one, or the old tab loads on open.

## Workflow

1. **T-pose.** Keep Pose Position on and the T-pose action at frame 1. Never edit the skeleton's rest (Edit Mode). To undo a hand pose,
   press → then ← in Pose Mode (Alt+R clears to the arms-down rest, not the T-pose).
2. **Import** the low-poly `.glb` (File > Import > glTF 2.0) and fit it to the man in Object Mode (G, R, S).
3. **Bind** in Object Mode with the pieces selected (not `Body`): *Worn: weights from body* for garments, *Rigid: on this bone* for
   helmets and plates. Binding again replaces the weights; there is no separate unbind.
4. **Fix weights** in Edit Mode with the tab's buttons, always **with the T-pose showing**: they keep each vertex where it shows now,
   so a click in another pose locks that pose's stretch in. Pose an arm afterwards to check, then go back with → and ←.
5. **Hide body as in game** to see the body as the game hides it under the armour.
6. **Export** with `export.py` (below), then import with `tools/ArmourImport`.

## The Kenshi tab

Every button has a tooltip. In Object Mode:

| Control | Does |
| --- | --- |
| Worn: weights from body | Skins each selected piece with the weights of the man's nearest skin, where the pose shows it. |
| Worn: automatic weights | The same with Blender's bone heat weights. Smoother on clean closed meshes, none on loose or open parts. |
| Head and neck move it | Off: worn binds move head and neck weight onto `Bip01 Spine2`, so turning the head bends nothing. |
| Bone, Rigid: on this bone | The whole piece on one bone: it follows that bone and never bends. |
| Mirror pose L to R, R to L | Copies one side's pose onto the other. |
| Hide body as in game, Hide upper/lower body | Hides the body under armour as the game does. |

In Edit Mode, for the selected vertices:

| Control | Does |
| --- | --- |
| Hold stiff (on the chest) | On `Bip01 Spine2` alone, kept through every bind. |
| Bone, Rigid: on this bone | On that bone alone, kept through every bind. |
| Unmark | Drops the hold or rigid mark. |
| Weights from neighbours | The mean weights of the unselected vertices around them. |
| Blend on bones, Swap L/R | One mix of up to three bones for every selected vertex; Swap L/R moves the mix to the other side. |
| Restore selection to .glb | Puts the vertices back where the source `.glb` has them, held stiff. |

The weight buttons treat vertices stacked on one spot (a mesh split along UV seams has many) as one, so a seam cannot open.

## Tips

- Select with box or lasso with X-ray on, and fix weights over a whole area. A one-vertex fix only moves a sharp change of weights
  one edge over, and that edge then stretches.
- Give a rigid part (a canister, a plate) one mix for the whole part: select it with L and use *Blend on bones*.
- The game keeps four bones a vertex; the bind trims to four and normalises.
- Painting in Weight Paint mode moves painted vertices in the T-pose. Paint with Pose Position set to Rest Position, or use the buttons.

## For agents

Run Blender headless, with the template's own `bind.py` registered (`blender -b <file>.blend --python-expr "..."`), or `bpy` in
Python. Operators: `kenshi.bind(how='body'|'auto'|'rigid')`, `kenshi.mark(how='hold'|'rigid'|'clear'|'neighbours')`, `kenshi.blend`,
`kenshi.swap_sides`, `kenshi.restore_glb(filepath=...)`, `kenshi.hide_body`, `kenshi.mirror(src='L'|'R')`. Scene settings:
`kenshi_bone`, `kenshi_head`, `kenshi_mix_bone_1..3`, `kenshi_mix_weight_1..3`. Mark operators need Edit Mode, bind needs Object Mode.
Check a change by posing (arm down 60°, head turned) and measuring edge stretch, and keep the T-pose's movement under 1 mm. Work on
copies of a person's `.blend`.

Write the pieces:

```powershell
blender -b <file>.blend --python tools\ArmourImport\blender\export.py -- <out folder>
```
