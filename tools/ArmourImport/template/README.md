# Armour rig template

`armour-rig.blend` is the Blender file to place new armour on the game's man, weight it to his skeleton and export it for
`ArmourImport`. Copy it for each new piece or set and work in the copy. It holds:

- **Skeleton**: the game's 30-bone `Bip01` skeleton. Its rest (Edit Mode) is the game's bind pose, arms hanging.
- **Body**: the man, skinned to it, masked as the game hides him under armour.
- **Actions**: `T-pose` (active, frame 1), `A-pose` (the upper arms 45° down from straight out and 10° forward) and the game's clips: jog, run, walk, crouch walk, sitting chair, idle_stand_normal.
- **The Kenshi tab** in the 3D view's sidebar (N): `bind.py`, stored in the file, runs when the file opens.

The steps here are short. [docs/armour-models.md](../../../docs/armour-models.md) ("Placing and weighting by hand") has the long form.

## Build it

The body and the clips are converted from the game's files, so the `.blend` is never committed (`.gitignore`). Build it on your own
machine, and again whenever `blender/bind.py` or `blender/rig.py` change:

```powershell
powershell -ExecutionPolicy Bypass -File tools\ArmourImport\template\Build-ArmourRig.ps1
```

- The man is read from the game's `human_male.mesh` with [PZA's Kenshi Motion Lab](https://github.com/Meitou-Modding-Ecosystem/PZAKenshiMotionLab)
  (`-MotionLab <clone>`; by default `PZAKenshiMotionLab` beside this repository, cloned when missing), with the game's skin. Or pass
  `-Body <kit>\body\greenlander_male.glb`, the Meshy kit's man: the same body and skeleton.
- The clips are read from the game: `KENSHI_PATH`, or Steam's default path. Pass `-Clips <clips.json>` to use ones you have.
- The script takes the newest Blender under Program Files, or `-Blender <blender.exe>`. The template is built and tested with Blender 5.0.1.
- It writes `tools\ArmourImport\template\armour-rig.blend` (`-Out` for elsewhere) and keeps the one before as `armour-rig.blend.bak`.

An older copy of the template keeps the `bind.py` it was built with. To bring an older working file up to date, open the new `bind.py` in its
Text Editor (Text > Open, or paste over the old text), tick Register, save and reopen the file.

## Open it

Open the `.blend` and allow its scripts if Blender asks. Without that, the Kenshi tab is missing: open `bind.py` in the Text Editor and
click Run Script, or tick Preferences > Save & Load > Auto Run Python Scripts. Every button and setting in the tab has a tooltip: hover over it.

## The steps

1. **Import** the model: File > Import > glTF 2.0. Use the low poly with its textures baked on.
2. **Pick the pose** the model was made in: `T-pose` or `A-pose` in the Action Editor (Dope Sheet). Make new pieces in the A-pose: the game's
   clips hold the upper arm 60 to 80° below the T-pose (walk 62 to 76°, idle 81°, sitting 59°), so a piece bound in the A-pose turns about
   half as far, and its shoulders stretch far less.
3. **Fit** it on the man in Object Mode (G, R, S), or pose the man's arms into the sleeves in Pose Mode (R on `Bip01 L UpperArm`,
   `L Forearm`; never G). Pose one side, then use *Mirror pose L to R*. Never edit the skeleton in Edit Mode. The spine poses the same way: a
   piece made for a hunched back fits once `Bip01 Spine` turns forward and `Bip01 Spine2` back (R, about 10° each); the bind takes the bend
   out of its shape, so in the game it fits the unbent man. Spine2 carries the chest, the neck and the arms too, so check the chest and put the
   arms back into the sleeves before binding.
4. **Split** parts that must not bend into their own objects: in Edit Mode, L over the part, then P > Selection. Name every object, because
   its name becomes its file name.
5. **Bind**: select the pieces (not the Body), then click a bind button in the Kenshi tab. The bind uses the pose showing, so don't change frame
   or action between posing and binding.
6. **Fix** stretching in Edit Mode with the vertex buttons (below). Check with the clips: Dope Sheet > Action Editor, pick one, Space.
7. **Export**: `blender -b <file>.blend --python tools\ArmourImport\blender\export.py -- <out folder>` writes `<object>.json` and
   `<object>.glb` for every bound piece.
8. **Import into the mod**: `dotnet run --project tools\ArmourImport -c Release -- <item name> <mod items folder> 2048 <out>\<piece>.json <out>\<piece>.glb`
   (needs the game; set `MeitouEngineDir` only to this repo's own `engine\`).

## The Kenshi tab

### Object Mode: select armour meshes

| Button | What it does |
| --- | --- |
| Worn: weights from body | Each vertex takes the weights of the man's nearest skin on its own limb: a sleeve only its arm's, the trunk only the trunk's and legs'. Use it for most pieces. |
| Worn: automatic weights | Blender's bone heat for the pose shown. Smoother on clean, closed meshes; loose parts get no weight (it warns). |
| Head and neck move it | Off by default: both worn binds move all head and neck weight onto `Bip01 Spine2`, so turning the head moves nothing. Tick it for a hood or collar that should turn. |
| Smooth over (cm) | 10 by default: both worn binds even out the weights over about this distance, so plates and cloth bend gradually with the arms instead of tearing where the nearest skin changes bone. Larger is smoother but stiffer; 0 keeps each vertex's own weights. |
| Ease where the clips stretch | After binding, in the pose you bound in: plays the walk, jog, run, idle, crouch walk and sitting clips and evens out the weights with the neighbours' (on the same limb) wherever an edge grows or shrinks past the Limit (2 by default), round after round. Nothing moves in the bind pose. Lower limits ease more and make the piece stiffer; mark stiff parts again afterwards. |
| Keep out of the body | After Ease, in the pose you bound in: plays the same clips and, wherever the piece goes more than 3 mm into the man (the coat beside the armpit as the arm swings, the belly above the groin as the knee comes up), moves those vertices' weights round after round towards the skin they covered where you bound them, and a few rings round them less, so they move with that skin. Only the trunk and legs, and only what lies within 4 cm of the skin where you bound it: a sleeve's underarm is caught between arm and chest whatever its weights, and a skirt hanging off the legs swings on its own. It never stretches a vertex more than Ease left it, nor sinks the piece deeper anywhere: a change that would is taken back, so on many pieces it changes little. Nothing moves in the bind pose; marked vertices are left alone. Running Ease again afterwards undoes part of it. |

Both worn binds keep weights to their limb, and each vertex ends with no other limb's bones, except within about 10 cm of the shoulder joint, where the trunk and the arm share the clavicle and the spine, and the top of the shoulder (from 3 cm over the joint) the upper arm too. The chest and back beside the armpit take none of the arm: split between the two, they were pulled into the body as the arm swung. The sleeve is found along the mesh: what the piece joins to the upper arm, reached round the sleeve before the trunk reaches it through the armhole. So a sleeve hanging against the hips (arms at the sides, the A-pose, a thick coat sleeve) takes no weight from the trunk or the hips though the hips' skin is nearer, and the trunk under it none from the arm. Cloth nearer the trunk's skin than the arm's, and clear of the arm, starts as trunk: the side of a coat under a wide sleeve cut deep into it, kimono-style, stays on the chest. Under the armpit, where a sleeve joins the chest's side, the sleeve shares the chest's spine over its first 5 cm: 40% at the seam, fading to none, so its edge doesn't swing into the chest on the arm alone. Bound with the arms raised (the A-pose, the T-pose), the sleeve's wall round the armpit (the side facing the trunk: front, bottom and back, down to two thirds of the upper arm, fading out by four fifths) also goes 35% on the upper chest (Spine2) and 14% on its clavicle, the arm keeping just over half: on the arm alone a thick sleeve's wall swung into the chest as the arm came down and opened a slit under the shoulder. A sleeve bound hanging keeps none of it. Nowhere else on a sleeve, and never the hips. A loose part the mesh doesn't join to either goes to the nearest bone, by how thick the man is round each.
| Bone + Rigid: on this bone | The whole piece on one bone at full weight: it follows the bone and never bends (pauldrons on `UpperArm` or `Clavicle`, a helmet on `Head`). |
| Mirror pose L to R / R to L | Copies one side's pose to the other. Blender's own X mirror can't pair the game's bone names. |
| Hide body as in game | Masks the Body as the game hides it. By the part map (`hide parts`): *upper* (trunk and arms, under a cuirass) and *hips* (the pelvis and waist, under greaves), each switched by its box. By region (`hide body`): whatever the pieces shown in the viewport hide; click again after showing or hiding a piece. |
| *Piece* hides (hide body) | One button per body region the game can hide (head, neck, chest front and back, belly front, lower back, pelvis, and each arm's and leg's upper part, lower part and hand or foot). The buttons write the piece's custom property `hide body` in the game's words (`head, neck`; whole groups as `legs`, `left arm`, `trunk`), which `export.py` carries into the piece's `.json` and ArmourImport prints for its item's `HideBody`. The Body hides them at once. With no piece active (a fresh template, or the Body selected) the same buttons hide the Body's regions just to look under them; that list is the Body's own and is never exported. A region is found as the engine finds it: by each vertex's heaviest bone, the trunk split at `Bip01 Spine2` into chest and belly and by the spine into front and back. |

Binding a bound piece again redoes it, in the pose showing. To pose the man under a bound piece first, switch off the piece's Armature
modifier in the viewport (the monitor icon) so it stays put; the bind drops that modifier and binds the piece as it shows. Every bind keeps each piece where it shows, trims to the game's four bones a
vertex, and marks the piece for `export.py`. A piece brought from another file keeps the pose its own armature gives it, and its shape keys
are put into the mesh as they show at this frame, then removed: set their values first.

### Edit Mode: select vertices of a piece

| Button | What it does |
| --- | --- |
| Hold stiff (on the chest) | The vertices on `Bip01 Spine2` alone (group `kenshi hold`): they keep their shape and ride the chest. |
| Bone + Rigid: on this bone | The vertices on the bone picked alone (group `kenshi rigid: <bone>`). |
| Unmark | Drops their marks; the weights stay until the next bind. |
| Weights from neighbours | Each takes the mean weights of its nearest unselected neighbours, for stray vertices that stretch. |
| Blend on bones (three bones and weights) + Swap L/R | Every selected vertex on the same mix of up to three bones, so a whole part (a canister and its hose) moves as one and doesn't stretch inside. Swap L/R flips the bones to the other side. |
| Restore selection to .glb | Pick the piece's source `.glb`: the vertices go back to its shape, lined up on the rest of the piece, and are held stiff. |

Marks survive every bind. On a bound piece, every vertex button keeps each vertex where it shows now, so click them in the pose you want the
part to keep (the T-pose, frame 1), not with an arm lowered.

## Pitfalls

- **Back to the T-pose** (or the A-pose): step a frame (← or →) or pick its action in the Action Editor. Alt+R in Pose Mode clears to the rest pose (arms
  down), not the T-pose.
- **Seams**: a `.glb` is split along its UV seams, so one spot can hold several vertices that aren't joined. Weights from neighbours and
  Blend on bones treat them as one; painting by hand doesn't. Mesh > Clean Up > Merge by Distance (0.0001 m) welds them, but check the
  shading after.
- **Select whole parts** with L (and X-ray for the far side). A triangle with some corners on a mark and some not still stretches.
- Don't use Ctrl+P > With Automatic Weights or Ctrl+P > Bone: the first treats the rest pose as the place, the second leaves no weights
  for the export.

## For agents

- Run Blender headless: `blender -b <file>.blend --python <script.py> -- <args>`. The tab's buttons are operators you can call there:
  `bpy.ops.kenshi.bind(how='body'|'auto'|'rigid')` with the pieces selected, and in Edit Mode `bpy.ops.kenshi.mark(how='hold'|'rigid'|'clear'|'neighbours')`
  and `bpy.ops.kenshi.blend()`. The bone for `rigid` is `scene.kenshi_bone`; the blend's are `scene.kenshi_mix_bone_1..3` and
  `scene.kenshi_mix_weight_1..3`; the head switch is `scene.kenshi_head`. A piece's region buttons are `ob.kenshi_hide_body` (a set of
  `HEAD`, `LEFT_FOREARM`...), stored as its custom property `hide body`; `bpy.ops.kenshi.hide_body()` masks the Body again.
- Set the frame first (`scene.frame_set(1)` for the T-pose): every operator uses the pose showing.
- Never save over a person's working `.blend`: write a new file (`save_as_mainfile(filepath=..., copy=True)`), and say which.
- Check a change by evaluating the mesh (`evaluated_get(depsgraph).to_mesh()`) in the T-pose (nothing should move) and with bones turned:
  compare edge lengths to find stretching.
- After changing `bind.py`, run its check on a built template: `blender -b armour-rig.blend --python tools\ArmourImport\blender\test_bind.py`
  binds a shell of the man's trunk and arms in the T-pose and the A-pose, one with the arms hanging in thick sleeves pressed against the hips, and a loose coat with sleeves cut deep into its sides, and fails if anything moves, a sleeve carries the trunk's weight past its seam and its wall round the armpit (or more than 35% there), the coat's side carries the arm's, or sharing that wall sinks the coat's trunk deeper. It also checks the body regions: each found where it belongs, and a piece's buttons masking exactly its regions.
- Images: render with Cycles or EEVEE from an orthographic camera; don't describe what you didn't render.
