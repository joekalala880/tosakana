# Development report: World engine prototype (Phase B start), 1 Dec 2026

## What changed
1. **The true world frame** (`Assets/Scripts/World/WorldFrame.cs`, `tools/world/tiler.py`)
   - UTM zone 33S at the Gombe origin, divided by the scale and turned by the grid convergence there. 1 unit = 1 m, +z = true north.
   - The old hand-built Gombe projection used 111,320 m per degree of latitude, which is 0.7 % too long here (up to 22 m off at Gombe's edges).
   - **Gombe is rebuilt in the true frame**, so the whole province now shares one frame.
2. **Data pipeline**
   - Province report (24 communes: `PROVINCE_REPORT_2026-12-01.md`)
   - 512 m world tiles in a compact binary format: ground heights (Copernicus DEM, roofs and trees filtered out), land cover (ESA WorldCover), roads with class / width / name, building outlines with height, places, street names
   - Runways and taxiways
   - Commune outlines for on-screen labels
3. **Gap filling**
   - Where land is built-up but OpenStreetMap has no building, rows of one- and two-storey houses are added along the streets.
   - They are flagged as *generated* (building kind 200) and counted apart.
   - Nothing is added where OSM already has more than 2,500 buildings per km² of built-up land.
4. **Runtime world** (`Assets/Scripts/World/`)
   - `KinshasaWorld` streams tiles around you:
     - read and meshed on worker threads, uploaded within 3 ms per frame
     - full detail within 1.1 km, a lighter far ring to 3.2 km (5 km from the sky)
     - collisions within 700 m
   - `FloatingOrigin` moves the world back by whole kilometers past 12 km, and returns exactly to the Gombe origin when you come back. The Gombe traffic/people simulation pauses while the origin is moved.
   - Ground shader colored by land cover
   - Haze that thins with camera height
   - Street and commune name labels (`WorldLabels`)
5. **Hand-built Gombe**: its ground now covers only its own area, so the streamed city continues around it.

## Numbers

### Urban core region (`core`, the game streams this now)
| | |
|---|---|
| Tiles | 2,394 × 512 m (29.2 × 21.5 km box, 627.6 km²) |
| Roads drawn | 6,605 km (of which 6,440 km drivable; runways 4.6 km, taxiways 3.3 km) |
| Street names | 3,304 |
| Buildings | 518,754 from OpenStreetMap + 207,085 generated (28.5 %) |
| Places | 1,905 businesses, 1,381 churches, 1,135 health, 1,100 schools, 99 fuel, 87 police, 63 markets, 56 universities |
| Files | 63.6 MB (not in git: generated, ODbL) |
| Left to hand-built Gombe | 521 km of road, 10,445 OSM buildings (Gombe has its own 29,455) |

### Intermediate target (`target4250`, tiled and measured; not yet streamed in the game)
| | |
|---|---|
| Area | the province west of longitude 15.8178° = **4,253.3 km²** (16,616 tiles, 77.3 × 117.3 km) |
| Roads | 11,705 km (11,450 km drivable) |
| Street names | 3,514 |
| OSM buildings | 625,664 |
| Files | 240 MB |

### Accuracy
| Check | Result | Target |
|---|---|---|
| C# frame vs Python pipeline (20 control points, round trip) | **0.005 mm** | ≤ 1 cm |
| Python frame vs pyproj (Krueger series) | 0.000003 mm | — |
| Scale error, in-game vs geodesic distance (300 pairs, province) | worst **0.033 %** | ≤ 0.1 % |
| Scale error out to Matadi | worst 0.035 % | — |
| North / east axes | 11 km north → x = −0.05 m | — |
| Pipeline checks (`tools/world/test_pipeline.py`) | **9 / 9 pass** | all |

### Real vs generated buildings by commune (urban core region)
| Commune (part in the region) | OSM buildings | generated houses | generated % |
|---|---:|---:|---:|
| Bandalungwa | 1,560 | 12,231 | 88.7 |
| Bumbu | 1,678 | 13,024 | 88.6 |
| Kalamu | 2,443 | 14,637 | 85.7 |
| Kasa-Vubu | 765 | 7,917 | 91.2 |
| Kintambo | 1,753 | 7,003 | 80.0 |
| Makala | 3,569 | 11,241 | 75.9 |
| Ngaliema | 34,479 | 66,332 | 65.8 |
| Nsele (part) | 6,699 | 13,372 | 66.6 |
| Limete | 38,015 | 13,385 | 26.0 |
| Mont Ngafula (part) | 94,893 | 30,950 | 24.6 |
| Lemba | 24,559 | 5,989 | 19.6 |
| Ngaba | 7,547 | 2,967 | 28.2 |
| Selembao | 52,202 | 4,408 | 7.8 |
| Ngiri-Ngiri | 7,811 | 745 | 8.7 |
| Kimbanseke | 103,618 | 1,760 | 1.7 |
| N'djili | 27,046 | 350 | 1.3 |
| Masina | 51,224 | 340 | 0.7 |
| Kisenso | 41,237 | 0 | 0.0 |
| Matete | 17,622 | 6 | 0.0 |
| **Total** | **518,822** | **207,181** | **28.5** |

The old city (Bandalungwa, Kasa-Vubu, Kalamu, Bumbu, Kintambo) is where OpenStreetMap needs the most mapping. Mapping there with the OSM / HOT community would replace generated houses with real ones.

### Performance
| | Result |
|---|---|
| Tile build on a worker thread | 1.5–2.4 ms per tile (editor) |
| Worst main-thread upload | 1.9 ms (budget 3 ms) |
| Loaded around you | about 24 near + 120 far tiles; about 260–310 k triangles from the world |
| 18.7 km route Gombe → Limete → Matete → N'djili airport | **0 holes** (ground always loaded under you); 1 origin move |
| Built game (real speed) | *see `world_benchmark.txt`, filled below when measured* |

## Tests
- `TosakanaWorldBenchmark` (new): **passed** (frame check, route without holes, pictures 100–102)
- `TosakanaGombeSnapshot` (all 3 story missions, fights, police, carjacking, save/load): **passed**
- `TosakanaPlayTest`: **2 passed, 0 failed** (3 explicit picture tests skipped on purpose)
- Pipeline checks: 9 / 9

## Pictures
`Downloads/Tosakana_Files/100_world_matete_street.png`, `101_world_ndjili_airport.png`, `102_world_city_from_sky.png`, and the regular Gombe set 60–80.

## Known problems / next
- Buildings are plain extrusions with world-mapped windows. Kinshasa facades (shutters, painted signs, shops, parcel walls) come next.
- No traffic or people in the streamed world yet (Gombe's systems only run in Gombe).
- No water surface: the river is colored ground. A water mesh comes from OSM water polygons.
- The urban core streams now; `target4250` is ready as data, and its streaming is tested by running the game with `-tosakanaRegion target4250` once its tiles are copied in.
- Vehicles: motorcycle, bus, boat and airplane are still to come.
- MetaHumans are handled in their own session.
