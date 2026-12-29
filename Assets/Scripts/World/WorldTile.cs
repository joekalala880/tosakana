using System;
using System.IO;
using System.Text;
using UnityEngine;

// One 512 m x 512 m tile of the Kinshasa world, read from the file the pipeline wrote (tools/world/tiler.py).
// Pure data: safe to read on a worker thread.
public class WorldTile
{
	public int ix, iz;
	public float size;
	public int heightN, coverN;
	public ushort[] heights;      // cm above hBase
	public byte[] cover;          // ESA WorldCover classes
	public Road[] roads;
	public Building[] buildings;
	public Place[] places;
	public string[] names;
	public Water[] water = new Water[0];   // version 2: water surfaces (rivers, Pool Malebo, lakes) as triangles
	public struct Water { public float level; public Vector2 a, b, c; }

	public struct Road { public byte cls, flags, lanes; public float width; public int name; public Vector2[] pts;
		public bool Unpaved { get { return (flags & 16) != 0; } } }   // (Version 19c: tagged dirt, sand or unpaved in OpenStreetMap)
	public struct Building { public byte kind, levels; public float height; public Vector2[] pts; }
	public struct Place { public byte kind; public int name; public Vector2 at; }

	public static WorldTile Read(byte[] data)
	{
		using (BinaryReader r = new BinaryReader(new MemoryStream(data)))
		{
			if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "TKW1") throw new InvalidDataException("not a Kinshasa world tile");
			int version = r.ReadUInt16();
			WorldTile t = new WorldTile { ix = r.ReadInt32(), iz = r.ReadInt32(), size = r.ReadSingle() };
			t.heightN = r.ReadUInt16();
			t.heights = new ushort[t.heightN * t.heightN];
			for (int i = 0; i < t.heights.Length; i++) t.heights[i] = r.ReadUInt16();
			t.coverN = r.ReadUInt16();
			t.cover = r.ReadBytes(t.coverN * t.coverN);
			t.roads = new Road[r.ReadUInt32()];
			for (int i = 0; i < t.roads.Length; i++)
			{
				Road d = new Road { cls = r.ReadByte(), flags = r.ReadByte(), lanes = r.ReadByte(), width = r.ReadSingle(), name = r.ReadInt32() };
				d.pts = Points(r, r.ReadUInt16());
				t.roads[i] = d;
			}
			t.buildings = new Building[r.ReadUInt32()];
			for (int i = 0; i < t.buildings.Length; i++)
			{
				Building b = new Building { kind = r.ReadByte(), levels = r.ReadByte(), height = r.ReadSingle() };
				b.pts = Points(r, r.ReadUInt16());
				t.buildings[i] = b;
			}
			t.places = new Place[r.ReadUInt32()];
			for (int i = 0; i < t.places.Length; i++) t.places[i] = new Place { kind = r.ReadByte(), name = r.ReadInt32(), at = new Vector2(r.ReadSingle(), r.ReadSingle()) };
			t.names = new string[r.ReadUInt32()];
			for (int i = 0; i < t.names.Length; i++) t.names[i] = Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
			if (version >= 2)
			{
				t.water = new Water[r.ReadUInt32()];
				for (int i = 0; i < t.water.Length; i++)
					t.water[i] = new Water { level = r.ReadSingle(), a = new Vector2(r.ReadSingle(), r.ReadSingle()), b = new Vector2(r.ReadSingle(), r.ReadSingle()), c = new Vector2(r.ReadSingle(), r.ReadSingle()) };
			}
			return t;
		}
	}

	static Vector2[] Points(BinaryReader r, int n)
	{
		Vector2[] p = new Vector2[n];
		for (int i = 0; i < n; i++) p[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
		return p;
	}

	// V20p: the map files put the ground 3 m down under the hand-built Gombe. Between the last hidden point and the first real one the
	// streets just outside Gombe sank with it: a dip of up to 1.5 m at its edge. The outermost hidden points come up to 20 cm under
	// Gombe's ground, so the streets arrive level. (By position, not by neighbours in the file: both tiles at a seam agree.)
	public int LevelGombeEdge(Rect gombe, float yOffset)
	{
		if (gombe.width <= 0f || !gombe.Overlaps(new Rect(ix * size, iz * size, size, size))) return 0;
		float step = size / (heightN - 1); int changed = 0; Rect deep = Rect.MinMaxRect(gombe.xMin + step, gombe.yMin + step, gombe.xMax - step, gombe.yMax - step);
		for (int z = 0; z < heightN; z++) for (int x = 0; x < heightN; x++)
		{
			Vector2 p = new Vector2(ix * size + x * step, iz * size + z * step); int i = z * heightN + x;
			if (!gombe.Contains(p) || deep.Contains(p) || Mathf.Abs(heights[i] * 0.01f + yOffset + 3f) > 0.05f) continue;   // (the river's bed lies deeper: leave it)
			heights[i] = (ushort)Mathf.Clamp(Mathf.RoundToInt((-0.2f - yOffset) * 100f), 0, 65535); changed++;
		}
		return changed;
	}

	// The ground height (world y) at a point inside the tile (local meters), bilinear
	public float Height(float lx, float lz, float yOffset)
	{
		float step = size / (heightN - 1);
		float fx = Mathf.Clamp(lx / step, 0, heightN - 1.001f), fz = Mathf.Clamp(lz / step, 0, heightN - 1.001f);
		int x0 = (int)fx, z0 = (int)fz;
		float tx = fx - x0, tz = fz - z0;
		float h00 = heights[z0 * heightN + x0], h10 = heights[z0 * heightN + x0 + 1];
		float h01 = heights[(z0 + 1) * heightN + x0], h11 = heights[(z0 + 1) * heightN + x0 + 1];
		float h = Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);
		return h * 0.01f + yOffset;
	}

	public enum Surface { Paved, Dirt, OffRoad }
	// What a wheel stands on at a point inside the tile: the biggest road there wins (as it is drawn)
	public Surface SurfaceAt(float lx, float lz)
	{
		Vector2 p = new Vector2(lx, lz);
		int best = 99; bool dirt = false;
		foreach (Road r in roads)
		{
			if (r.cls >= best || r.pts.Length < 2 || (r.flags & 8) != 0) continue;
			float h = r.width * 0.5f + 0.3f; h *= h;
			for (int i = 1; i < r.pts.Length; i++)
			{
				Vector2 a = r.pts[i - 1], d = r.pts[i] - a;
				float k = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(0.01f, d.sqrMagnitude));
				if ((a + d * k - p).sqrMagnitude > h) continue;
				best = r.cls; dirt = (r.cls >= 8 && r.cls <= 10) || r.Unpaved; break;
			}
		}
		return best == 99 ? Surface.OffRoad : dirt ? Surface.Dirt : Surface.Paved;
	}

	public byte CoverAt(float lx, float lz)
	{
		int cx = Mathf.Clamp((int)(lx / size * coverN), 0, coverN - 1), cz = Mathf.Clamp((int)(lz / size * coverN), 0, coverN - 1);
		return cover[cz * coverN + cx];
	}
}
