# TOSAKANA: shopping list for realistic assets

Your Unity version: **2022.3.62f2**. Check every item below on its store page **before you buy**:
1. **Price:** prices and sales change often.
2. **"Render pipeline compatibility" table:** it must say *Compatible* for **2022.3** with **URP** (see step 0) and ideally Built-in too.
3. **Screenshots and reviews:** make sure the pack looks realistic, not low-poly.
4. **License:** Asset Store packs use the *Standard Unity Asset Store EULA*, which allows them in a game you sell. You may **not** share the files themselves.

> ⚠️ **Never push bought assets to the public GitHub repo.** Your repo is public, so pushing them would share files the license says you can't share. Put them in `Assets/ThirdParty/`; I'll add that folder to `.gitignore` before you import anything.

---

## 0. First: the render pipeline (free, from Unity)

**URP (Universal Render Pipeline)** gives GTA-like light (soft shadows, bloom, color grading, reflections), and most realistic packs support it. The game uses the old *Built-in* pipeline today, and I'll move it to URP for you (my custom building shader gets rewritten). HDRP looks even better but is heavier on a Mac and fewer packs support it.
→ **Do this before importing the bought packs.**

## 1. Roads, highways, sidewalks

| Pack | Link | Price (check) | Notes |
|---|---|---|---|
| **EasyRoads3D Pro v3** | https://assetstore.unity.com/packages/tools/terrain/easyroads3d-pro-v3-469 | $45 (often 50% off) | The standard road tool: highways, bridges, crossroads, sidewalks. Supports Unity 2019.4 → Unity 6; URP/HDRP support packs are included |
| HD Roads add-on (optional) | https://assetstore.unity.com/packages/2d/textures-materials/roads/easyroads3d-pro-add-on-hd-roads-118774 | ~$15 | Better road textures. Needs EasyRoads3D Pro |

## 2. Cars, minibuses, vans, trucks, yellow taxis

| Pack | Link | Price (check) | Notes |
|---|---|---|---|
| **Realistic Cars Pack - Mobile Ready** | https://assetstore.unity.com/packages/3d/vehicles/land/realistic-cars-pack-mobile-ready-332880 | ~$20 | Released Sep 2025. Light enough for 30+ cars in traffic |
| **CLS Minibus Passenger** | https://assetstore.unity.com/packages/3d/vehicles/cls-minibus-passenger-385852 | check | The listing says Built-in **and URP compatible with 2022.3.62f2**, your exact version. Kinshasa's "esprit de mort" taxi-bus |
| Van Vehicle Pack | https://assetstore.unity.com/packages/3d/vehicles/land/van-vehicle-pack-150513 | check | Built-in listed for 2022.3. Check the screenshots for realism |
| Heavy Vehicles Pack | https://assetstore.unity.com/packages/3d/vehicles/heavy-vehicles-pack-301217 | check | Trucks. I couldn't verify its details, so look carefully |
| **Yellow taxis** | (no purchase) | free | I paint some of the sedans taxi-yellow in code |

Avoid: "low poly", "stylized" and "sci-fi" car packs.

## 3. African male and female characters

No Asset Store pack has realistic African people. The two professional options:

| Option | Link | Price | Notes |
|---|---|---|---|
| **MetaHuman** (Epic Games) | https://www.metahuman.com/en-US/license | **Free** until your game earns $1 million | Since June 2025 the license allows MetaHumans in **Unity**. The most realistic faces and bodies, all skin tones. Harder to set up (you make them in Unreal Engine, then export). Very detailed, so we'd use them for you and the story characters |
| **Character Creator 5** (Reallusion) | https://www.reallusion.com/character-creator/ | a few hundred $ (one-time) | Made for games. Export to Unity is included in the standard license. Easy to make many different African men and women, with clothes. Good for the street crowds |
| **Mixamo** (Adobe) | https://www.mixamo.com | **Free** (Adobe account) | Walking, running, punching, sitting, driving **animations** for any humanoid. Allowed in a game you sell |

**My advice:** Mixamo now (free animations), then MetaHuman (free) for the main characters. Buy Character Creator only if MetaHuman is too hard.

## 4. Buildings

| Pack | Link | Price (check) | Notes |
|---|---|---|---|
| **City Pack - Modular and Tileable** | https://assetstore.unity.com/packages/3d/environments/city-pack-modular-and-tileable-83163 | check | Modern towers, for **Gombe**'s skyline. Built-in, URP and HDRP listed for 2022.3 |
| Modular City Alley Pack | https://assetstore.unity.com/packages/3d/environments/urban/modular-city-alley-pack-65890 | ~$45 | Realistic walls, doors, alleys. All pipelines listed |
| **Kinshasa houses** (1–2 floors, plaster walls, orange tile or tin roofs, walled yards) | (no purchase) | free | No pack has these, so I build them with **Poly Haven** photo textures (free, CC0) |

## 5. Markets, shops, restaurants

| Pack | Link | Price (check) | Notes |
|---|---|---|---|
| **OWA Tents, Awnings & Market Stalls** | https://assetstore.unity.com/packages/3d/props/exterior/owa-tents-awnings-market-stalls-open-world-hdrp-urp-birp-276954 | ~$110 | 180+ props, 14 stalls, PBR textures. Built-in, URP and HDRP. For the Grand Marché and street vendors |
| Street Stalls | https://assetstore.unity.com/packages/3d/props/furniture/street-stalls-216128 | check | Cheaper option. Check the screenshots |

## 6. Trees and tropical plants

| Pack | Link | Price (check) | Notes |
|---|---|---|---|
| **Palm Tree Pack** | https://assetstore.unity.com/packages/3d/vegetation/trees/palm-tree-pack-216545 | check | Realistic palms, 21 variants, all pipelines. Reviewers say the wind moves only the leaves |
| Tropical vegetation set_1 | https://assetstore.unity.com/packages/3d/vegetation/trees/tropical-vegetation-set-1-274504 | check | Tagged photorealistic. The listing shows Built-in for 2021.3, so **check that 2022.3 is listed** |
| Tropical Grove (32 palm & jungle trees) | https://assetstore.unity.com/packages/3d/environments/tropical-grove-32-palm-jungle-trees-lod-urp-409566 | check | Built-in and URP. Check that the look is realistic |

The big mango trees lining the boulevards can come from any realistic tree pack. Check the screenshots.

## 7. Animations

- **People:** Mixamo (free, see 3)
- **Cars:** doors and wheels come with the car packs. The driving physics (suspension, damage) I write in code (Phase 7)

---

## Suggested order (don't buy everything at once)

1. **Now (free):** say yes to URP. I set it up, then add the Poly Haven textures.
2. **Stage 1 (~$65–85):** EasyRoads3D Pro, the Realistic Cars Pack, the CLS Minibus. With these we rebuild the roads and traffic.
3. **Stage 2:** Mixamo animations (free) plus MetaHuman characters (free), or Character Creator.
4. **Stage 3:** City Pack (Gombe towers), market stalls, palms.

After each purchase: in Unity, go to **Window → Package Manager → My Assets**, find the pack and click **Download**, then **Import** into `Assets/ThirdParty/<pack name>`. Then tell me and I'll hook it into the game.
