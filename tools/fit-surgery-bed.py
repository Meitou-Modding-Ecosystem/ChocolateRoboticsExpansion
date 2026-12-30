"""Fits the surgery bed model to the game's bed: python tools/fit-surgery-bed.py <source.glb> <target.glb> (needs numpy).

In the game's Bed (new_furniture01/bed1.mesh, units of 0.1 m before its scale 1.1) the frame is 26 long and 15.9 wide, the mattress 6.2 high.
The model's frame comes out as long and its mattress as high, at one scale; only the width is stretched more, to 1.1 times the Bed's. The table
with the tools stands past the head, so the whole is a quarter longer. The table and the drip are widened less, to keep their shape, and the
pillow is flattened: the game lays everyone flat, so a full one swallows the head.
"""
import json
import struct
import sys

import numpy as np

LENGTH, WIDTH = 26.0, 15.9 * 1.1
FRAME = (-0.565, 0.951)  # the frame's ends along X in the model, head first
TABLE = 1.25  # how much wider the table gets; the drip keeps its width
MATTRESS, PILLOW = -0.2, 0.4  # the mattress's top along Y in the model, and the share of the pillow's height above it that stays

data = open(sys.argv[1], "rb").read()
size = struct.unpack("<I", data[12:16])[0]
doc = json.loads(data[20:20 + size])
blob = bytearray(data[28 + size:])
attributes = doc["meshes"][0]["primitives"][0]["attributes"]


def view(name, columns):
    accessor = doc["accessors"][attributes[name]]
    start = doc["bufferViews"][accessor["bufferView"]].get("byteOffset", 0) + accessor.get("byteOffset", 0)
    return accessor, np.frombuffer(blob, "<f4", accessor["count"] * columns, start).reshape(-1, columns)


def step(value, low, high):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


accessor, at = view("POSITION", 3)
x, y, z = at.astype(float).T
even = LENGTH / (FRAME[1] - FRAME[0]) / 10  # metres per model unit
wide = WIDTH / (z.max() - z.min()) / 10
table = step(-x, 0.555, 0.575) * step(z, -0.235, -0.215)
drip = step(y, -0.03, 0.06)
across = wide * z
across += table * (even * TABLE * (z - 0.06) + wide * 0.06 - across)
across += drip * (even * (z + 0.25) - wide * 0.25 - across)
stretch = wide + table * (even * TABLE - wide) + drip * (even - wide)

for name, columns, power in (("NORMAL", 3, -1), ("TANGENT", 4, 1)):
    if name in attributes:
        bounds, v = view(name, columns)
        v[:, 2] *= (stretch / even) ** power
        v[:, :3] /= np.linalg.norm(v[:, :3], axis=1, keepdims=True)
        bounds["min"], bounds["max"] = v.min(0).tolist(), v.max(0).tolist()
rise = np.clip(y - MATTRESS, 0, 0.14) * (1 - PILLOW) * (1 - step(y, -0.06, 0.2))
y = y - rise * step(x, -0.505, -0.485) * step(-x, 0.25, 0.28)
at[:, 0], at[:, 1], at[:, 2] = even * x, even * y, across
accessor["min"], accessor["max"] = at.min(0).tolist(), at.max(0).tolist()

text = json.dumps(doc, separators=(",", ":")).encode()
text += b" " * (-len(text) % 4)
with open(sys.argv[2], "wb") as file:
    file.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(text) + 8 + len(blob)))
    file.write(struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(blob), b"BIN\0") + blob)
spans = (at.max(0) - at.min(0)) * 10
middle = (at.min(0)[0] + at.max(0)[0]) * 5
print(f"{spans[0]:.1f} long, {spans[2]:.1f} wide, {spans[1]:.1f} high; the frame's middle is {sum(FRAME) / 2 * even * 10 - middle:+.2f} along X from the whole's")
