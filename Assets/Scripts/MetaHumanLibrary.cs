using UnityEngine;

// Version 17: where the game finds the MetaHuman prefabs at run time. Tools → Tosakana → Set Up MetaHumans writes
// it to Assets/ThirdParty/MetaHumans/Resources (not in git, like the MetaHumans themselves). Without it the game
// keeps the simple people.
public class MetaHumanLibrary : ScriptableObject
{
	public GameObject man;     // MetaHuman Joel
	public GameObject woman;   // MetaHuman Nzola
}
