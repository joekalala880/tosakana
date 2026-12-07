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

## Placeholder advertising
| Item | Source | License | Notes |
|---|---|---|---|
| 100 placeholder billboards (`Assets/StreamingAssets/Ads/placeholder`) | made by `tools/ads/make_placeholder_ads.py` (our own code, made-up brands) | ours | Rendered with macOS system fonts (Arial) for review. **Before any public release, re-render with an SIL Open Font License font** (for example Montserrat or Inter). No real brands. |

## Still to add when used
Bought Asset Store packs (name, seat, date), music (contract per song), voice actors (contract per actor), fonts, any brand or logo (fictional unless licensed).
