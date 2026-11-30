using UnityEngine;

// Your clothes: the sapeur suit, the street look (Leopards football jersey, jeans, sneakers and a cap),
// or the pagne (wax print: a shirt for a man, a long dress for a woman).
// O = next outfit (when you are walking). The you sitting in the car wears the same.
public class PlayerLooks : MonoBehaviour
{
	public const int Sapeur = 0, Street = 1, Pagne = 2, OutfitCount = 3;
	public static readonly string[] OutfitNames = { "Sapeur", "Street", "Pagne" };

	public GameObject[] sapeurParts;   // hat, tie, sunglasses, gold chain...
	public GameObject[] streetParts;   // cap, jersey stripe and star...
	public GameObject[] pagneParts;    // the wax collar...
	[Header("Body parts that change color")]
	public Renderer[] swap;            // jacket/jersey, sleeves/arms, trousers/jeans, shoes/sneakers
	public Material[] sapeurMats;
	public Material[] streetMats;
	public Material[] pagneMats;
	public int outfit;

	public bool street { get { return outfit == Street; } }

	public string LookName
	{
		get
		{
			switch (outfit)
			{
				case Street: return "Street (Leopards jersey)";
				case Pagne: return "Pagne (wax print)";
				default: return "Sapeur (suit and hat)";
			}
		}
	}

	void Start() { Apply(); }

	public void SetStreet(bool on) { SetOutfit(on ? Street : Sapeur); }

	public void SetOutfit(int o)
	{
		outfit = ((o % OutfitCount) + OutfitCount) % OutfitCount;
		Apply();
	}

	public void Apply()
	{
		Show(sapeurParts, outfit == Sapeur);
		Show(streetParts, outfit == Street);
		Show(pagneParts, outfit == Pagne);
		if (swap != null)
		{
			Material[] mats = outfit == Street ? streetMats : outfit == Pagne && pagneMats != null && pagneMats.Length > 0 ? pagneMats : sapeurMats;
			for (int i = 0; i < swap.Length && mats != null && i < mats.Length; i++)
				if (swap[i] != null && mats[i] != null)
					swap[i].sharedMaterial = mats[i];
		}
		// Your look (man / woman, skin, hair) goes on top of the clothes
		Appearance a = GetComponent<Appearance>();
		if (a != null) a.AfterClothes();
	}

	static void Show(GameObject[] parts, bool on)
	{
		if (parts != null)
			foreach (GameObject g in parts) if (g != null) g.SetActive(on);
	}

	// What you wear on your body right now (for the checks): "Leopards Blue", "Sapeur Jacket"...
	public string TopMaterial { get { return swap != null && swap.Length > 0 && swap[0] != null ? swap[0].sharedMaterial.name : ""; } }
}
