# TOSAKANA status

Updated 26 Dec 2026. Only what a test or a recording showed counts as done. (Earlier status pages are in the git history.)

**Overall: about 40% of the way to the V20 public alpha. 13 major steps remain** (see `RELEASE_CHECKLIST.md`).
Target: private test late February 2027, public alpha around mid-March 2027 (could slip to April).

| Area | Done | Evidence |
|---|---|---|
| Graphics | 35% | day/night, rain, detailed houses on real outlines; Gombe towers still boxes |
| World | 70% | 4,253 km², 24 communes + 3 islands, 11,714 km roads, 625,664 buildings; streaming with 0 holes in every drive |
| Characters | 40% | MetaHuman Joel and Nzola up close, mocap walk/run, lip sync; distant crowd is simple shapes |
| Vehicles | 35% | taxi, pickup, SUV, truck models; no minibus/bus/wewa models, interiors or passengers yet |
| Living city | 35% | 57–78 cars and 110 people around you, 0 overlapping vehicles, jams clear, horns |
| Language | 20% | 74 Lingala lines (Joel's own voice, not the permanent default); no licensed voice yet |
| Gameplay | 50% | 219 of 219 checks pass on the V20 build (26 Dec); all 3 story missions played start to finish by the test |
| Advertising | 55% | billboards, vehicle panels, placeholder brands |
| Interface | 60% | title, character creator, minimap, GPS, mission cards, pause menu, settings, in-game feedback (F1) |
| Performance | 50% | quiet Mac, 2 × 2 km drive (26 Dec): 54 fps average, 1% low 32–33, longest frame 35 ms (target 60 / 30) |
| Storage | 85% | 1.4 GB installed, 589 MB download; dev storage 45 GB with automatic cleanup |
| Publishing | 10% | no Windows build, trailer, itch.io page or private test yet |

## Known bugs
- The average is 54 fps, not yet 60; short dips to 40–47 fps on Avenue Colonel Mondjiba.
- Two unexplained startup stalls (not seen again since).
- A 1-second freeze on the main thread, seen once in three drives (26 Dec), right after the test autopilot was put back on the road.
- The test autopilot gets stuck 2–3 times per km (test driver only).
- The city bus lifts and slides in heavy traffic (V19c test).
- Speed tests are unreliable on battery with the 20 W charger, or while macOS scans the disk.

## Backup and recovery
1. **Source code, docs, tools:** this GitHub repository. Pushed after every verified milestone; stable milestones are tagged.
2. **Licensed third-party assets and big world data** (not allowed or too big for GitHub): a verified local archive in `~/Tosakana_Backups/` (source + `Assets/ThirdParty` + world tiles + vehicle and house models), checked file by file after it is made.
3. **Builds:** the working preview, the newest frozen stable copy, and V19c as the fallback.

To recover: clone the repository, unpack the latest archive's `Assets/ThirdParty` and `Tosakana_Data` folders, open in Unity 2022.3.62f2, run the V20 setup menu items.

## Storage rules
- Game under 1.5 GB, download 500 MB–1 GB preferred, with the full map and quality.
- At least 50 GB free on the Mac.
- Test frames, old drive videos, old builds and temp folders are cleaned after every build and test (`tidy.sh`).
