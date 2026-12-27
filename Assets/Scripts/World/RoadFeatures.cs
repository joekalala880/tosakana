using UnityEngine;

// Version 19c: the potholes of the dirt streets, the same formula as the DirtRoad shader, so a wheel drops into the hole you see.
public static class RoadFeatures
{
	public const float Cell = 2.5f, Share = 0.16f, MaxDepth = 0.11f;   // (Share = the shader's _Potholes)

	public static float Hash(int x, int y, int k)
	{
		unchecked
		{
			uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(k * 83492791);
			h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
			return (h & 0xFFFFFFu) / 16777216f;
		}
	}

	// 0 = no hole, 1 = the deepest middle; real (not floating-origin) world x, z
	public static float Pothole(float x, float z)
	{
		int cx = Mathf.FloorToInt(x / Cell), cz = Mathf.FloorToInt(z / Cell);
		if (Hash(cx, cz, 0) >= Share) return 0f;
		float r = 0.35f + 0.5f * Hash(cx, cz, 3);
		float mx = (cx + 0.5f) * Cell + (Hash(cx, cz, 1) - 0.5f) * (Cell - 2f * r), mz = (cz + 0.5f) * Cell + (Hash(cx, cz, 2) - 0.5f) * (Cell - 2f * r);
		float dx = (x - mx) / r, dz = (z - mz) * 1.35f / r;
		return Mathf.Clamp01(1f - (dx * dx + dz * dz));
	}

	// how far a wheel of this radius drops into the hole (a big wheel bridges small holes)
	public static float WheelDrop(Vector3 real, float wheelR)
	{
		float d = Pothole(real.x, real.z);
		return d * MaxDepth * Mathf.Clamp01(0.9f / Mathf.Max(0.2f, wheelR * 2f));
	}
}
