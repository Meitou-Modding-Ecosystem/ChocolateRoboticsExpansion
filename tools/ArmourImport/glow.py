# Makes green glass glow, the rocket helmet's lenses and the Berserker's vials (docs/armour-models.md): rewrites a piece's DXT1 normal map as DXT5 with
# alpha 255 everywhere but on the diffuse map's green patches, where a lower alpha glows on a material of type 4 (EMISSIVE). Run it again after
# every import of the piece, which writes the normal map without it. Needs numpy, scipy and Pillow.
#   python glow.py <piece_d.dds> <piece_n.dds> [alpha, 128 to 254: lower glows more] [vials]
# The lenses are a deep green (170), the vials a bright yellow-green (190, fainter as they are brighter).
import struct, sys
import numpy as np
from PIL import Image
from scipy import ndimage

diffuse_path, normal_path = sys.argv[1:3]
glow = int(sys.argv[3]) if len(sys.argv) > 3 else 170
assert 128 <= glow < 255, 'below 128 an older engine cuts the lenses out as holes'

a = np.array(Image.open(diffuse_path).convert('RGB'), int)
r, g, b = a[..., 0], a[..., 1], a[..., 2]
vials = sys.argv[4:] == ['vials']
patches, _ = ndimage.label((g > r + 8) & (g > b + 40) & (g > 100) if vials else (g > r + 12) & (g > b + 4))
sizes = np.bincount(patches.ravel()); sizes[0] = 0
lenses = (sizes >= 60)[patches]                       # smaller green specks are paint and rust, not glass
assert lenses.any(), 'no green patch in the diffuse map'

data = open(normal_path, 'rb').read()
header, blocks = bytearray(data[:128]), data[128:]
assert header[84:88] == b'DXT1', 'the normal map is not DXT1 (already glowing?)'
height, width = struct.unpack_from('<II', header, 12)
mips = max(1, struct.unpack_from('<I', header, 28)[0])
mask = Image.fromarray(np.where(lenses, glow, 255).astype(np.uint8))

out, at = bytearray(), 0
for mip in range(mips):
    w, h = max(1, width >> mip), max(1, height >> mip)
    alpha = np.array(mask.resize((w, h), Image.BOX))
    for y in range(0, h, 4):
        for x in range(0, w, 4):
            tile = alpha[y:y + 4, x:x + 4]
            tile = np.pad(tile, ((0, 4 - tile.shape[0]), (0, 4 - tile.shape[1])), 'edge').ravel().astype(int)
            hi, lo = int(tile.max()), int(tile.min())
            bits = 0
            if hi != lo:                              # a0 > a1: eight steps from a0 to a1
                steps = [hi, lo] + [((7 - i) * hi + i * lo) // 7 for i in range(1, 7)]
                for i, v in enumerate(tile):
                    bits |= min(range(8), key=lambda s: abs(steps[s] - v)) << (3 * i)
            out += bytes((hi, lo)) + bits.to_bytes(6, 'little')
            c0, c1, indices = struct.unpack_from('<HHI', blocks, at); at += 8
            if c0 < c1:                               # DXT1's three-colour block; DXT5 always reads four
                c0, c1 = c1, c0
                indices ^= 0x55555555 & ~(indices >> 1)   # swaps 0 and 1; the midpoint (2) and black (3) stay near
            out += struct.pack('<HHI', c0, c1, indices)

header[84:88] = b'DXT5'
struct.pack_into('<I', header, 20, max(1, (width + 3) // 4) * max(1, (height + 3) // 4) * 16)
open(normal_path, 'wb').write(header + out)
print(f'{normal_path}: {int(lenses.sum())} glowing texels at alpha {glow}')
