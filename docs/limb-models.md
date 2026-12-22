# Limb models

`tools/LimbImport` turns a `.glb` of a right arm into prosthetic arms for the game's men and women, right and left:

```powershell
dotnet run --project tools\LimbImport -- tools\LimbImport\specs\tentacle.json <model.glb> ChocolateRoboticsExpansion\items\tentacle
```

It needs the game (`KENSHI_PATH`, or Steam's default path) for its skeletons and bodies. It writes `<name>_<R|L>_<male|female>.mesh`,
`<name>_d.dds` and `<name>_n.dds`.

## The model

One material, Y up, the arm hanging down, its front to +Z, the socket opening towards +X (the body). The size does not matter. A rig in the file is
not used: the game moves a worn limb with the wearer's own bones, so the tool gives each vertex the upper arm, forearm and hand. There are no finger
bones, so a hand keeps its shape.

## The spec

Fields are explained in `tools/LimbImport/ArmSpec.cs`.

- `shoulder`, `elbow` and `wrist` are the joints in the model. They go to the skeleton's, whatever the model's proportions.
- `sleeve` is the part over the stump. It gets a size of its own, is moved out until it lies over the body's skin, and takes its bones from the skin
  under it, so it moves with the shoulder.
- The colour texture's alpha says where the model is metal: the game draws a limb as metal where it is above 0.04.

## Tentacle Arm

`TentacleArm`, records 4050 (right), 4051 (left) and 4052 (material). Deft, good at thieving and swimming, weaker than other arms and poor with
crossbows. Nothing sells, drops or makes it yet; get one with the debug menu. Shoulder armour that lies close to the skin shows the sleeve through it.
