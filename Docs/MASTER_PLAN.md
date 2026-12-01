# TOSAKANA: Kinshasa Streets — Master Plan

*Version 1.0 · 1 December 2026 · living document: update it at every milestone*

## 0. The goal in one paragraph

TOSAKANA recreates Kinshasa at real scale (1 Unity unit = 1 meter), with the real streets, the real river, and real people and language. It is a game first, and also a lasting digital record of the city. We build it in measured steps. First comes one polished, public **Kinshasa Demo** that people around the world can play. Then we grow district by district toward the 24 communes (9,965 km²), and later toward Kongo Central (Kasangulu, Kisantu, Matadi). Every step is measured: map accuracy, speed on a normal Mac, and cultural truth checked by Congolese reviewers.

**Rules that never change**

1. **Don't break what works.** The existing gameplay, story missions, MetaHumans and Gombe stay. Every change passes the regression tests.
2. **Measure everything.** No milestone is "done" without numbers: kilometers, buildings, FPS, memory and accuracy errors.
3. **Polish before size.** A small, beautiful, playable Kinshasa beats a huge, empty one.
4. **Congolese voices decide what is authentic.** Native speakers and a cultural review group approve language, places and people.
5. **Clean licenses.** Every map file, asset, song and voice has a known license, recorded in the license register (§12).

---

## 1. Where we are today (measured 1 Dec 2026)

| Area | Today |
|---|---|
| Engine | Unity 2022.3.62f2, URP, Mac (Apple M5, 24 GB) |
| Map built at full detail | Gombe benchmark: about 1.5 × 1.5 km, 384 tile scenes of 400 × 400 m |
| OpenStreetMap extract on disk | 14.5 × 9.9 km (≈143 km²): **2,909 road ways, ≈655 km of ways (all highway types), 382 unique street names, 15,167 buildings** |
| Building gap | 15,167 buildings in ≈143 km² is **≈106 per km²**. Real Kinshasa neighborhoods are far denser, so OSM is missing most buildings outside downtown. This is the biggest data gap. |
| Gameplay | Walk, run, drive, carjack, fights, police and wanted stars, traffic, vendors, 3 story missions, save/load, day and night, radio |
| Characters | 2 MetaHumans (Joel, Nzola), Humanoid, procedural motion and faces, a pool of 13 for the crowd, simple people far away |
| Language | Lingala / French / English lines (`Lingala.cs`, 55 lines), voice recording tools |
| Tests | Play-mode checks (`TosakanaPlayTest`), picture tests (Gombe snapshot), story missions 1–3 run from start to end automatically |
| Weak points | The streaming design (one saved scene per tile) can't grow past a few km². Only 2 real faces. Same clothes for everyone. Procedural animation, no motion capture. Box-shaped cars. |

---

## 2. The road map

Each phase ends with a **gate**: a list of numbers and checks that must pass before the next phase starts.

| Phase | What | Size | Gate (must pass) |
|---|---|---|---|
| **A. Kinshasa Demo** (top priority) | Gombe + Lingwala + Kintambo + Barumbu + Kinshasa commune, Boulevard du 30 Juin, the river front, Grand Marché, a polished 30–45 min story slice | ≈25 km² | §5 performance targets, 0 failing tests, cultural review sign-off, trailer and press kit |
| **B. World engine** | The new data pipeline and runtime streaming (§3), floating origin, terrain, persistent world. The demo area rebuilt on it, looking the same or better | same 25 km² | Byte-for-byte reproducible build from data, accuracy checks §4 pass |
| **C. Urban core** | The built-up areas of all 24 communes, N'djili airport, the full river front, Pool Malebo | ≈600 km² | Data report per commune (§4.4), driving at 120 km/h with no stutter |
| **D. Intermediate target** | Add N'sele and western Maluku: farmland, forest, villages, hills | **4,250 km²** | Same, plus terrain accuracy and a 30-min soak test |
| **E. Whole province** | All of Maluku | **9,965 km²** | Same |
| **F. Kongo Central** | N1 corridor: Kasangulu → Kisantu → Matadi | ≈350 km road corridor | Same |

The demo comes first because it proves the idea, attracts partners, players and funding, and sets the quality bar for everything after.

---

## 3. Architecture (modules that can grow for years)

```
 Raw data (not in git)        Pipeline (Python, in git)          Game (Unity)
 ───────────────────────      ──────────────────────────         ─────────────────────────────
 OSM .pbf (Geofabrik)    ┐    tools/world/                       World/   streaming, origin, tiles
 Copernicus DEM 30 m     ├──▶ clip → project (UTM 33S) →    ──▶   City/    roads, buildings, props
 ESA WorldCover 10 m     │    clean → tile (512 m) → pack        Terrain/ height + land cover
 Building footprints*    ┘    + data report + tests              Traffic/ lanes, junctions, drivers
                                                                 People/  MetaHumans, crowd, LOD
                              StreamingAssets/World/*.tile        Story/   missions, cutscenes, dialogue
                              manifest.json, report.json          Vehicles/ car, moto, bus, boat, plane
                                                                 Save/    player + world state
```

### 3.1 Modules and boundaries
- Each module is its own **assembly** (`.asmdef`). This gives faster compiles, enforced boundaries, and lets a module be tested alone.
- Modules talk through small interfaces and events, never through `FindObjectOfType` chains.
- The existing gameplay (Gombe scripts) stays as it is. The new world is added next to it, and Gombe becomes a "hand-made district" that the streamer loads like any other.

### 3.2 Data pipeline (offline, repeatable)
- **Input:** the dated source files listed in the license register (§12). The same inputs always give the same output, with checksums logged.
- **Projection:** WGS84 → **UTM zone 33S (EPSG:32733)**, in meters, with double precision. The world origin is a fixed point in Gombe, so the current Gombe coordinates stay valid.
- **Tiles:** a 512 × 512 m grid aligned to UTM. One compact binary file per tile holds:
  - roads: centerline, class, lanes, one-way, name, bridge/tunnel, surface
  - buildings: footprint, height or levels, use
  - places: markets, schools, hospitals, churches, universities, businesses, with names
  - land use, water, rail
  - a heightmap of 129 × 129 samples (4 m spacing)
  - a land-cover mask
- **Coarser levels:** 2 km and 8 km tiles hold simplified data for distant views.
- **Data report:** written on every run (§4.4).

### 3.3 Runtime streaming
- **Async loading:** tile files are read and meshes are built on worker threads (C# Jobs + Burst). The main thread only uploads finished meshes, within a budget of **≤ 2 ms per frame**.
- **Rings around the player:**

  | Ring | Distance | Content |
  |---|---|---|
  | Full detail | ≤ 600 m | everything, including collisions |
  | Medium | ≤ 2 km | buildings and roads, no props or people |
  | Far | ≤ 8 km | merged building blocks and terrain |
  | Horizon | ≤ 30 km | terrain only |

- **Floating origin:** when the player is more than 2 km from the origin, the whole world shifts back. Everything that stores positions listens for the shift: traffic lanes, people paths and the camera. This keeps precision under 1 mm anywhere in the province (165 km wide).
- **Pooling:** cars, people, props and mesh buffers are reused, so play creates no garbage spikes.
- **Persistent world:** what the player changes (parked or stolen cars, opened places, discovered landmarks, story state) is saved per tile in a small save file.

### 3.4 Procedural city generation
- **Real footprints first.** Buildings with real OSM outlines use them. Gaps (§4.4) are filled with generated parcels that follow Kinshasa's real patterns: blocks of houses with yards and parcel walls, tin roofs, small shops along avenues, bigger buildings on boulevards.
- **Facades** come from a library of modular, Kinshasa-specific pieces: shutters, painted signs, balconies, water tanks, AC units. They are chosen by commune character (Gombe towers, Matonge's bars and shops, Masina's houses).
- **Levels of detail:** every building has full detail, then a simple shape, then a merged block.

### 3.5 Other systems
- **Traffic:** a lane graph built from OSM. Junction controllers (lights, roundabouts, police). Driver personalities (taxi-bus stops anywhere, motos weave between lanes). Pedestrians cross on desire lines, not only at zebra crossings.
- **People:** the MetaHuman pipeline grows to many real faces (§7). The crowd uses levels of detail: MetaHuman → reduced MetaHuman → impostor.
- **Vehicles:** car (done), motorcycle, taxi-bus/bus, boat on the river and Pool Malebo, airplane (the old city has one) between N'djili and Ndolo.
- **Story:** the mission system (done) plus Unity Timeline and Cinemachine for cutscenes. Dialogue tables hold the Lingala, French and English text, the voice file and the speaker's mood.

---

## 4. Geographic accuracy (the scientific part)

### 4.1 Scale and position
| Check | Method | Target |
|---|---|---|
| Scale | In-game distance between 50 pairs of landmarks vs geodesic distance from coordinates | error ≤ 0.1 % |
| Position | Pipeline reprojects 1,000 random OSM nodes; compare with independent PROJ transform | ≤ 0.05 m |
| Road network | Every OSM drivable way in the tile appears in the game graph; connectivity matches | 100 % of ways, 0 broken junctions |
| Street names | Every named OSM way shows its name (signs/map) | 100 % of named ways |
| Terrain | In-game height vs DEM at 1,000 random points | ≤ 0.5 m (interpolation only) |
| River & water | Water polygons vs OSM; river bank never cuts through a building | 0 conflicts |

### 4.2 Elevation
- Copernicus DEM GLO-30 measures the top of buildings and trees (a "surface model"), not the ground. In the city we flatten under roads and buildings, and smooth under forest by a measured amount. Every correction is recorded in the data report.
- Mont Ngafula's hills, the escarpment and the river valley must read correctly. We check them with profile lines compared against the DEM.

### 4.3 Coordinates in the game
- The game shows real coordinates (lat/lon) and the commune name on the map screen. This is for testing, and a nice feature for players.

### 4.4 Data report (automatic, per commune)
For each of the 24 communes:
- area (km²)
- road km by class
- named / unnamed streets
- buildings in OSM
- estimated real buildings (from built-up land cover)
- **coverage %**
- places by type
- missing items: unnamed streets, areas with roads but no buildings, unclosed outlines

The report is a JSON file plus a readable page, kept with each release. Where coverage is low we can:
1. contribute mapping back to OpenStreetMap (with the local HOT / OSM-DRC community), which is good for Kinshasa too;
2. use open building datasets (Google Open Buildings, Microsoft footprints; license check first);
3. generate plausible parcels, clearly flagged as "generated" in the data.

---

## 5. Performance targets (benchmarked every milestone)

Measured in a **built game** (not the editor) on the reference Mac (MacBook, Apple M5, 24 GB), 1920 × 1080, high quality.

| Metric | Demo target | Province target |
|---|---|---|
| Average FPS (scripted drive + walk) | ≥ 60 | ≥ 60 |
| 1 % low FPS | ≥ 45 | ≥ 40 |
| Longest frame | ≤ 50 ms | ≤ 50 ms |
| Memory (process) | ≤ 4 GB | ≤ 5 GB |
| Time to playable from launch | ≤ 20 s | ≤ 25 s |
| Streaming at 120 km/h (car) | no hole in the world, no frame > 33 ms | same |
| Streaming by airplane (300 km/h) | far rings only, no frame > 50 ms | same |
| 30-min soak test | memory growth ≤ 5 % | same |
| Build size | ≤ 6 GB | ≤ 20 GB |

**Benchmark routes** are fixed and recorded: walk Boulevard du 30 Juin, drive Gombe → Matonge → N'djili airport, boat on the river, fly over the city. Results go to `Docs/Benchmarks/<version>.md` with the same table each time, so progress (or regression) is visible.

---

## 6. Automated tests

| Level | What | When |
|---|---|---|
| Pipeline unit tests (pytest) | Projection, tiling, road cleaning, name handling, determinism (same input → same checksum) | every pipeline change |
| Accuracy tests | §4.1 checks on a sample of tiles | every data build |
| Edit-mode tests | Generators: building shapes valid, no holes, LOD meshes exist | every commit |
| Play-mode tests (existing) | Walk, drive, fight, police, carjack, save/load, story missions 1–3 | every commit |
| Streaming soak | Drive the benchmark route for 30 min; memory, hitches, missing tiles | nightly / before release |
| Performance regression | Built-game benchmark (§5); fail if worse than the last release by > 10 % | every milestone |
| Picture tests | Fixed camera positions; compare with approved pictures | every milestone |
| Language tests | Every line has Lingala + French + English + a voice file; no missing speaker; length fits subtitles | every commit |

A single command runs everything and writes one report (`tools/run_all_checks`).

---

## 7. Characters and animation

| Goal | Plan | Measure |
|---|---|---|
| Many real faces | Make MetaHumans in Unreal: 24 base faces for the demo (ages 18–75, the different peoples of Congo), each with 3–5 variations | Distinct faces seen in a 5-min walk ≥ 20 |
| Real clothing | Pagne dresses and headwraps, sapeur suits, school uniforms, police uniforms, market clothes, shoes and sandals. Modeled or licensed, **no real logos without permission** | Outfits per sex ≥ 15 |
| Natural movement | Motion-captured clips (Mixamo to start, later a mocap session with Congolese performers: walk styles, dance, market work, fights) on the Humanoid rig, blended with the existing procedural layer | Reviewer rating ≥ 4/5 on gameplay footage |
| Faces that talk | Lip movement from Lingala audio (visemes), expressions per line | All story lines lip-synced |
| Performance | Crowd LOD (MetaHuman → reduced → impostor) | 60 FPS with 40 people in view |

---

## 8. Language and culture

**Standards**
1. **Lingala first**, with French and English subtitles. Kikongo, Tshiluba and Swahili where the story places them.
2. **Native writers and actors.** Every line is written or approved by a native Kinois speaker and recorded by Congolese voice actors, under paid contracts with consent for use in the game.
3. **Cultural review group.** 3–5 people: a Lingala linguist, a Kinshasa historian or urbanist, an artist, a youth/street-culture voice. They sign off each milestone.
4. **Respect.** Show Kinshasa's life, humor, music, sapeurs, markets, churches, football, its hardships and its dignity. Don't make poverty or violence a joke. Crime gameplay is a story choice, not a picture of the city.
5. **Real places, named correctly.** Spelling of communes, avenues and landmarks follows official and OSM names, checked by the review group.
6. **Music.** Congolese rumba (UNESCO intangible heritage, 2021), ndombolo and new artists, **licensed** from the rights holders (or commissioned) for the radio. No unlicensed songs.

**Measures**
- 100 % of story lines reviewed by a native speaker.
- 0 open cultural-review issues at each gate.
- A survey of Congolese playtesters (Kinshasa and diaspora): "this feels like Kinshasa" ≥ 4/5.

**About AI in dialogue:** generated text or voice is only used as a draft for writers, or for minor ambient lines that a native speaker approves. Voices of real people are never cloned without written consent.

---

## 9. Storytelling

- A mission framework (exists) with branching, and cutscenes in Timeline and Cinemachine:
  - performance-captured faces later
  - for the demo: well-framed shots, lip sync and music
- **Demo story slice:** 30–45 minutes, about 6 missions across the demo districts. Original characters (Ya Kasongo, Mama Nzola, Bozi...) with a clear arc.
- **Narrative bible:** characters, places, tone, rules for humor and violence, a Lingala glossary.

---

## 10. Version control and engineering practice

- **Git** (GitHub: joekalala880/tosakana):
  - `main` always passes all tests; feature branches; a tag per milestone (`demo-alpha`, `demo-beta`, `phase-C-1`...); backups before big changes (already done).
  - Large binaries: Git LFS for our own art. Bought or licensed assets stay in `Assets/ThirdParty` (ignored by git) with their licenses listed.
  - Data: raw sources are not in git. Pipeline code, configs, checksums and reports are.
- **Documentation** (in `Docs/`): this master plan, architecture notes per module, the data report, benchmark reports, the license register, release notes.
- **Development report** at each milestone, always with the same headings:
  - what changed
  - numbers (§4, §5)
  - pictures and video
  - test results
  - known problems
  - next step

---

## 11. The public demo and the studio

**Demo deliverables**
- A playable Mac and Windows build
- A 2-minute trailer
- 10 press pictures
- A press kit (story, studio, the Kinshasa data story, credits)
- A website / store page

**Showing it**
- Congolese and African game communities
- International festivals and showcases (indie showcases, Africa-focused game events)
- Universities in Kinshasa
- The diaspora

**Studio plan (step by step)**
1. **Now:** founder + AI-assisted engineering. Contract Congolese voice actors, writers and the review group.
2. **After the demo:** first hires: a 3D artist (buildings and props), a character artist, a technical animator, a game designer/writer. Train interns from Kinshasa universities in the pipeline.
3. **Later:** a studio in Kinshasa with a mocap and voice room, partnerships (culture ministry, universities, telecom and tech sponsors), grants and publisher talks.
4. **Company basics:** company registration, contracts that assign rights to the studio, bookkeeping. Keep the engine license terms (Unity revenue tiers, MetaHuman/Unreal terms) checked yearly.

---

## 12. License register (must stay complete)

| Item | Source | License | What we must do |
|---|---|---|---|
| Map data | OpenStreetMap (Geofabrik extract) | **ODbL 1.0** | Credit "© OpenStreetMap contributors" in the game and credits. The game is a Produced Work. Our tile files are a derived database: if we publish them, or they can be extracted, we offer them under ODbL. |
| Elevation | Copernicus DEM GLO-30 | Copernicus DEM license (free, attribution) | Credit "© DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA" |
| Land cover | ESA WorldCover 10 m 2021 | CC BY 4.0 | Credit "© ESA WorldCover project 2021 / Contains modified Copernicus Sentinel data (2021)" |
| Characters | MetaHuman (Epic Games) | MetaHuman license (check current terms) | MetaHuman files not redistributed outside the game; repo keeps them out of git |
| Engine | Unity 2022.3 | Unity terms (revenue tiers) | Check the tier each year |
| Bought assets | Unity Asset Store | Asset Store EULA (per seat) | Listed per pack with purchase date |
| Music, voices | Artists, actors | Written contracts | Kept with the studio's papers |
| Brands/logos | — | — | Fictional brands unless licensed (cars, beer, phone companies, football club crests) |

The register lives in `Docs/LICENSES.md` and is checked at every gate.

---

## 13. Risks

| Risk | Effect | What we do |
|---|---|---|
| OSM building gaps | Empty-looking city | Measure per commune; open building data; generated parcels; give mapping back to OSM |
| Scope (9,965 km² is huge) | Never finished | Demo first; strict gates; detail level by area (dense city vs fields) |
| Performance on Macs | Bad reviews | Built-game benchmarks every milestone; LOD and streaming budgets |
| Cultural mistakes | Hurts trust | Review group with veto; playtests in Kinshasa and the diaspora |
| License problems | Can't sell or show the game | License register; fictional brands; written contracts |
| One-person studio | Burnout, slow | Automate tests and data; hire after the demo; document everything |

---

## 14. Next 4 weeks

1. **World engine prototype (Phase B start).** Python pipeline for the demo area: download OSM, DEM and WorldCover (**waiting for approval: ≈800 MB**), project to UTM 33S, write 512 m tiles and the first data report.
2. **Runtime streaming prototype.** Load those tiles asynchronously next to the existing Gombe, with terrain and floating origin. Benchmark it in a built game.
3. **Characters:** the MetaHuman session finishes the build, tests and the film. Then make 6 more MetaHuman faces and real clothing/shoes in Unreal.
4. **Culture:** write the demo story outline and the first 100 Lingala lines with a native speaker. Start the license register.
5. **Report:** the first development report with all the numbers from §1, §4 and §5.
