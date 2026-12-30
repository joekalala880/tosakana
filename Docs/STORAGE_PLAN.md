# Storage plan: a small game, and a lighter Mac (25 Dec 2026)

Two problems:
1. **The game's install size.** It must stay small for players: a download on slow connections in Kinshasa, phones with little space.
2. **The space development takes on the MacBook.**

Nothing has been deleted. Every cleanup below waits for your OK.

## 1. The game today (V19b, measured)

| Part | Installed | Compressed (download) |
|---|---|---|
| World tiles, whole region (16,616 tiles, 4,250 km²) | 300 MB on disk (258 MB of data in 16,623 small files) | 147 MB gzip / 113 MB xz |
| Core tiles (central Kinshasa, full detail) | 67 MB | 39 MB gzip / 32 MB xz |
| Textures, meshes, sounds (`resources.assets.resS`) | 93 MB | 55 MB |
| Scenes (Gombe and the menu) and shared assets | about 80 MB | – |
| Ads (placeholder creatives) | 11 MB | – |
| Unity engine and code | about 90 MB | – |
| **Whole app (macOS)** | **1.2 GB** | **about 490 MB** (gzip of the whole app) |

The full 4,250 km² of Kinshasa already fits in about 0.5 GB to download. It will grow as we add content:
- MetaHumans and clothing;
- 10,000 voiced lines (about 240 MB as Ogg; see `AI_VOICE_LICENSING.md`);
- music, radio and more buildings.

## 2. The final storage milestone (M6.9, before publication)

| Step | How | Expected gain (estimates until measured) |
|---|---|---|
| Only what is used | Unity builds only what scenes and `Resources/` reference. Audit `Resources/` and StreamingAssets with the Build Report; move unused things out. | depends on the audit |
| Textures | ASTC (Mac / iOS / Android) and BC7 (Windows / consoles); mipmaps; 2K for the base game | often 50–75 % of texture size |
| Meshes | mesh compression "Medium", strip unused vertex channels, LODs | 20–40 % of mesh size |
| Animations | keyframe reduction + "Optimal" compression | 50 %+ of animation size |
| Audio | Vorbis for voices and music (quality 0.5–0.7), mono for voices, streaming for long tracks | about 10× smaller than WAV |
| World tiles | Pack 16,616 small files into a few archive files (saves the 42 MB of half-empty disk blocks and makes loading faster). Compress each tile (LZ4: fast to read). Store points as 16-bit numbers inside the tile (2 cm steps on 512 m) instead of 32-bit. | 300 MB → about 100–120 MB; same streets and buildings, same accuracy for the game |
| Build compression | LZ4HC for asset bundles / the player | smaller install, fast loading |
| Never in the build | AI voice models, Python tools, physics lab, test scenes, `Generated Tests` runners, logs, screenshots, backups | already outside the build; to be checked automatically by the release script |
| Duplicates | one copy of each texture/material (checked with a hash list of all assets) | depends on the audit |
| High-resolution textures | an **optional** 4K pack (Steam DLC / in-game download); the base game stays complete without it | keeps the base game small |
| Mobile | a separate build: smaller streaming radius, ASTC 1K textures, fewer people, simpler shaders; the same map | its own target ≤ 1 GB |
| Measure | the real install and download sizes on each store (Steam depot, Play AAB, App Store "App Size Report") | numbers for the store pages |

**Target:** desktop optimized edition 0.5–1.5 GB, with the full map. That looks possible: today's 1.2 GB install already holds the whole map, and the biggest part (tiles) can shrink by about two-thirds.

**Rule:** compare every optimization against the previous build on the same benchmark routes (FPS and screenshots). We keep it only if it does not cost quality.

## 2b. Measured on 25 Dec 2026 (no game files changed)
- **Duplicate tile set.** The build carries two tile sets:
  - `target4250`: the whole region, 254 MB. The game always uses it.
  - `core`: 2,394 tiles, 64 MB, an older copy of the city centre (2,257 of its tiles also exist in `target4250`).
  `core` is used only if a player types `-tosakanaRegion core`, and no test or script does. **Leaving it out of the public build saves 64 MB** (38 MB of download), with nothing lost.
- **Each tile compressed on its own (deflate):**
  - 254 MB → **141 MB** (56 %);
  - the slowest tile unpacks in **0.2 ms**, so streaming stays smooth;
  - with 16-bit coordinates it should shrink further (to measure).
  - Packed into one file, this also removes the 16,616 small files.
- So the world part of the download drops from about 186 MB (both sets, gzip) to about **110–140 MB**.

## 3. Development space on the Mac (measured 25 Dec 2026; 84 GB free of 460 GB)

| Folder | Size | What it is | Can it be freed? |
|---|---|---|---|
| `~/Tosakana_Data` | 25 GB | data, tools, models, backups (detail below) | partly, with your OK |
| `~/Tosakana_Release` | 5.1 GB | the copy used to build releases while Unity is open | no (needed for builds) |
| `~/Tosakana_Builds` | 4.7 GB | V18_Demo, V19_Dev, V19_Drive, V19b (1.2 GB each) | old builds V18_Demo, V19_Dev, V19_Drive = **3.6 GB**, once V19c is stable and tagged (they can be rebuilt from git) |
| `~/Tosakana` | 3.4 GB | the project (Library 2.0 GB is Unity's cache, rebuilt automatically) | no |
| `~/.cache/huggingface` | 3.2 GB | Simba, OmniVoice-Lingala, its audio tokenizer | after the voice decision |
| `~/Downloads/Tosakana_Files` | 1.0 GB | media and voice samples for you | your files |

Inside `~/Tosakana_Data`:

| Folder | Size | Notes |
|---|---|---|
| voice_models | 6.0 GB | F5 (5.0 GB) and VITS (0.96 GB) Open Bible. F5 could be cut to its 1.3 GB inference weights after the evaluation. |
| MetaHumanCopy | 4.3 GB | MetaHuman working copy (not in git) | keep |
| TosakanaWorld | 4.1 GB | hand-built Gombe used by releases | keep |
| voicevenv / coquivenv | 1.7 + 1.6 GB | Python for voice tests | coquivenv (VITS only) can go after the evaluation |
| physlab | 1.6 GB | the physics lab (mostly a copy of Unity's package cache) | can be re-made by `tools/physlab/run.sh` |
| builds | 1.6 GB | build logs and temporary build output | logs older than V19 |
| MetaHumanTools | 1.2 GB | keep |
| voice_refs | 0.96 GB | Open Bible and VOA sample shards (only a few clips are used) | after the evaluation |
| raw / work | 0.74 / 0.6 GB | map source data and work files | **keep** (they rebuild the world) |
| backups | 68 MB | keep |

**Possible savings with your OK: about 15 GB**
- old builds 3.6 GB;
- F5 trimmed to its inference weights 3.7 GB;
- VITS and coquivenv 2.6 GB;
- voice_refs shards 0.9 GB;
- physlab cache 1.5 GB;
- the Hugging Face cache 3.2 GB, after the voice decision.

Map data, backups, MetaHuman files and Unity Hub stay.

## 4. Cleanup on 30 Dec 2026 (measured)
Free space went from 52 GB to 66 GB (460 GB disk). TOSAKANA development folders went from 40 GB to 30 GB.

| Removed | Size |
|---|---|
| VoiceTest, a full project copy for one voice test | 6.1 GB |
| Unity caches of the motion and look-dev lab projects, and the motion lab's old films | 3.7 GB |
| Unreal's shared cache (Zen) and the projects' Intermediate, DerivedDataCache and Saved folders | 3.4 GB |
| Unity's package download cache and editor cache | 2.3 GB |
| Three old source archives (26 Dec and November), replaced by a new verified one | 1.6 GB |
| Old test renders and logs in the preview build folder | 1.0 GB |
| pip download cache | 1.0 GB |

Kept: the source (GitHub plus the 30 Dec archive, 84,033 files compared with the originals), the build project, the latest build and one stable copy, the world and map data, the Unreal Content folders, MetaHuman exports, all voice files and voice models.

Still large and kept on purpose: the AI voice experiments (voice models and their Python environments, about 10 GB), the Hugging Face model cache (3.2 GB) and Unreal Engine 5.7 (42 GB, in /Users/Shared). Removing any of these is Joel's decision.

From now on `tidy.sh` also removes test folders and logs older than 3 days from the preview build folder, test pictures and videos older than 7 days, and Blender `.blend1` copies. It runs after every build, test round, street check and test drive.

After the cleanup the game was rebuilt without Unity's old caches (1,356 MB, 219 of 219 checks, all 3 missions) and frozen as `V20_stable_2026-12-30` (tag `v20-preview.2`); the 26 Dec stable copy was removed. Final: 66 GB free; TOSAKANA folders 30 GB.

**Incident, 30 Dec:** `tidy_old` used `ls -t <pattern>` in a delete loop. Once the cleanup had removed the last old test videos, the pattern matched nothing, `ls` listed the folder the build was started from, and 7 of Joel's school files in another project were deleted. All 7 were rebuilt from earlier Claude logs and a group document. The loop now uses zsh globs that stay empty, and the rule is: never feed `ls <pattern>` to `rm`.

## How the game's size is measured (from 30 Dec 2026)
One rule for every report: the **installed size** is the total size of the files in `Tosakana.app`, in decimal units (1 GB = 1,000,000,000 bytes), as Finder shows it under "Size". The space it takes on disk is also given, because the file system rounds every file up to whole blocks.

On 30 Dec (V20p): **1.42 GB** of files, **1.49 GB** on disk. The 1,356 MB that the Unity build log prints is the same files counted in binary megabytes (1 MB = 1,048,576 bytes). Both stay under the 1.5 GB limit, but the disk figure leaves only about 10 MB, so any new asset must come with a matching saving.
