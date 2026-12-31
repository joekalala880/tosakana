# TOSAKANA status

Updated 29 Dec 2026. Only what a test or a recording showed counts as done. (Earlier status pages are in the git history.)

**Overall: about 45% of the way to the V20 public alpha. 11 of the 13 major steps remain** (see `RELEASE_CHECKLIST.md`).
Target: private test late February 2027, public alpha around mid-March 2027 (could slip to April).

| Area | Done | Evidence |
|---|---|---|
| Graphics | 55% | day/night, rain, detailed houses on real outlines; all walls use a facade shader (recessed windows that reflect the sky, shutters, AC units, rain streaks, red dust); 305 Gombe towers now have real shapes added at load: continuous or stacked balconies or concrete sun fins, shop canopies, roof rooms, water tanks, antennas; the same code is in the streamed city but no tall building there has met the 15 m test yet; each of the 24 communes now has its own look in the streamed city (six groups: colonial centre, cité, hills, Limete industry, older south, eastern sprawl), with faded wall paints, painted shop-front bands, more or fewer rusty tin roofs and house colours drawn per instance in one call; neighbouring buildings no longer share one paint (a hash bug) |
| World | 70% | 4,253 km², 24 communes + 3 islands, 11,714 km roads, 625,664 buildings; streaming with 0 holes in every drive |
| Characters | 40% | MetaHuman Joel and Nzola up close, mocap walk/run (movement approved 29 Dec), lip sync; distant crowd is simple shapes |
| Vehicles | 50% | taxi, pickup, SUV, truck models; my own shaped bodies for the esprit de mort minibus, midibus, city bus and wewa (window pillars, real wheels with rims, two-tone paint); passengers are simple shapes behind tinted glass; no interiors yet; the city bus still lifts and slides in heavy traffic |
| Living city | 50% | up to 80 cars and 110 people; drivers give way to the right, pull aside, let wewas through gaps, back up, honk and take another street when one is jammed; stuck cars are only taken away out of your sight; people wave down taxis and minibuses, which pull over to let them in (64 pickups and 19 drop-offs in a 6 km drive) |
| Language | 20% | 74 Lingala lines (Joel's own voice, not the permanent default); no licensed voice yet |
| Gameplay | 50% | 219 of 219 checks pass on the V20 build (26 Dec); all 3 story missions played start to finish by the test |
| Advertising | 55% | billboards, vehicle panels, placeholder brands |
| Interface | 65% | title, character creator, minimap, GPS, mission cards, pause menu, settings with Low / Medium / High graphics (chosen for your computer at first start, can be changed), in-game feedback (F1) |
| Performance | 60% | 80 km drive through 8 communes (27 Dec): 57 fps average, 1% low 30, 0 falls, 0 holes, 614 MB peak; 12 km Gombe + Ngaliema: 58 fps, 1% low 35 (target 60 / 30) |
| Storage | 85% | 1.4 GB installed, 589 MB download; dev storage 45 GB with automatic cleanup |
| Publishing | 10% | no Windows build, trailer, itch.io page or private test yet |

## Known bugs
- The average is 57–58 fps, not yet a steady 60; short dips to 40–47 fps on Avenue Colonel Mondjiba.
- A 1-second freeze, seen in the 80 km drive while the game window was not in front (probably the Mac switching apps), and once right after the test autopilot was put back on the road.
- Traffic: in jams two stopped cars sometimes touch by 0.3–0.8 m at a crossroads (about 1 check in 10 during a 12 km drive; never while moving).
- Traffic: in Ngaliema (Avenue de l'OUA, Avenue Cataractes) jams can still hold the test car for 45 s.
- The test autopilot gets stuck about once per km (9.8 per 10 km over 80 km): buildings 33, road seams 22, traffic 10, curbs 5 (test driver only).
- Outside Gombe with traffic the game runs at 35-51 fps, not 60 (28 Dec drive in Ngaliema and Kintambo). Until 28 Dec traffic and people switched off outside Gombe, so the earlier 60 fps figures there were measured on empty streets. The traffic code costs about 1.5 ms a frame; the rest is drawing the cars and people. On 29 Dec far buildings were changed to draw with one material; with everything on, Makala went from 20.2 to 15.9 ms a frame, Ngaba from 23.1 to 17.8 ms and Kalamu from 17.2 to 15.6 ms (5 alternating runs each). Ngaba is still just under 60 fps. In the 29 Dec two-hour tour 21 of 24 communes averaged 60 fps with traffic and people (see below).
- Speed tests are unreliable on battery with the 20 W charger, or while macOS scans the disk.

## Fixed on 29 Dec (checked in the game)
- Day and night on the big map: the clock never moved there, so evening and night never came. It now runs; a full day takes 24 minutes.
- People's feet on hills: a detailed body kept the last person's ground height. 16 of 18 hill checks now pass; the other two were 40 cm high in Mont Ngafula.
- Ngaliema's empty street: people were placed before the nearby streets loaded. Now 32 people within 60 m and 8 in view.
- Far buildings draw with one material (frame times above).
- 219 of 219 checks and all 3 missions pass on that build.
- Two-hour tour of all 24 communes with traffic, people and the normal day and night clock (29 Dec, build becbe19): 231 checks, no commune too empty or too crowded, no feet off the ground, 0 freezes over 250 ms (the freeze watch was only really on from this tour), 0 errors, no crash. Average frame 16.7 ms (60 fps) in 21 communes; Ngaba 17.9 ms, Limete 17.5, Bumbu 16.9.
- Memory: Gombe's map pieces now free their meshes and sky maps when they unload. The game used 2,046-2,278 MB through the two hours, against 2,401-3,174 MB before this fix.
- People's feet at Gombe's edge: the ground there dropped up to 2.6 m into a hidden hole; the biggest step is now 22 cm, and nobody walks under the street in Kinshasa commune.
- People share one soft light instead of one per map piece (a1271e5), part of reaching 60 fps on busy streets.
- Police that sometimes never came (1 run of the checks in 4): police cars were stuck behind traffic queues or started facing away. Fixed in 1f10ce4: an officer came in 120 of 120 test chases, after 17 s at most; 219 of 219 checks pass.
- Busy streets hold 60 fps: six of the game's shaders could not be batched by Unity. Fixed in 25742e6; in Ngaba and Limete at their busy hours the old build had 90 late frames of 4,264 (slowest view 40 fps), the new one 0 of 4,344. Same look by day and night; 219 of 219 checks pass.
- Two-hour tour of all 24 communes on 25742e6 (29-30 Dec): every commune averaged 60 fps, including Ngaba, Limete and Bumbu; 105 late frames of 369,052; memory level at about 2.1 GB; 231 checks right, no feet in the ground, no errors.
- Windows build (30 Dec): builds on the Mac with 0 errors (Direct3D 11, Burst compiled), 1.39 GB installed, 607 MB as a zip. Not yet started on a Windows PC: that needs a real PC.
- Bus stops and markets outside Gombe (30 Dec): 145 real stops have a shelter at the street edge, 67 real markets have rows of solid vendor stalls (Gambela, Matete, Lemba checked in pictures). 60 fps, no size added.
- Fight walk-off measured in the game for the first time (30 Dec): planted foot 0.048 (Joel) and 0.058 m/s (Nzola), limit 0.10.
- Buses and minibuses ride on two axles (30 Dec): on the hill route the back axle stays within 0.86 m of its lane (2.02 m before). The old lifting and sliding came from the V19c physics traffic.
- Characters (30 Dec, from the MetaHumans session): smoother punches and car doors (snapping joints in car entry 49 -> 0), no leg flips on stairs, no open seams or skin through shoes, mouths follow the sentence. Open: Joel's planted foot slides 0.118 m/s in fights (limit 0.10).
- People changing body (30 Dec, from the MetaHumans session): people keep their height, clothes and step when they change to the detailed body; women keep their pagne, head scarf and basin close up, walking, running, falling and lying. Costs about 0.3-0.5 ms a frame in a crowd (side-by-side with the old build). 219 of 219 checks and all 3 missions pass; traffic colours unchanged in the Gombe snapshot.
- People make room on the sidewalk (30 Dec): they keep a little to the right, step aside for people coming the other way and for you, and slow down behind slower walkers. Walkers inside each other in the Gombe snapshot: 201 the old way, 22 now (32 looks each). A knocked-down person is now put on the ground under them, not at sidewalk height: detailed bodies lie flat in the film; the simple body is not filmed yet. 219 of 219 checks and all 3 missions pass.
- Legs and distant pagnes (31 Dec, from the MetaHumans session): legs no longer jump when running and turning sharply, or when standing on something high; the pagne on distant women is no longer ragged or black in big patches. 0 joint jumps in all 16 film parts for Joel and Nzola; 219 of 219 checks and all 3 missions pass. Open: on long steps a distant woman's lower legs show a little outside the pagne.
- Bus wheels (31 Dec): walking into the side of a bus no longer lifts you up its wheel. Wheel test, 36 tries each on still vehicles: highest 0.13 m now, 0.88 m and stuck up there the old way. Keeping the wheel balls inside the body was tried first and dropped: cars stuck on curbs more (10+ and 12+ stops in 6 km against 6 and 7). 219 of 219 checks and all 3 missions pass.
- Movement (walk, jog, sprint, turning, camera) for Joel and Nzola: approved by Joel after playing build e43bd36. Leftovers: a few quick limb jerks in fights, on car entry and in Nzola's turns.

## Still open
- Three 1-second stops in the 29-30 Dec tour, each just after the game window lost focus (the game waited for the screen). Switching away from the game can still cause a short pause.

## Backup and recovery
1. **Source code, docs, tools:** this GitHub repository. Pushed after every verified milestone; stable milestones are tagged.
2. **Licensed third-party assets and big world data** (not allowed or too big for GitHub): a verified local archive in `~/Tosakana_Backups/` (source + `Assets/ThirdParty` + world tiles + vehicle and house models), checked file by file after it is made.
3. **Builds:** the working preview, the newest frozen stable copy, and V19c as the fallback.

To recover: clone the repository, unpack the latest archive's `Assets/ThirdParty` and `Tosakana_Data` folders, open in Unity 2022.3.62f2, run the V20 setup menu items.

## Storage rules
- Game under 1.5 GB, download 500 MB–1 GB preferred, with the full map and quality.
- At least 50 GB free on the Mac.
- Test frames, old drive videos, old builds and temp folders are cleaned after every build and test (`tidy.sh`).
