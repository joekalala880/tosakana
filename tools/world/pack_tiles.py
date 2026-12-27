"""Pack a region's world tiles into one compressed file (V20 storage work).

Each tile is compressed on its own (raw deflate, which .NET's DeflateStream reads), so the game can still stream one
tile at a time. The tiles are not changed: after packing, every tile is unpacked again and compared byte for byte with
the original file, and the pack is only kept if all of them match.

File layout (little-endian):
  "TKP1"  int32 count
  count x { int32 ix, int32 iz, int64 offset, int32 packedLength, int32 rawLength }
  the packed tiles, one after another

Usage: python3 -I pack_tiles.py <region folder with t_*.bin> <output tiles.pak>
"""
import os, struct, sys, time, zlib


def pack(src, out):
    names = sorted(f for f in os.listdir(src) if f.startswith("t_") and f.endswith(".bin"))
    head = 8 + len(names) * 24
    index, blobs, pos, raw_total = [], [], head, 0
    for f in names:
        _, ix, iz = os.path.splitext(f)[0].split("_")
        raw = open(os.path.join(src, f), "rb").read()
        c = zlib.compressobj(9, zlib.DEFLATED, -15, 9)
        z = c.compress(raw) + c.flush()
        index.append((int(ix), int(iz), pos, len(z), len(raw)))
        blobs.append(z); pos += len(z); raw_total += len(raw)
    tmp = out + ".tmp"
    with open(tmp, "wb") as w:
        w.write(b"TKP1" + struct.pack("<i", len(names)))
        for e in index: w.write(struct.pack("<iiqii", *e))
        for z in blobs: w.write(z)
    # check: every tile back, byte for byte
    data = open(tmp, "rb").read()
    assert data[:4] == b"TKP1" and struct.unpack_from("<i", data, 4)[0] == len(names)
    worst = 0.0
    for k, f in enumerate(names):
        ix, iz, off, plen, rlen = struct.unpack_from("<iiqii", data, 8 + k * 24)
        assert f == f"t_{ix}_{iz}.bin", f
        t = time.perf_counter()
        back = zlib.decompress(data[off:off + plen], -15)
        worst = max(worst, time.perf_counter() - t)
        if back != open(os.path.join(src, f), "rb").read():
            os.remove(tmp); sys.exit(f"MISMATCH in {f}: pack not written")
    os.replace(tmp, out)
    print(f"packed {len(names)} tiles: {raw_total / 1e6:.1f} MB in {len(names)} files -> {len(data) / 1e6:.1f} MB in one file "
          f"({len(data) / raw_total * 100:.0f} %); all {len(names)} tiles identical after unpacking; slowest unpack {worst * 1000:.2f} ms")


if __name__ == "__main__":
    pack(sys.argv[1], sys.argv[2])
