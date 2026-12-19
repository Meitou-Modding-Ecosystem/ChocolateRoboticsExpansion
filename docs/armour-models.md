# Armour models

Worn armour made from `.glb` models (the crab raider set came from Meshy) goes through two tools: Blender fits each piece to a man's body
and weights it, then `tools/ArmourImport` writes the game's meshes for men and women and the textures.

**Fit** each piece of a spec with Blender (4.2 or newer), against the Meshy kit's man (TotalMeitou `art/meshy-kit/body/greenlander_male.glb`):

```powershell
blender -b --python tools\ArmourImport\blender\fit.py -- <kit>\body\greenlander_male.glb tools\ArmourImport\specs\crab.json chest <models folder> <out>\chest.json
```

`tools\ArmourImport\blender\view.py` draws the body with fitted pieces from four sides, to check a fit before importing.

**Import** the fitted pieces that share a texture (side by side, each at most `<size>` pixels a side):

```powershell
dotnet run --project tools\ArmourImport -- cre_crab_chest ChocolateRoboticsExpansion\items\crab 2048 <out>\chest.json <models folder>\chest-low.glb <out>\shoulders.json <models folder>\shoulders-low.glb
```

It needs the game (`KENSHI_PATH`, or Steam's default path) for its skeletons and bodies, and writes `<name>_male.mesh`, `<name>_female.mesh`,
`<name>_d.dds` and `<name>_n.dds`.

## The models

Y up, the front to -Z in glTF (the kit body's way), any size. Use the low-poly versions: the game wants a few thousand triangles a piece. A rig in the
file is not used: the game moves worn armour with the wearer's bones, and the fit gives each vertex those of the skin nearest it.

## The spec

`tools/ArmourImport/specs/<set>.json`, one entry per piece under `pieces`; `fit.py`'s header describes the kinds and steps.

- `worn`: a garment. `at` and `scale` put the model on the body with its arms held out (a T-pose model's arms then lie along the body's); the weights
  come from the nearest skin, and the pose is undone. Then, band by band up the body: `torso` pulls the trunk in to `margin` off the skin (`stiff skirt` gives what hangs below the belt to the pelvis instead of the thighs, so a flap between the legs does not lift with them);
  `sleeves` and `legs` pull each limb onto the body's own (`end at the wrist` leaves the hands bare, as the game's own armour does: a glove
  that does not bend with the fingers shows them through it; `stiffer`, in `sleeves` or `legs`, makes plates bend at the joints rather than stretch along the limb; `off the arms` keeps the sleeves that far off the arm's skin, which shows through a sleeve resting on it); `boots` lengthens the toes forward; `off the skin` pushes anything under the skin out.
- `pauldrons`: one model with a ball pauldron (x > 0) and a shoulder plate (x < 0), each placed by `at` and `scale` and moving only with its
  upper arm, so neither bends with the forearm. The plate stands along the arm, strap end up.
- `rigid`: the whole model on `bones` (a helmet on the head).

The woman's mesh is the man's moved bone by bone onto her skeleton. Her trunk is then kept as far off her skin as the man's is off his, and every
trunk plate at least 2.5 cm off, room for heavier builds, whose bodies swell with no change to the armour.

The game reads worn plate as metal by the diffuse alpha (MeitouClient docs/character-renderer.md, "Metal"); the import writes the model's metal map
there.

## Crab raider armour

`CrabArmour`, heavy plate in rusted copper and iron. Each piece has the stats of the game's crab raider piece it stands for (rebirth.mod: Crab
Armour, Crab Helmet, Crab Trousers with Crab Shoes), but no penalty to athletics or dodging, and costs five times as much at every quality:
armour of one class and material type is priced by `relative price mult` times its slot's factor, so ours is five times the game's.

| Piece | Record | Material | Slot | Covers |
| --- | --- | --- | --- | --- |
| Crab Raider Cuirass (with the ball pauldron and the shoulder plate; the hands bare) | 4054 | 4053 | body | chest, stomach, arms |
| Crab Raider Helm | 4056 | 4055 | hat | head |
| Crab Raider Greaves (with boots) | 4058 | 4057 | legs | legs, stomach |

The cuirass is an exoskeleton ([exoskeletons](exoskeletons.md)): worn, it gives the suits' carrying and strength bonuses by quality, and needs a
charged power core when that setting is on. While it works, `CrabBracing` keeps its wearer on their feet: hits never stagger or knock them back
(Meitou's hit-reaction filter) and a blow's extra stun is taken off before it lands. Like the game's plate jackets, it hides the chest,
belly and underarm skin (`hide parts` 7).

The research Powered Armor (Carcinized) (record 4059: level 5; 1 Engineering Research, 1 AI Core and 6 Books; after the skeleton arms) adds the pieces to the plate armour bench
(`2296-gamedata.base`). Each is made of Armour Plating and Skeleton Muscle in place of the bench's Armour Plating and Fabrics, each as much
as the game asks of plate armour (coverage / 100: cuirass 3.65, helm 1, greaves 2.5). A bench draws at most two kinds of material, so Motors
cannot be added too. Nothing sells or drops it yet. The greaves include boots, so worn boots show through them.
