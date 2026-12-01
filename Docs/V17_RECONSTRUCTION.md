# Version 17: major open-world reconstruction

## 1. How big the map is now (measured)

| | Size | Area |
|---|---|---|
| City streets (13 × 6 blocks) | **0.77 km × 0.37 km** | 0.28 km² |
| With N'djili airport | **1.36 km × 0.37 km** | **0.50 km²** |
| Your target | 8 km × 8 km | 64 km², about **127 times bigger** |
| Driving across today at 76 km/h | **about 1 minute** | |
| Driving across 8 km at 76 km/h | about 6.3 minutes | |

The real commune of Gombe alone is about 2.5 × 3 km, roughly **15 times** our whole current city.

## 2. The approach

The current city is a grid made in code from cubes. We don't enlarge it; we replace it in four steps.

1. **Real streets from OpenStreetMap (OSM).** We import Kinshasa's real road network and building outlines: Boulevard du 30 Juin, Avenue des Aviateurs, the roundabouts, the curves, the real block shapes. OSM data is free under the **ODbL** license; a game counts as a "Produced Work", and we credit "© OpenStreetMap contributors" on the start screen and in the credits.
2. **World streaming.** The city is split into **district scenes** (Gombe, Lingwala, Kintambo...) that load and unload around you (additive scene loading), with **LOD** (less detail far away), **occlusion culling** (nothing hidden is drawn) and **object pooling** for cars and people. This is how an 8 × 8 km city can run on your Mac.
3. **Real models instead of shapes:**
   - **Bought packs:** buildings, cars, props, vegetation (see the table below).
   - **OSM outlines:** the real building outlines give the size and shape of each building. Modular facade pieces (doors, windows, balconies, shop fronts, roof parapets, AC units, water tanks) dress them.
   - **One rigged person:** the player and the crowds use the same animation system.
4. **A Gombe benchmark section first:** about **1.5 × 1.5 km** of real Gombe around Boulevard du 30 Juin, finished to the final quality. Screenshots: your new character, street level, driving, aerial view. Only after you approve it do we expand to the other communes.

## 3. The character: what works on a Mac

| Option | Realism | Mac? | Price | Notes |
|---|---|---|---|---|
| **MetaHuman** (Epic) | ★★★★★ | Unreal Engine runs on Mac (big download, ~60 GB). **Check that MetaHuman Creator runs on your Mac** before relying on it | Free until $1M revenue | Most realistic African faces and hair. Exported to Unity as FBX. Heavy, so best for the player and story characters |
| **Character Creator 5** (Reallusion) | ★★★★ | ❌ **Windows only** | $299 (or $29/month) | Easiest pipeline, but you'd need a Windows PC |
| **Mixamo characters** (Adobe) | ★★★ | ✅ in the browser | Free | A few realistic Black characters, already rigged. The fastest start; can be swapped later |
| **Unity Starter Assets – Third Person** | (a test robot) | ✅ | Free | Not a final character: Unity's professional **third-person controller + camera** (Cinemachine) + humanoid animation system. Any humanoid (Mixamo, MetaHuman) plugs into it |

**Plan:** Starter Assets (free) + a Mixamo character and animations (free) now, so the new character works in days. MetaHuman faces come later for the player and the story cast.

## 4. Assets for the Gombe benchmark (you buy, I integrate)

| Need | Pack | Link | Price (check) |
|---|---|---|---|
| Third-person controller + camera | Starter Assets – Third Person (Unity) | https://assetstore.unity.com/packages/essentials/starter-assets-third-person-character-controller-196526 | Free |
| Animations | Mixamo | https://www.mixamo.com | Free |
| Roads, bridges, roundabouts | EasyRoads3D Pro v3 | https://assetstore.unity.com/packages/tools/terrain/easyroads3d-pro-v3-469 | ~$45 (often −50%) |
| Cars | Realistic Cars Pack – Mobile Ready | https://assetstore.unity.com/packages/3d/vehicles/land/realistic-cars-pack-mobile-ready-332880 | ~$20 |
| Minibus (taxi-bus) | CLS Minibus Passenger | https://assetstore.unity.com/packages/3d/vehicles/cls-minibus-passenger-385852 | check |
| Gombe towers | City Pack – Modular and Tileable | https://assetstore.unity.com/packages/3d/environments/city-pack-modular-and-tileable-83163 | check |
| Facades, doors, alleys | Modular City Alley Pack | https://assetstore.unity.com/packages/3d/environments/urban/modular-city-alley-pack-65890 | ~$45 |
| Palms | Palm Tree Pack | https://assetstore.unity.com/packages/3d/vegetation/trees/palm-tree-pack-216545 | check |

Look at the screenshots on each page before buying, and check that the compatibility table says **2022.3 + URP**.

**How to install a pack:**
1. Buy or get it on the Asset Store.
2. In Unity, open **Window → Package Manager**.
3. Choose **My Assets** at the top left.
4. Find the pack and click **Download**, then **Import**.
5. In the import window, import everything. Then move the pack's folder into `Assets/ThirdParty/` (git ignores that folder, so bought files never go to your public GitHub repo).
6. Tell me the pack's name. I'll connect it.

**Mixamo:**
1. Go to mixamo.com and sign in with a free Adobe account.
2. **Characters:** pick a character, then **Download**, format **FBX for Unity**, pose **T-pose**.
3. **Animations:** for each one (Idle, Walking, Running, Sprint, Jump, Punch combo, Kick, Block, Falling, Getting up, Driving), pick it, check **"In Place"**, then **Download**, format **FBX for Unity**, **Without Skin**.
4. Put all the files in `~/Downloads/Mixamo/` and tell me.

## 5. Honest notes

- An 8 × 8 km city at GTA detail is years of work for a studio. We get there district by district. The benchmark district decides the quality bar.
- Automated checks stay, but each version is judged on **screenshots and actual play**, as you asked.
- **Backups:** before each big change there's a git tag plus a full copy in `~/Tosakana_Backups`.

## MetaHuman characters (done 2026-11-30)

- Made in **Unreal 5.7.4** (MetaHuman Creator works on Mac from 5.7; 5.6 was Windows-only). Project: `~/Documents/Unreal Projects/TosakanaMetaHumans`
- **MH_Joel** (Cameron preset, twisted braids) and **MH_Nzola** (Asha preset, short twists), "Joints Only" rig, 2K textures, assembled with the **UE Optimized** pipeline
- Exported as FBX with `~/Documents/TosakanaMetaHumanExport/export_fbx.py` (run in Unreal: `py "<path>"` in the Cmd box)
- In Unity: files in `Assets/ThirdParty/MetaHumans` (**not in git**: MetaHuman assets may be shared only inside a game), then **Tools → Tosakana → Set Up MetaHumans** builds one prefab per person: the body skeleton with the face's 843 facial bones grafted on, face + body + outfit on one skeleton, hair cards and eyebrows on the head, URP materials (skin, eyes, teeth, eyelashes, hair)
- **Humanoid:** the avatar is built from the finished skeleton (body + grafted head) with an explicit bone map, after putting the limbs in a T-pose (MetaHumans stand in an A-pose; without the T-pose the elbows twist instead of bending)

## MetaHumans in Gombe (2026-12-01)

- **Motion** (`MetaHumanMotion`): no animation files; every frame it writes Unity's muscle values as amounts added to the person's own standing pose. Walking and running follow the real ground speed (stride and step rate grow with speed, so feet don't slide); hips bob and sway; arms swing against the legs; idle weight shifts and breathing. Fighting: guard, jab, cross, hook, kick, block, wind-up, getting hit; also lying, driving, cheering. Every change of pose is blended smoothly.
- **Faces:** blinking, talking (jaw, lips, chin, teeth), moods (calm, angry in fights, hurt when hit or knocked down, happy). MetaHuman faces are many small joints side by side, so each group (lower jaw, each eyelid, each brow, each mouth corner) moves around its own pivot.
- **One system for everybody:** the game's `Body` component hands every pose to the MetaHuman when one is attached, so the player, crowd, police and story scripts did not change.
- **Cast** (`MetaHumanCast`, starts by itself in Gombe when the MetaHumans are set up):
  - You: Joel or Nzola from "Your look" (skin, hair, clothes colors)
  - Story people (Ya Kasongo, Mama Nzola, Bozi, Mpiana, the thief) always get a MetaHuman with their own build and walk
  - Crowd level of detail: the 13 people nearest the camera wear a MetaHuman (7 men, 6 women, pooled); farther away the simple people stay. Each person keeps a stable look: height, build, nose and head shape, skin tone, clothes colors (taken from the simple person, so the switch is not noticed), hair, walking style.
  - Cheaper far away: two-bone skinning for the crowd, face animation only within 14 m, hair shadows only within 12 m
- **Car:** you walk to the driver's door and sit down at the wheel (and stand up and step out); you stay visible driving.
- **Cutscenes:** black cinema bars, an opening two-shot, then over-the-shoulder shots that cut between the speakers from one side, a slow push-in, the speaker's mouth moves.
- **Film + speed test:** `TosakanaMetaHumanPlay` (play-mode test) or the built game with `-tosakanaFilm` films walking, running, a fight, the car, a cutscene and the crowd, then measures frames per second and memory with and without the MetaHumans (`Downloads/Tosakana_Files/metahuman_perf.txt`). Build: **Tools → Tosakana → Build for Mac (Gombe)**.
- **Tested in the built Mac game (2026-12-01):** you play as Joel (pink Sapeur colors), 9 of 13 crowd MetaHumans in use around you, the street fight lands hits (5), getting in and out of the car, driving, the Ya Kasongo cutscene, clothes and skin colors per person. Film: `Downloads/Tosakana_Files/96_metahuman_gameplay.mp4`, pictures 85-95.
- **Speed (built game, Apple M5, 1920x1080):** 3.4 fps with MetaHumans, 3.5 fps with only the simple people (+10 ms per frame for the MetaHumans; peak memory 2.4 GB). The whole Gombe scene is slow for another reason: `FinishFrameRendering` (URP drawing about 35,500 renderers on the main thread) takes about 230 ms of each 250 ms frame; scripts, physics and skinning take under 10 ms. That is world/rendering work, not the characters.
- **Black sky fixed:** `DayNight` used to change the sky material file itself; a night run once saved the night value (exposure 0.12), so every later day was black. It now works on a copy, and the file is back to 1.15.
- **Checks:** Gombe pictures + story missions 1-3 pass; the full requirement check has 217 passed, 2 failed (recorded voice, mini-map following the plane), and the same 2 fail without the MetaHuman changes.
- **Limits now:** only two real faces (Joel, Nzola) with variations; everyone wears the same T-shirt and shorts and is barefoot (that is the outfit chosen in MetaHuman Creator). Real diversity needs more MetaHumans and clothing/shoes made in Unreal, and motion-captured animation would beat the procedural motion.
