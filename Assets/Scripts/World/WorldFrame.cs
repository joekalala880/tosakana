using System;
using UnityEngine;

// The Kinshasa world frame (1 Unity unit = 1 meter, x = east, z = north, y = up).
// UTM zone 33S (WGS84 transverse Mercator, Krueger series, same result as PROJ to the nanometer), shifted so the
// origin is the Gombe origin (lat -4.3045, lon 15.3060), divided by the UTM scale there and turned by the grid
// convergence there, so true north is +z at the origin. The Python pipeline (tools/world/tiler.py) uses the same frame.
public static class WorldFrame
{
	public const double OriginLat = -4.3045, OriginLon = 15.3060;

	const double A = 6378137.0, F = 1.0 / 298.257223563, K0utm = 0.9996, FalseE = 500000.0, FalseN = 10000000.0;
	static readonly double Lon0 = 15.0 * Math.PI / 180.0;
	static readonly double N, AA, E;
	static readonly double[] Al = new double[4], Be = new double[4];
	static readonly double E0, N0, K, Cos, Sin;

	static WorldFrame()
	{
		N = F / (2 - F);
		double n2 = N * N, n3 = n2 * N, n4 = n3 * N;
		AA = A / (1 + N) * (1 + n2 / 4 + n4 / 64);
		E = Math.Sqrt(F * (2 - F));
		Al[0] = N / 2 - 2 * n2 / 3 + 5 * n3 / 16 + 41 * n4 / 180;
		Al[1] = 13 * n2 / 48 - 3 * n3 / 5 + 557 * n4 / 1440;
		Al[2] = 61 * n3 / 240 - 103 * n4 / 140;
		Al[3] = 49561 * n4 / 161280;
		Be[0] = N / 2 - 2 * n2 / 3 + 37 * n3 / 96 - n4 / 360;
		Be[1] = n2 / 48 + n3 / 15 - 437 * n4 / 1440;
		Be[2] = 17 * n3 / 480 - 37 * n4 / 840;
		Be[3] = 4397 * n4 / 161280;
		Utm(OriginLat, OriginLon, out E0, out N0);
		// scale and grid convergence at the origin, measured from the projection itself (tiny steps)
		const double d = 1e-5;
		Utm(OriginLat + d, OriginLon, out double en, out double nn);
		Utm(OriginLat - d, OriginLon, out double es, out double ns);
		double de = en - es, dn = nn - ns;
		double gamma = Math.Atan2(de, dn);                                  // grid direction of true north
		double meters = 2 * d * Math.PI / 180.0 * MeridianRadius(OriginLat);
		K = Math.Sqrt(de * de + dn * dn) / meters;
		Cos = Math.Cos(gamma); Sin = Math.Sin(gamma);
	}

	static double MeridianRadius(double latDeg)
	{
		double s = Math.Sin(latDeg * Math.PI / 180.0), e2 = F * (2 - F);
		return A * (1 - e2) / Math.Pow(1 - e2 * s * s, 1.5);
	}

	// WGS84 lat/lon -> UTM 33S easting / northing (meters)
	public static void Utm(double lat, double lon, out double east, out double north)
	{
		double phi = lat * Math.PI / 180.0, lam = lon * Math.PI / 180.0 - Lon0;
		double t = Math.Sinh(Atanh(Math.Sin(phi)) - E * Atanh(E * Math.Sin(phi)));
		double xi = Math.Atan2(t, Math.Cos(lam)), eta = Atanh(Math.Sin(lam) / Math.Sqrt(1 + t * t));
		double x = eta, y = xi;
		for (int j = 0; j < 4; j++)
		{
			double k = 2 * (j + 1);
			x += Al[j] * Math.Cos(k * xi) * Math.Sinh(k * eta);
			y += Al[j] * Math.Sin(k * xi) * Math.Cosh(k * eta);
		}
		east = FalseE + K0utm * AA * x;
		north = FalseN + K0utm * AA * y;
	}

	// UTM 33S -> WGS84 lat/lon
	public static void FromUtm(double east, double north, out double lat, out double lon)
	{
		double xi = (north - FalseN) / (K0utm * AA), eta = (east - FalseE) / (K0utm * AA);
		double x = xi, y = eta;
		for (int j = 0; j < 4; j++)
		{
			double k = 2 * (j + 1);
			x -= Be[j] * Math.Sin(k * xi) * Math.Cosh(k * eta);
			y -= Be[j] * Math.Cos(k * xi) * Math.Sinh(k * eta);
		}
		double chi = Math.Asin(Math.Sin(x) / Math.Cosh(y));
		// conformal latitude -> geodetic latitude (a few Newton steps)
		double phi = chi;
		for (int i = 0; i < 6; i++)
			phi = 2 * Math.Atan(Math.Tan(Math.PI / 4 + chi / 2) * Math.Pow((1 + E * Math.Sin(phi)) / (1 - E * Math.Sin(phi)), E / 2)) - Math.PI / 2;
		lat = phi * 180.0 / Math.PI;
		lon = (Lon0 + Math.Atan2(Math.Sinh(y), Math.Cos(x))) * 180.0 / Math.PI;
	}

	// lat/lon -> world x (east), z (north) in meters, double precision
	public static void ToWorld(double lat, double lon, out double x, out double z)
	{
		Utm(lat, lon, out double e, out double n);
		double de = (e - E0) / K, dn = (n - N0) / K;
		x = de * Cos - dn * Sin;
		z = de * Sin + dn * Cos;
	}

	public static Vector3 ToWorld(double lat, double lon, float y = 0f)
	{
		ToWorld(lat, lon, out double x, out double z);
		return new Vector3((float)x, y, (float)z);
	}

	public static void ToLatLon(double x, double z, out double lat, out double lon)
	{
		double de = x * Cos + z * Sin, dn = -x * Sin + z * Cos;
		FromUtm(de * K + E0, dn * K + N0, out lat, out lon);
	}

	static double Atanh(double v) { return 0.5 * Math.Log((1 + v) / (1 - v)); }
}
