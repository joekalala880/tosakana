using System.Collections.Generic;
using UnityEngine;

// Version 17 step 6: the Kinshasa street at eye level. Shop fronts with rolling shutters and colored signs on the avenues,
// parcel walls with metal gates in front of the houses of the small streets, and electric poles with sagging wires.
public static partial class CityBuilder
{
	static Material[] shutterMats, signMats, gateMats, parcelMats;
	static Material poleMat, wireMat;
	public static int Shops, Parcels, Poles;

	static void StreetLifeMaterials()
	{
		shutterMats = new[]
		{
			Mat("Shutter Steel", new Color(0.55f, 0.57f, 0.6f), 0.55f), Mat("Shutter Blue", new Color(0.15f, 0.3f, 0.55f), 0.4f),
			Mat("Shutter Green", new Color(0.18f, 0.42f, 0.3f), 0.4f), Mat("Shutter Rust", new Color(0.45f, 0.25f, 0.16f), 0.3f),
		};
		signMats = new[]
		{
			Mat("Sign Red", new Color(0.82f, 0.08f, 0.1f), 0.5f), Mat("Sign Yellow", new Color(0.98f, 0.78f, 0.1f), 0.5f),
			Mat("Sign Orange", new Color(0.98f, 0.45f, 0.05f), 0.5f), Mat("Sign Blue", new Color(0.05f, 0.35f, 0.8f), 0.5f),
			Mat("Sign Green", new Color(0.08f, 0.6f, 0.3f), 0.5f), Mat("Sign White", new Color(0.92f, 0.92f, 0.9f), 0.5f),
		};
		gateMats = new[]
		{
			Mat("Gate Blue", new Color(0.12f, 0.3f, 0.62f), 0.45f), Mat("Gate Green", new Color(0.1f, 0.42f, 0.25f), 0.45f),
			Mat("Gate Black", new Color(0.08f, 0.08f, 0.09f), 0.5f), Mat("Gate Red", new Color(0.55f, 0.1f, 0.08f), 0.45f),
		};
		parcelMats = new[]
		{
			GroundMat("Parcel Wall Cream", "plastered_wall_02", 3f, new Color(0.92f, 0.85f, 0.7f), 0.05f),
			GroundMat("Parcel Wall Ochre", "painted_plaster_wall", 3f, new Color(0.88f, 0.68f, 0.45f), 0.05f),
			GroundMat("Parcel Wall Grey", "white_plaster_rough_02", 3f, new Color(0.75f, 0.74f, 0.72f), 0.05f),
		};
		foreach (Material m in parcelMats) m.SetFloat("_Cull", 0f);
		poleMat = Mat("Concrete Pole", new Color(0.62f, 0.6f, 0.56f), 0.1f);
		wireMat = Mat("Electric Wire", new Color(0.05f, 0.05f, 0.05f), 0.3f);
		wireMat.SetFloat("_Cull", 0f);
	}

	// Rolling shutters and a colored sign over each shop on the ground floor (front = the side facing the street)
	static void ShopFronts(Vector3 frontStart, Vector3 along, float width, Vector3 outward)
	{
		curTile = TileOf(frontStart + along * width / 2f);
		float yaw = Quaternion.LookRotation(along).eulerAngles.y;
		Vector3 o = outward * 0.06f;
		int bays = Mathf.Max(1, Mathf.FloorToInt(width / 4.2f));
		float bay = width / bays;
		for (int b = 0; b < bays; b++)
		{
			Vector3 mid = frontStart + along * (bay * (b + 0.5f)) + o;
			Material shutter = shutterMats[rng.Next(shutterMats.Length)];
			Box(Part("Shutters " + shutter.name, shutter, false), mid + Vector3.up * SidewalkY, new Vector3(0.08f, 2.6f, bay - 0.5f), yaw);   // (a box turned to the street: z goes along the street)
			// the sign board (a dark frame) with the shop's name on it
			Box(Part("Shop Sign Frames", tankMat, false), mid + outward * 0.08f + Vector3.up * 3.3f, new Vector3(0.14f, 0.9f, bay - 0.2f), yaw);
			float half = (bay - 0.4f) / 2f;
			Vector3 faceRight = new Vector3(along.z, 0, -along.x);   // which way a quad along "along" faces
			Vector3 right = Vector3.Dot(faceRight, outward) > 0f ? along : -along;
			SignQuad(Part("Shop Names", signAtlasMat, false), mid - right * half + outward * 0.17f + Vector3.up * 3.33f, right * (half * 2f), Vector3.up * 0.84f, rng.Next(ShopNames.Length));
			Shops++;
		}
		if (Shops % 40 < bays) Marker("Shop Marker", frontStart + along * width / 2f + outward * 6f, -outward);
	}

	// An empty object that marks a place (the picture check uses them to find shops and yards)
	static void Marker(string name, Vector3 at, Vector3 look)
	{
		GameObject m = new GameObject(name);
		m.transform.SetParent(TileRoot(TileOf(at)));
		m.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look));
	}

	// A parcel: a wall along the street with a metal gate, and side walls back to the house
	static void ParcelWall(Vector3 lineStart, Vector3 along, float width, float yard, Vector3 inward)
	{
		curTile = TileOf(lineStart + along * width / 2f);
		Material wall = parcelMats[rng.Next(parcelMats.Length)];
		MeshPart w = Part("Parcel Walls " + wall.name, wall, true);
		float yaw = Quaternion.LookRotation(along).eulerAngles.y;
		float gate = Mathf.Min(3.2f, width * 0.35f);
		float gateAt = width * (0.3f + (float)rng.NextDouble() * 0.4f);
		float left = gateAt - gate / 2f, right = width - (gateAt + gate / 2f);
		Vector3 up = Vector3.up * 0.02f;
		if (left > 0.3f) Box(w, lineStart + along * (left / 2f) + up, new Vector3(0.22f, 2.3f, left), yaw);
		if (right > 0.3f) Box(w, lineStart + along * (width - right / 2f) + up, new Vector3(0.22f, 2.3f, right), yaw);
		float sideYaw = Quaternion.LookRotation(inward).eulerAngles.y;
		Box(w, lineStart + inward * (yard / 2f) + up, new Vector3(0.22f, 2.3f, yard), sideYaw);
		Box(w, lineStart + along * width + inward * (yard / 2f) + up, new Vector3(0.22f, 2.3f, yard), sideYaw);
		// sometimes a painted ad on the wall facing the street
		if (left > 3.2f && rng.NextDouble() < 0.18)
		{
			float adW = Mathf.Min(left - 0.8f, 5.5f);
			Vector3 street = -inward;
			Vector3 faceRight = new Vector3(along.z, 0, -along.x);
			Vector3 adRight = Vector3.Dot(faceRight, street) > 0f ? along : -along;
			Vector3 startAt = Vector3.Dot(adRight, along) > 0f ? lineStart + along * 0.4f : lineStart + along * (0.4f + adW);
			SignQuad(Part("Wall Ads", signAtlasMat, false), startAt + street * 0.13f + Vector3.up * 0.5f, adRight * adW, Vector3.up * 1.4f, ShopNames.Length + rng.Next(AdNames.Length));
			Ads++;
		}
		Material g = gateMats[rng.Next(gateMats.Length)];
		Box(Part("Gates " + g.name, g, true), lineStart + along * gateAt + up, new Vector3(0.12f, 2.15f, gate), yaw);
		Parcels++;
		if (Parcels % 40 == 0) Marker("Yard Marker", lineStart + along * width / 2f - inward * 9f, inward);
	}

	// Concrete electric poles with two sagging wires along the neighborhood streets
	static void ElectricPoles(RoadInfo r)
	{
		if (r.rank > 1 || r.kind == "service") return;
		List<Vector3> pts = r.pts;
		float off = r.w / 2f + SidewalkWidth(r.rank) - 0.4f;
		Vector3 prevA = Vector3.zero, prevB = Vector3.zero;
		bool chain = false;
		for (int i = 3; i < pts.Count - 3; i += 18)   // every 36 m
		{
			if (r.nearJunction[i] || !Inside(pts[i], -10f)) { chain = false; continue; }
			Vector3 along = (pts[i + 1] - pts[i - 1]).normalized;
			Vector3 side = SideAt(pts, i);
			Vector3 at = pts[i] + side * off + Vector3.up * SidewalkY;
			if (OnOtherRoad(r, at, 0.3f)) { chain = false; continue; }
			curTile = TileOf(at);
			float yaw = Quaternion.LookRotation(along).eulerAngles.y;
			MeshPart poles = Part("Electric Poles", poleMat, false);
			Box(poles, at, new Vector3(0.24f, 8.6f, 0.24f), yaw);
			Box(poles, at + Vector3.up * 8.1f, new Vector3(0.14f, 0.14f, 1.9f), yaw + 90f);   // the cross arm (across the street)
			Vector3 a = at + Vector3.up * 8.25f + side * 0.8f, b = at + Vector3.up * 8.25f - side * 0.8f;
			if (chain)
			{
				Wire(prevA, a);
				Wire(prevB, b);
			}
			prevA = a; prevB = b;
			chain = true;
			Poles++;
		}
	}

	// A wire hangs down in the middle (a little curve made of 6 pieces)
	static void Wire(Vector3 a, Vector3 b)
	{
		curTile = TileOf((a + b) / 2f);
		MeshPart w = Part("Wires", wireMat, false);
		float sag = Vector3.Distance(a, b) * 0.025f;
		Vector3 prev = a;
		for (int k = 1; k <= 6; k++)
		{
			float t = k / 6f;
			Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
			Vector3 d = (p - prev).normalized;
			Vector3 s = Vector3.Cross(d, Vector3.up).normalized * 0.025f;
			Vector3 u = Vector3.up * 0.025f;
			Quad(w, prev - s, prev + s, p + s, p - s);   // flat piece
			Quad(w, prev - u, prev + u, p + u, p - u);   // standing piece
			prev = p;
		}
	}
}
