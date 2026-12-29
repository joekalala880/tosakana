#!/usr/bin/env python3
"""V20 step 6: the Gombe market stall positions, for their colliders (StallColliders.cs).

GombeMergeProps merged every stall into one mesh per umbrella colour ("Merged Props Stall Red"...), so the separate
tables are gone. Each umbrella is still its own flat disc (2.6 m across, 0.1 m thick, top 2.45 m above the ground)
inside those meshes. This reads the merged mesh assets of the Gombe tile scenes and writes the ground point under each
umbrella, in tile coordinates (the merged objects sit at the tile root with no offset), one tile per line:

    17_1 x,y,z x,y,z ...

Usage: gombe_stalls.py <TosakanaWorld>/Assets/Gombe/Merged <output .txt>
"""
import glob, os, re, struct, sys

def umbrellas(path):
    s = open(path).read()
    n = int(re.search(r'm_VertexCount: (\d+)', s).group(1))
    size = int(re.search(r'm_DataSize: (\d+)', s).group(1))
    data = bytes.fromhex(re.search(r'_typelessdata: ([0-9a-f]+)', s).group(1))
    stride = size // n   # position is the first 3 floats of stream 0
    pos = [struct.unpack_from('<3f', data, i * stride) for i in range(n)]
    ib = bytes.fromhex(re.search(r'm_IndexBuffer: ([0-9a-f]+)', s).group(1))
    wide = re.search(r'm_IndexFormat: (\d)', s).group(1) == '1'
    idx = struct.unpack('<%d%s' % (len(ib) // (4 if wide else 2), 'I' if wide else 'H'), ib)
    parent = list(range(n))
    def root(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]; x = parent[x]
        return x
    seen = {}
    for i, p in enumerate(pos):   # a cylinder's caps and sides have separate vertices at the same place
        k = tuple(round(c * 50) for c in p)
        if k in seen: parent[root(i)] = root(seen[k])
        else: seen[k] = i
    for t in range(0, len(idx) - 2, 3):
        a = root(idx[t]); parent[root(idx[t + 1])] = a; parent[root(idx[t + 2])] = a
    parts = {}
    for i, p in enumerate(pos): parts.setdefault(root(i), []).append(p)
    out = []
    for ps in parts.values():
        xs, ys, zs = [p[0] for p in ps], [p[1] for p in ps], [p[2] for p in ps]
        sx, sy, sz = max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)
        if sy > 0.3 or not 1.8 < sx < 3.4 or abs(sx - sz) > 0.4: continue   # not an umbrella
        out.append(((max(xs) + min(xs)) / 2, max(ys) - 2.45, (max(zs) + min(zs)) / 2))
    return out

def main(folder, dest):
    tiles = {}
    for f in sorted(glob.glob(os.path.join(folder, 'Gombe_Tile_*_Stall_*.asset'))):
        tile = re.match(r'Gombe_Tile_(\d+_\d+)_', os.path.basename(f)).group(1)
        tiles.setdefault(tile, []).extend(umbrellas(f))
    with open(dest, 'w') as o:
        for t in sorted(tiles):
            if tiles[t]: o.write(t + ' ' + ' '.join('%.2f,%.2f,%.2f' % p for p in tiles[t]) + '\n')
    print('stalls: %d in %d tiles -> %s' % (sum(len(v) for v in tiles.values()), len(tiles), dest))

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
