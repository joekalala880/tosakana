# Road and building corrections (Version 19)

**Rule:** we keep Kinshasa as it is mapped. No street is moved or straightened, and no building is deleted. We change the data only where it is clearly a mapping error, and every change is logged in `road_corrections.csv`, written next to the tiles.

## Why corrections were needed
The 100 km drive (V19 diagnostic, 24 Dec 2026) logged everything the car touched each time it got stuck. 52 of the first 90 events touched a building. Each one was checked against the map data (`tools/world/stuck_report.py` and the analysis in the dev report):

- In 32 events the car was **on the road**, and a building stood inside the paved width.
- In 20 events the car had **left the road**, from the test autopilot cutting corners (fixed in the harness, not in the map).

Across the whole 4,250 km² world:
- **414 buildings** overlap a big road (classes 1–4), and 222 of them stand in the driving lanes. Most are under 40 m²: kiosks, stalls and sheds.
- On minor streets, 12.6 % of OSM buildings touch the 6 m width the tiler used to draw every residential street.

## What we change

| Case | Decision | Why it is honest |
|---|---|---|
| A minor street (classes 5–8) drawn wider than the gap between its houses | **narrowed** to that gap, never below one lane (3.5 m; 4.5 m for tertiary) | Dense Kinshasa streets really are narrower than 6 m. The 6 m was our default, not a measurement |
| A small structure (< 40 m²) inside the lanes of a big road | **moved sideways** to just outside the paved edge (at most 8 m; never onto a road or a house; stalls may touch each other, as in a roadside market) | A kiosk cannot stand in the middle of a 12 m boulevard. The road line or the outline is misplaced in the data, and the stall really stands at the roadside |
| A small structure that cannot be moved without hitting a house or a road | **kept, listed** (`kiosk_left`) | To check against photos or local knowledge |
| A bigger building touching a big road | **kept, listed** (`big_road_building`) | It could be a real building on a narrow section, or a misaligned road line. A person must decide |
| A building across a street's centerline | **kept, listed** (`mapping_error`) | A street cannot pass through a house, but we don't guess which one is wrong |
| A house at the edge of a street even narrower than one lane | **kept, listed** (`narrow_street`) | A real narrow passage: cars squeeze or can't pass, as in reality |

Never changed: big roads' widths, any road's path, bridges, tunnels, generated houses (they never overlapped), building heights and types.

## Measured effect (dry runs before the real run)
- **200 random tiles:** road/building overlaps went from 526 to 222 (−58 %).
- **56 dense tiles in Kimbanseke and Masina, where the drive got stuck:**
  - 10,071 → 3,919 overlaps;
  - 71 stalls moved out of boulevard lanes (shifts of 0.75–5.25 m);
  - 34 stalls could not be moved;
  - 127 buildings still touch a big road.
- The real run on all tiles writes the full log. The original tiles are kept in `work/tiles/target4250_before_fit`.

## Applied to the whole world (24 Dec 2026, 22:50)

| Measure | Result |
|---|---|
| Tiles | 16,616 (4,250 km²) |
| Road/building overlaps | **82,394 → 33,544 (−59 %)** |
| Minor street pieces narrowed | 24,497 of 73,236 pieces, on average 2.1 m narrower |
| Stalls moved out of big-road lanes | 182 (average 2.47 m, at most 7.75 m) |
| Stalls that could not be moved (listed) | 49 |
| Buildings still touching a big road (listed) | 433 |
| Buildings across a street centerline (listed, probable mapping errors) | 2,024 |
| Houses at the edge of a street narrower than one lane (listed) | 31,087 |
| Buildings deleted | **0** |

Integrity check: on 400 random tiles, compared with the backup, nothing changed except street widths and the positions of moved stalls. Road paths, names, terrain, ground cover and building counts are identical. The full list is in `work/tiles/target4250/road_corrections.csv`; the originals are in `target4250_before_fit` (297 MB).

## What is left, and the plan
- **Remaining overlaps on narrow streets.** These are mostly houses within about 1.75 m of a mapped centerline. In Kimbanseke-type neighbourhoods, OSM streets traced from satellite images are often 1–2 m off.
  - Next: snap each street to the middle of the gap between its two rows of houses, where both rows exist. It is still the same street, just better centred. This changes geometry, so it will be tested and logged per street before it is used.
- **The game's traffic and autopilot** must treat streets narrower than a vehicle as too narrow for that vehicle (a bus can't take a 3.5 m street; a wewa can). That's in the traffic work (M4).

## Gombe: sidewalks and palms on the lanes of avenues with two carriageways (found 25 Dec 2026)
- **Seen in:** the V19b sponsor showcase. 12 tree hits, each within 0.3 m of the route's center line, most on Avenue des Huileries.
- **Cause:** `GombeBuilder` gave every carriageway sidewalks, palms and lamps on both sides, without checking for the other carriageway. Not a map error.
- **Size** (`tools/world/gombe_walk_check.py`, same rules as the builder): 49.1 of 1,022.9 km of sidewalk (4.8 %) and 571 of 1,961 palms (29 %) are on a lane. Most affected: Boulevard du 30 Juin, Route de la Corniche, Avenue de la Libération.
- **Correction:** sidewalks, curbs, palms, lamps, electric poles, stalls and walking paths are left out where they would lie on another road (`OnOtherRoad`). No road or building is moved or removed.
- **Status:** code written, compiles. **Gombe is not rebuilt yet**, so the game still has the problem.


## Version 19c: real dirt streets (25 Dec 2026)

OpenStreetMap marks 3,372 ways in the region (1,624 km) as unpaved, dirt, sand, ground or mud. Our tiler never read that tag, so every
street was drawn as asphalt. `tools/world/unpaved.py` now sets one flag on those streets.

- 6,266 street pieces, 1,312 km, in 1,744 of 16,616 tiles.
- Checked against the backup: exactly 6,266 bytes changed, each only the flag. No point, width, building or name changed.
- Most residential streets have no surface tag. They stay asphalt: we do not guess. Many are probably dirt in real life; a local check could
  add them to OpenStreetMap.
- Originals: `~/Tosakana_Data/backups/tiles_before_unpaved` (1,744 tiles and routes.json).
- New test routes: `dirt_test` (9.6 km on streets tagged unpaved), `hill_test` (2.9 km, 290 m of climbing and falling, steepest 20.7 %
  in our elevation data), `runway` (900 m of the airport runway, for the handling test).

### How the dirt streets look and drive (V19c)
Nothing about where the streets are changed: this is only how they look and feel.
- **Look** (`Assets/Shaders/DirtRoad.shader`, material `Dirt Road`):
  - red earth texture (Poly Haven `red_dirt_mud_01`, CC0);
  - two darker wheel tracks and grassy, loose edges;
  - potholes.
- **Potholes** (`RoadFeatures.cs`):
  - The same formula is used for the picture and the physics, so a wheel drops into the hole you see. About 16 % of 2.5 m cells have one, up to 11 cm deep.
  - Big wheels feel small holes less. The body pitches and rolls with the wheel that drops in.
  - They are **made up**: no map shows Kinshasa's real potholes.
- **Rain** (`Weather.cs`):
  - `-rain` starts a storm, and F10 switches it. Over a minute the roads get wet; afterwards they dry over about ten minutes.
  - Dirt darkens, shines, and fills with muddy water in the holes and wheel tracks.
  - Tyre grip: dry asphalt 1, wet 0.65; dirt 0.65, mud 0.40. Old drum brakes hold 15 % less when wet.
- **Dust and mud** (`RoadDust.cs`):
  - Red dust behind any vehicle on a dry dirt street; mud splashes when it is wet.
  - Only within 70 m of the camera, from one shared particle system.
- **Physics lab, 150 checks all OK.** New checks:
  - wet 50-0 braking: 13–15 % longer for all five;
  - mud 40-0: 12.6–12.8 m, against 9.4–11.0 m on dry dirt;
  - no sliding in a 25 km/h mud bend;
  - potholes met, deepest drop 6–10 cm, body pitch 0.8–2.0°, still straight.
- **V19c drives:** each vehicle also drives 2 km of `dirt_test` in the rain. It passes only if it finishes, stays on dirt, and the report shows mud puffs in the rain.
