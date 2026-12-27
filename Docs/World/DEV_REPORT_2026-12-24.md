# TOSAKANA — Development report, 24 December 2026 (Version 18 verification → Version 19)

Measured on the reference Mac: MacBook Air M5 (fanless), 24 GB. Built game, 1920×1080, Ultra quality. "Normal" mode = vsync 60.
Every result says how it was measured. Nothing here is "done" without a test.

## 1. Completed and tested

| Item | Evidence |
|---|---|
| **V18 demo build** `~/Tosakana_Builds/V18_Demo/Tosakana.app` (1.2 GB) | MetaHumans + true-frame Gombe + all 16,616 tiles (4,250 km²) |
| V18 regression in the release project | missions 1–3 with 0 fails; carjack, fight, police and save/load OK; play tests 2 passed / 0 failed |
| Joel (MetaHuman) in the built game | `metahuman_perf.txt`: 55.0 FPS with the MetaHumans |
| Gombe at normal settings, 3 laps (Dec 7) | 58.7 / 59.6 / 59.0 FPS; 1 % low 20.5 / 39.5 / 32.4; thermal nominal throughout |
| **Hung-process recovery, permanent** | The watchdog removed the 17-day-old stale lock by itself. It now also finds test games launched with `open` (by their log file) and closes them when the log is silent for 10 min, busy or idle; games you start yourself are never touched |
| Unity Hub reinstalled (official, notarized by Unity) | license OK after your sign-in; builds work again |
| **V19 ad system** (`Assets/Scripts/Ads/AdSystem.cs`) | compiles and runs in the build: 100 creatives, 2 campaigns, 45 premium screens; impressions counted (`ad_report.txt`: 11 boards seen, 61 s, per brand) |
| Premium ad locations | 45 LED screens on 11 boulevards + 2 markets (`tools/ads/make_ad_slots.py`); about 676 roadside slots by rule |
| Campaign swap without rebuild | `-adCampaign`, F7; second campaign `exclusive_kin_mobile` (one made-up brand everywhere) |
| Release script | stops with a clear message when Unity is not signed in (it used to fail silently) |

## 2. The 100 km drive: what blocks the car (root causes, with evidence)

The drive logs, for every stuck or fall event:
- the car's exact position
- the ground under it
- every collider it touches

V19 diagnostic drive, first 12 km: 30 events, all in the first 5 km:

| Cause (what the car touched) | Events | Root cause | Fix |
|---|---|---|---|
| Gombe sidewalk curbs | 15 | the car body was one box sitting on the road: **a box cannot climb a 15 cm curb** | **every car now has round wheel colliders** and its body starts above curb height (`CarController.AddWheelColliders`). To be measured in the next drive |
| curbs + tree trunks on Gombe sidewalks | 10 | the test autopilot aimed ~40 m ahead at speed and **cut corners onto sidewalks** | the test autopilot now aims 7 m + 0.45 × speed ahead and brakes earlier (test harness only) |
| a Gombe traffic car | 2 | the test autopilot does not steer around traffic | a limit of the test, not of the game (to add: avoidance) |
| a house in the streamed world | 3 | the car was 3.6–9.6 m off the road (corner cutting); **and a real data bug**: | see below |
| road + ground only | 2 | small steps between road and ground meshes | the wheel colliders roll over them |

**The data bug.** Measured on 400 random tiles:
- **12.6 % of real OSM buildings touch the paved width we draw**, and 3.9 % reach more than 1.5 m into it.
- Almost all are on residential streets, which were drawn 6 m wide everywhere.
- Our generated houses never overlap (0 of 5,404).

**Fix** (`tools/world/fit_road_widths.py`): every minor street is narrowed to the real gap to its closest house, never below one lane. No buildings are removed. Tested on 200 tiles:
- overlaps **526 → 222** (−58 %)
- 29 % of the minor street pieces narrowed

The remaining 222 are houses mapped within ~1.75 m of a street centerline: source-data conflicts, to be listed per commune, not hidden.

The street label stuck on "Saut-de-Mouton" for 60 km on Dec 7 is explained by a second game running at the same time (your V18 window). It made both games slow, and that drive stopped at 67.5 km. On a quiet Mac the labels follow the car correctly (Ngaliema, Kintambo, Route de Matadi...).

## 3. The ~1 second freezes

- All the unexplained freezes last **1.0–1.4 s**, with normal CPU, GPU and render times in that frame. There was no GC, no tile upload and no scene load at those moments.
- Ruled out: shader compilation (0 shaders compiled while running, with the logging on), display sleep (the game blocks it), and memory GC.
- **Strong lead:** the first ads A/B started with **581 % background CPU** (work left over from the build that had just finished; the script waited only 30 s). Benchmarks must wait for a quiet Mac; the repeat now does.
- Second lead: 1.0 s is the Metal "next drawable" timeout. When macOS stops giving the window a frame (covered or minimized window), Unity waits exactly up to 1 s.
- Next: the quiet A/B repeat, then a fullscreen test.

## 4. Ads on vs off (same build)

| Run | Lap 1 FPS (1 % low) | Lap 2 FPS (1 % low) | Background CPU at start |
|---|---|---|---|
| ads on | 53.6 (31.6) | 58.7 (26.4) | **581 %** |
| ads off | 57.8 (25.6) | 59.5 (38.3) | 166 % |

**Not valid** (the background load was different). Repeated with the quiet-Mac wait, 3 laps each, ads off first.

## 5. Pending
- The 100 km drive (running), then a second drive with the wheel colliders and fitted streets (before/after)
- The quiet ads A/B
- The sponsor showcase rerun (the first attempt got stuck at the Gombe edge, the same curb cause)
- Re-tile with `fit_road_widths.py`
- The new Kinshasa vehicles (`VehicleFactory.cs`: taxi jaune, esprit de mort, midibus, 12 m bus with an ad slot), drivable, to test with `-driveVehicle`
- The voice engine (dialogue table: 61 lines, 56 recorded by you, all in one voice)
- Commit, push, tag

## 6. Failed or not working yet
- The first ads A/B (invalid, see §4)
- The first showcase (stuck in a loop at a Gombe curb; the harness now moves on after 3 failures at one point and logs each one)

## 25 Dec 2026: findings of the V19b sponsor showcase (11.2 km, 60 fps average, 1% low 45, longest frame 186 ms, 0 falls)
| Finding | Cause | State |
|---|---|---|
| 16 stuck events in traffic | the test driver never braked for cars, people or red lights | driver fixed, compiles, not run yet |
| 16 tree hits | palms and sidewalks on the lanes of two-carriageway avenues (see ROAD_CORRECTIONS.md) | builder fixed, Gombe not rebuilt yet |
| Arrested 3 times | the test driver hit pedestrians | same driver fix |
| Pedestrians knee-deep in the sidewalk, all in white hoodies | `MetaHumanCast` measured the fused crowd mesh (V18): bounds 0.5 m too low, no clothes parts | fixed + automatic crowd check, compiles, not run yet |
| No pause menu, so no subtitles setting, in Gombe | `PauseMenu` exists only in the Main scene | `GombeMenu` (Esc), compiles, not run yet |
| 2 of 45 premium screens seen | the route passed only 3 within 60 m | new route `sponsor_tour`: 26 km, 12 screens facing the car (computed, not driven yet) |
| Vans and buses cannot drive (V19b acceptance: FAILED; esprit de mort, midibus and wewa 0.1 km each) | the new vehicles' colliders had no friction setting, so Unity's default 0.6 took 0.118 m/s every physics step; the van gained only 0.022 more than that, the midibus 0.002, the city bus less than it lost. The esprit de mort did 0.1 km in 5 min on an open road. The taxi drove, but slower than designed | zero-friction material for every vehicle in `CarController` (the script does the grip); compiles, all five vehicles are retested and filmed in V19c |
| Taxi and wewa showed no ads in the V19b test | only every second taxi carries a roof sign and every fifth wewa a delivery box; the test always used number 243, which has neither | the test uses number 240 (sign and box), and a new check compares every ad face of 50 vehicles with its assigned picture, in two campaigns; not run yet |
| Vehicles drove like toys (all the same: instant pull, no slope, no springs) | one arcade formula for every vehicle | `VehicleBody`: engine power, weight class, shared tyre grip, turning circle, slopes, springs per kind; `tools/physlab` (30 s, no city) and `-handlingTest` (in the game) measure it. The lab found and fixed three more faults: long vehicles put down on a steep hill lost the road, every vehicle slowly steered itself off a hill, a wewa slid down when crossing a slope |
| No ads on traffic vehicles | Gombe traffic used the old plain car; ads exist only on the new vehicles | taxis jaunes, wewas, esprits de mort, midibuses and city buses now drive in Gombe's traffic (mix estimated from photos); compiles, not run yet; `-oldTraffic` for the speed comparison |


### 1-second freezes (25 Dec, open)

Nine of the eleven long freezes (over 400 ms) in our logs last 1,025 to 1,126 ms, in six test sessions (the others: 424 and 1,390 ms; two far longer gaps, 47 s and 380 s, are not counted).
macOS gives up waiting for the next screen picture after 1 s, so waiting for the screen is the main suspect. **Not proven:** the old report read
the timings of an earlier frame, so its "main 9 ms" said nothing about the frozen frame. `FreezeWatch` now records the frozen frame's own
timings and the clock time, `scripts/freeze_log.sh` reads the Mac's log for that second, and V19c runs the same laps in a window and full screen.

### V19b heavy traffic (25 Dec)

90 cars and 220 people on average, 5 police; 56 FPS average, 1% low 31, longest frame 52 ms, 8 stuck events in 5 km. But 94 % of the cars were moving, at
27.7 km/h on average: that is busy, free-flowing traffic, **not** realistic Kinshasa congestion yet. Open for V20 (jams at junctions, stops, horns).

## V19b 100 km drive, after the road fixes (25 Dec 2026, 10:45)
Same 100 km route as V19, the taxi on autopilot:
- **59 FPS** average, 1% low 39, peak memory 589 MB.
- 12 communes, 0 falls through the ground.

| Stuck cause | V19 | V19b |
|---|---|---|
| traffic | 3 | 7 |
| tree | 20 | 9 |
| building | 69 | 24 |
| road seam | 22 | 1 |
| curb | 0 | 0 |
| **total** | **114** | **41** (4.1 per 10 km, was 11.4) |

Navigation failures (all causes except traffic) went from 111 to 34. No real building or street was removed to get this.

**Still open:**
- One frame took 1,163 ms: the 1-second freeze is not gone. FreezeWatch in V19c names the cause.
- The player was found out of the car 4 times (put back automatically).
- The subtitle check failed again: the V19b build used the old menu code. V19c has the fix.
