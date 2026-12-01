# Kinshasa world pipeline

Turns open geographic data into the tiles the game streams (`Assets/StreamingAssets/World/<region>/`).
1 Unity unit = 1 meter. The frame is UTM 33S at the Gombe origin, the same as `Assets/Scripts/World/WorldFrame.cs`.

## Setup (once)
```bash
python3 -m venv ~/Tosakana_Data/venv
~/Tosakana_Data/venv/bin/pip install numpy osmium tifffile imagecodecs pyproj shapely
```
Raw data goes in `~/Tosakana_Data/raw` (sources, dates and licenses: `Docs/LICENSES.md`, checksums: `SOURCES.sha256`).

## Steps
| Step | Command | Output |
|---|---|---|
| Boundaries | `python boundaries.py <pbf> <work>` | `boundaries.geojson` (the province, 24 communes, quarters) |
| Province report | `python province_report.py <pbf> boundaries.geojson <dem dir> <worldcover.tif> <work>` | `province_report.json` (roads, names, buildings, places, elevation, land cover per commune) |
| Tiles | `python tiler.py <pbf> <dem dir> <worldcover.tif> ../../Assets/StreamingAssets/World core` | 512 m tiles + `manifest.json` (with its own report and accuracy checks) |

Same input files always give the same tiles. The generated tiles are not in git (`.gitignore`). They are a derived database of OpenStreetMap (ODbL): if they are ever published, offer them under ODbL.

## Checks
- `tiler.py`:
  - scale error (geodesic vs in-game distance, 50 pairs)
  - control points for the C# frame
- `TosakanaWorldBenchmark` (play-mode test), and the built game with `-tosakanaWorld`:
  - the C# frame matches the control points to within 1 cm
  - a 120 km/h drive Gombe → Limete → Matete → N'djili airport with no holes
  - FPS and memory
