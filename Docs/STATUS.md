# TOSAKANA status — 1 December 2026, 14:20

Four columns, strictly:
- **Tested**: done and verified in the standalone game or by an automated check (the evidence is named).
- **Done, not yet tested in the standalone game**: works in the editor or in a test copy only.
- **Pending**: not started or in progress.
- **Failed**: tried and did not reach the target (with the measured value).

## World (Kinshasa at real scale)

| Feature | State | Evidence |
|---|---|---|
| True world frame (UTM 33S at Gombe, 1 unit = 1 m) | **Tested** | C# vs Python 0.005 mm (standalone run); vs pyproj 3 nm; scale error ≤ 0.033 % |
| Province data report, 24 of 24 communes | **Tested** | `Docs/World/PROVINCE_REPORT_2026-12-01.md` |
| Urban core tiles (2,394 × 512 m, 628 km²) | **Tested** | pipeline checks 9/9, terrain seams 0.00 m, road continuity 0 breaks |
| 4,250 km² tiles (16,616 tiles, 4,253 km² of the province) | **Data tested**, not yet streamed in the game | terrain seams 0.00 m on 32,797 edges; road continuity 0 breaks on 59,470 border ends (the 136 corner breaks are fixed); per-commune coverage matches OSM |
| Streaming in the game (worker threads, 3 ms upload budget, rings, colliders, floating origin) | **Tested** (urban core) | standalone 18.7 km drive: 0 holes, 1 origin move |
| Street + commune labels | Done, not yet tested in the standalone game | — |
| Rivers / Pool Malebo water surfaces | Done, not yet tested in the standalone game | in the tiles (933 km² of water areas in the 4,250 km² region); not seen in a picture yet |
| Runways and taxiways (N'djili) | **Tested** (picture 101) | — |
| Gap-filling houses where OSM has none | **Tested** (data + pictures) | 28.5 % of buildings in the core are generated, flagged |
| Hand-built Gombe rebuilt in the true frame | Done in the test copy | regressions passed there; your `~/Tosakana` still has the old-frame Gombe, to rebuild after the MetaHuman demo |
| Traffic / pedestrians in the streamed world | Pending | Gombe's own systems only run inside Gombe |
| Kinshasa facades (shutters, signs, walls) on streamed buildings | Pending | buildings are plain extrusions |
| Motorcycle, bus, boat, airplane | Pending | |

## Performance (built game, Apple M5, 1920 × 1080)

| Target | State | Measured |
|---|---|---|
| 60 FPS average | **Failed so far** | 46 FPS (vsync on, App Nap on); 77 FPS uncapped, App Nap off |
| No 12-second freeze | Partly | 31 s and 12 s freezes match macOS pausing the window (App Nap / background), and drop to ≤ 2.3 s with it off; the controlled A/B test is still to run |
| 1 % low ≥ 30 FPS | **Failed so far** | 15–16 FPS |
| Find the root causes | In progress | main thread 12.8 ms avg (CPU-bound) vs GPU 10.8 ms; spikes coincide with tile planning (9 of 12 worst); suspected: Gombe life re-placing everyone outside Gombe, tile unloads / collider drops, Gombe scene loads, shader compilation |
| Benchmark harness (3 identical runs, percentiles, CPU/GPU split, memory, per-minute FPS, real roads) | Done, first full run pending | |
| 100 km continuous drive | Pending | loop route ready (80.3 km on real roads) |
| Machine monitor (CPU, RAM, swap, GPU, thermal, disk) | **Running** | `~/Tosakana_Data/monitor.csv`; swap at 21 GB right now |
| Benchmark isolation lock + hang recovery | **Running** | lock file, quiet-Mac wait, kill + retry on hang |

## Characters (MetaHuman session)

| Feature | State | Evidence |
|---|---|---|
| Joel and Nzola made in MetaHuman Creator, exported | **Tested** | prefabs in `Assets/ThirdParty/MetaHumans` |
| Humanoid avatar, procedural motion, face rig (blink, talk, moods) | **Tested** in editor pictures | 83/84 pictures |
| Joel as the playable character | Done in your project (library imported), **not yet tested** in the standalone game | |
| Clothing / shoes / outfits, mocap animations, pedestrian variety, lip sync | Pending | Mixamo needs your Adobe sign-in |
| Black sky fix | In commit `397d764`, **not yet tested** in the standalone game | |
| Gameplay video of Joel in Gombe | Pending | |

## Regressions
- Last full run (test copy, after the world changes): **passed**: story missions 1–3 (0 fails), fights, police, carjacking, save/load, play tests 2/2.
- To repeat on your project before the final build.

## Commits
- `397d764`: MetaHumans (MetaHuman session)
- `629186f`: world engine prototype, tag `v18-world-prototype` (backup point)
- Not pushed yet.

## Paused 2 December 2026 — resume on Monday

**Measured since the first report (world engine)**
- Hand-built Gombe audit: **43,043 rendered objects**, about 78 % script-free props (palms 15.5 k, market stalls 14 k, lamps 1.7 k).
- Merging the props per tile (`Editor/GombeMergeProps.cs`): **43,043 → 12,924 renderers** (3.3x fewer). Done in the test copy `~/Tosakana_Data/TosakanaWorld`.
- Gombe "before" benchmark, built game, uncapped, 3 runs × 8 km on real Gombe streets:

  | Run | Average | 1 % low | Main thread | GPU |
  |---|---|---|---|---|
  | 1 | 38.4 FPS | 15.4 | 26.0 ms | 18.1 ms |
  | 3 | 35.9 FPS | 15.4 | 27.9 ms | 17.6 ms |

  It is CPU-bound, with 0 holes and 7.5–10.7 s to a loaded world. Background CPU was high at the start (Chrome downloading clothing), so the runs are noted as not fully quiet.
- **Gombe "after" benchmark: not run yet.** The build is ready in the scratch folder. It can be rebuilt from `~/Tosakana_Data/TosakanaWorld` (merge already applied there).

**Next, in this order**
1. Gombe "after" benchmark (3 runs, same route) → before/after table.
2. Hook `GombeMergeProps` into `GombeBuilder` so every rebuild merges the props.
3. Release build (`~/Tosakana_Data/make_release.sh`): MetaHumans with their new clothes + true-frame Gombe + the 4,250 km² world.
4. In that build:
   - the 100 km real-car drive (`-tosakanaDrive`)
   - Joel as the player
   - story missions, save/load, Lingala lines
   - the world benchmark
5. Give the user the app with launch steps and controls.

**Where things are**
- Test project: `~/Tosakana_Data/TosakanaWorld`
- Scripts: `~/Tosakana_Data/scripts`
- Benchmark logs: `~/Tosakana_Data/benchmarks`
- Monitor: `~/Tosakana_Data/monitor.sh`, to restart when resuming
- Clothing packages: `~/Downloads/oa_*.mhpkg`
