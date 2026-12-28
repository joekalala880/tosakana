# License register

Every outside file used by TOSAKANA, where it came from, its license, and what we must do. Checked at every milestone (see `MASTER_PLAN.md` §12).

## Geographic data (world pipeline)

Raw files live outside git in `~/Tosakana_Data/raw`. SHA-256 checksums are in `tools/world/SOURCES.sha256`.

| Data | File(s) | Source | Downloaded | License | Credit line (in game and credits) |
|---|---|---|---|---|---|
| OpenStreetMap, DR Congo extract | `congo-democratic-republic-latest.osm.pbf` (400 MB, md5 `fe5a1236e1ddf5e6a9c7ce379e9918d0`) | Geofabrik, download.geofabrik.de | 2026-12-01 | ODbL 1.0 | © OpenStreetMap contributors |
| OpenStreetMap, Gombe (earlier) | `Assets/Data/OSM/kinshasa_*.json` | Overpass API | 2026-11-30 | ODbL 1.0 | © OpenStreetMap contributors |
| Copernicus DEM GLO-30 | 6 tiles S04–S06 × E015–E016 (≈245 MB) | AWS Open Data `copernicus-dem-30m` | 2026-12-01 | Copernicus DEM license (free use with attribution) | © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved |
| ESA WorldCover 10 m v200 (2021) | `ESA_WorldCover_10m_2021_v200_S06E015_Map.tif` (112 MB) | AWS `esa-worldcover` | 2026-12-01 | CC BY 4.0 | © ESA WorldCover project 2021 / Contains modified Copernicus Sentinel data (2021) processed by ESA WorldCover consortium |

**ODbL note:** the game is a *Produced Work*, so the credit is required. The tile files we generate are a *Derivative Database*. If we make them public, or they can be pulled out of the game, we must offer them under ODbL.

## Software used by the pipeline (not shipped in the game)
numpy (BSD), pyosmium (BSD-2), tifffile (BSD-3), imagecodecs (BSD-3), pyproj (MIT), shapely (BSD-3). Installed in `~/Tosakana_Data/venv`.

## Characters
| Item | Source | License | Notes |
|---|---|---|---|
| MetaHumans Joel, Nzola | MetaHuman Creator, Unreal Engine 5.7.4 (Epic Games) | MetaHuman license (check the current Epic terms each year) | Files kept in `Assets/ThirdParty` (not in git); used only inside the game |

## Clothing
| Item | Source | License | Notes |
|---|---|---|---|
| MetaHuman Hoodie, Jeans, Casual Sneakers (Joel) and Techwear Outfit (Nzola), by Epic Games, free: `oa_hoodie.mhpkg` 288 MB, `oa_jeans.mhpkg` 275 MB, `oa_casualsneakers.mhpkg` 241 MB, `oa_techwearoutfit.mhpkg` 402 MB | Fab (fab.com); added to the user's library on 2026-12-01 | Fab Standard License (EULA of Oct 1, 2024): commercial use, any engine (not limited to Unreal), no credit required | No resale or redistribution of the raw assets; players must not be able to extract them. Files kept out of git (`~/Downloads`, then `Assets/ThirdParty`) |

## Animations, vehicles, houses and textures
All in the V20 build. The Fab files stay out of git (`Assets/ThirdParty`); the licence allows them inside a game, not as separate files.

| Item | Source | License | Notes |
|---|---|---|---|
| Universal Animation Library 1 and 2, Standard (walking, running, fighting) | Quaternius | CC0 1.0 (`License.txt` in the pack) | credit not required, given anyway |
| Vehicle Variety Pack (taxi, pickup, SUV and truck bodies) | Switchboard Studios, on Fab | Fab Standard License | **To check before release:** the order in the Fab library, and the licence tier it was taken under |
| Naija Surulere Free Pack (commune houses) | Melange Studio, on Fab | Fab Standard License | same check; graffiti removed |
| 12 textures and one sky | Poly Haven | CC0 | `Assets/Textures/PolyHaven/README.txt` |
| Buses, minibus and wewa bodies, tower details | our own | ours | |

**Read on 28 Dec 2026 (Fab's own summary page, fab.com/eula, which says it is not the binding text):** assets may be shipped inside a commercial project, use is not limited to Unreal Engine, the Personal and Professional tiers give the same rights, and no credit is required. They may not be passed on as separate files. The revenue limit of the Personal tier is not on that page.
**Still open:** the MetaHuman license page (metahuman.com/en-US/license) sends visitors to an Epic sign-in, so it was not read that day. Joel should open it and check: use in a Unity game, the revenue limit, and any required notice.

The game shows these credits under Esc > Credits (`Assets/Scripts/CreditsPanel.cs`). Add new outside assets in both places.

## Placeholder advertising
| Item | Source | License | Notes |
|---|---|---|---|
| 100 placeholder billboards (`Assets/StreamingAssets/Ads/placeholder`) | made by `tools/ads/make_placeholder_ads.py` (our own code, made-up brands) | ours | Rendered with macOS system fonts (Arial) for review. **Before any public release, re-render with an SIL Open Font License font** (for example Montserrat or Inter). No real brands. |

## Voice (AI models tested, NOT shipped)
| Item | Source | License as stated | Our verdict | Use |
|---|---|---|---|---|
| Simba-TTS-lin (Lingala TTS, VITS, 145 MB) | huggingface.co/UBC-NLP/Simba-TTS-lin, downloaded 24 Dec 2026 | card says CC-BY-4.0 | **Not cleared for commercial use.** Its config says it was fine-tuned from `mms_finetuned_lin`, i.e. Meta's MMS Lingala weights, which are **CC-BY-NC 4.0**. A fine-tune is a derivative, so the non-commercial condition very likely still applies. The card is a generic family card, wrongly tagged as speech recognition. | **internal prototype only**: pipeline tests and blind listening tests. Its audio never goes into a release build. To clear it: written confirmation from UBC-NLP **and** Meta, or a model trained only on licensed data |
| Meta MMS-TTS (`facebook/mms-tts-*`) | huggingface.co/facebook | CC-BY-NC 4.0 | not commercial | tests only |
| OmniVoice-Lingala (andrjboo/omnivoice-lingala, 2.3 GB) | huggingface.co, downloaded 24 Dec 2026 with your OK | CC-BY-NC 4.0 (card) | **not commercial** | the 20-voice listening test only; never shipped |
| OmniVoice (k2-fsa) | github.com/k2-fsa/OmniVoice | code Apache-2.0; weights: no license stated | weights treated as non-commercial until k2-fsa confirms | none yet |
| VOA Lingala Speech dataset (950 h) | huggingface.co/datasets/andrjboo/voa-lingala-speech | CC-BY-4.0 (source: VOA, US public domain) | **commercial OK with credit** | candidate data to train our own voices |
| BibleTTS Lingala (OpenSLR 129) | openslr.org/129 | CC-BY-SA 4.0 | commercial OK, but share-alike may cover a trained model | second choice |
| F5-TTS-OpenBible-Lingala (5.0 GB) | huggingface.co/multilingual-tts, downloaded 25 Dec 2026 | CC-BY-SA-4.0 (card) | **candidate, not cleared**: "from scratch" not yet confirmed (metadata names SWivid/F5-TTS, whose weights are CC-BY-NC); share-alike and DRM questions | evaluation samples only |
| VITS-OpenBible-Lingala (960 MB) | huggingface.co/multilingual-tts, downloaded 25 Dec 2026 | CC-BY-SA-4.0 (card) | candidate, one voice only | evaluation samples only |
| Vocos mel 24 kHz vocoder | huggingface.co/charactr/vocos-mel-24khz | MIT | commercial OK | used by F5 |
| F5-TTS code / Coqui TTS code | pypi f5-tts 1.2.1 / coqui-tts 0.29.0 | MIT / MPL-2.0 | commercial OK (tools only; only audio would ship) | evaluation |
| FSI Lingala Speech Corpus | huggingface.co/datasets/andrjboo/fsi-lingala | CC0 (1963 US government course, public domain) | commercial OK | 6 reference clips for evaluation; tone reference |
| ElevenLabs / Giggy / Notevibes | their websites | output commercial **only on paid plans** | needs your OK to pay | none |
| DigitalUmuganda lingala_vits_tts | huggingface.co | no license stated | **cannot be used** (no license = no permission) | none |

Full evidence: `Docs/AI_VOICE_LICENSING.md`.

**Rule:** a voice model is shipped only when the model weights, its base model and its training data are all licensed for commercial game distribution, in writing. "Free to download" is not enough.

## Still to add when used
Bought Asset Store packs (name, seat, date), music (contract per song), voice actors (contract per actor), fonts, any brand or logo (fictional unless licensed).
