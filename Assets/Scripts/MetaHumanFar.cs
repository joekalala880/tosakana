using UnityEngine;

// V20: Joel's and Nzola's own bodies made light, for the people more than about 11 m from the camera (MetaHumanLod makes it, in
// Assets/ThirdParty/MetaHumans/Resources, not in git). One mesh instead of five, and only the bones that really move.
// Without this file the full bodies are used at every distance, as before.
public class MetaHumanFar : ScriptableObject
{
	[System.Serializable] public class Person
	{
		public Mesh mesh;
		public string[] bones;                  // by name, in the mesh's order
		public string[] part; public int[] sub; // each piece's material: that renderer's, that number
	}
	public Person man, woman;
}
