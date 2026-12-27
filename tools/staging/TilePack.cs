using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

// Version 20 (storage): reads world tiles out of one packed file (tools/world/pack_tiles.py) instead of 16,616 small files.
// Each tile is compressed on its own, so streaming still reads one tile at a time. Safe to call from worker threads:
// every read opens its own file handle.
public sealed class TilePack
{
	public struct Entry { public long offset; public int packed, raw; }
	readonly string path;
	readonly Dictionary<long, Entry> index = new Dictionary<long, Entry>();

	public static long Key(int ix, int iz) { return ((long)ix << 32) ^ (uint)iz; }
	public IEnumerable<long> Keys => index.Keys;
	public int Count => index.Count;

	public TilePack(string path)
	{
		this.path = path;
		using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
		using (var r = new BinaryReader(f))
		{
			if (new string(r.ReadChars(4)) != "TKP1") throw new IOException("not a Tosakana tile pack: " + path);
			int n = r.ReadInt32();
			for (int k = 0; k < n; k++)
			{
				int ix = r.ReadInt32(), iz = r.ReadInt32();
				index[Key(ix, iz)] = new Entry { offset = r.ReadInt64(), packed = r.ReadInt32(), raw = r.ReadInt32() };
			}
		}
	}

	public bool Has(int ix, int iz) { return index.ContainsKey(Key(ix, iz)); }

	public byte[] Read(int ix, int iz)
	{
		Entry e = index[Key(ix, iz)];
		byte[] packed = new byte[e.packed];
		using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			f.Seek(e.offset, SeekOrigin.Begin);
			int got = 0;
			while (got < e.packed) { int k = f.Read(packed, got, e.packed - got); if (k <= 0) throw new EndOfStreamException(path); got += k; }
		}
		byte[] raw = new byte[e.raw];
		using (var d = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
		{
			int got = 0;
			while (got < e.raw) { int k = d.Read(raw, got, e.raw - got); if (k <= 0) throw new EndOfStreamException("tile " + ix + "_" + iz); got += k; }
		}
		return raw;
	}
}
