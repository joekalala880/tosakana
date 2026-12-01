using UnityEngine;

// The materials of the streamed Kinshasa world (Resources/World/WorldLook). Made by Tools → Tosakana → World Look.
public class WorldLook : ScriptableObject
{
	public Material ground;       // Tosakana/WorldTerrain (land cover colors)
	public Material asphalt;
	public Material dirt;         // red earth tracks and paths
	public Material[] walls;      // Tosakana/Building materials (walls, windows and roofs)
	public Material water;        // rivers, Pool Malebo
}
