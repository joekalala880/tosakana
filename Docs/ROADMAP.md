# TOSAKANA — Development Roadmap

*Version 2.2 · 26 December 2026 (V20 assessment) · Version 2.1 was 25 December 2026 (publishing strategy: V20 free public alpha) · Version 2.0 was 1 December 2026 · replaces the Version 14 roadmap (still in git history) · read with `MASTER_PLAN.md` (vision, standards) and `STATUS.md` (what is done today)*

The goal stays the same: Kinshasa's own open-world game, with the quality, scale, freedom and depth of GTA IV / GTA V as the reference, and nothing copied from them (no assets, map, characters or story).

This roadmap turns that into milestones you can check. Every milestone has:
- **acceptance criteria**: measured, not "it looks done"
- **dependencies**: what must come first
- **cost**: within a budget of about **$250 per month**; every purchase is asked first

It is honest about scale. TOSAKANA is built by one developer with AI help. GTA V took about 1,000 people and about $265 million. So the strategy is to **be excellent in a small area first, then grow**, with each step earning attention (and later money) for the next.

**From the Version 14 roadmap:**
- **Done:** phase 1 (save/load, pause menu, settings, respect ladder, stats) and phase 2 (story system, cutscenes, chapter 1 with 3 missions).
- **Done, on a much bigger scale:** the start of phase 5 (bigger real Kinshasa). Gombe is rebuilt from OpenStreetMap, and the streamed 4,250 km² world is built.
- **Begun:** phase 8 (realistic art): MetaHumans.
- **Not yet built:** phases 3, 4, 6, 7 and 9, which are folded into milestones M4–M7 below.

---

## Publishing strategy (changed 25 Dec 2026)

We no longer wait for the whole game. **V20 is TOSAKANA's first free public alpha**, on itch.io, for Windows and macOS. **Target: February or March 2027**, depending on quality and testing. After V20 the game grows release by release from players' feedback, toward the full Kinshasa vision (nothing in the long-term plan is dropped).

**Nothing is published without your final approval:** no upload, no store page, no post.

**Where we are (26 Dec 2026):** about 40% of the way to V20, with 13 major steps left. The V20 build passes all 219 gameplay checks and plays all three story missions start to finish. The steps, in order, are in `RELEASE_CHECKLIST.md`; the measured state of each area is in `STATUS.md`. Realistic dates: private test in late February 2027, public alpha around mid-March 2027.

---

## 0. Principles for a small studio with AAA ambitions

1. **The vertical slice first.** One polished, playable piece of Kinshasa sells the game, attracts players, partners and funding, and sets the quality bar.
2. **Free professional tools before paid ones:**
   - Unity Personal (free under its revenue limit)
   - MetaHuman (free)
   - OpenStreetMap, Copernicus and ESA data (free, credited)
   - Mixamo (free with an Adobe account)
   - Blender (free)
   - free Unity Asset Store packs
3. **Measure everything.** Benchmarks, tests and geographic checks run at every milestone (MASTER_PLAN §4–6).
4. **One engine for many cities.** The world pipeline already works for any place OpenStreetMap covers. Matadi, Lubumbashi, Kisangani and Mbuji-Mayi are new data runs plus local detail, not new engines.
5. **Keep every license clean** (`LICENSES.md`), and protect the name and the art before going public.

---

## 1. Milestones

| # | Milestone | Target (realistic) | Depends on |
|---|---|---|---|
| **M0** | Version 18 stabilized: a playable Mac demo you test yourself | Dec 2026 | current work |
| **M1** | Gombe at 60 FPS; graphics settings for weaker computers | Jan 2027 | M0 |
| **M1.5** | **V20 — free public alpha (itch.io, Windows + macOS)**: realistic Gombe, Congolese vehicles and wewa, pedestrians, playable characters, at least 3 enjoyable missions, in-game feedback, trailer and screenshots | **Feb–Mar 2027** | V19c stable |
| **M2** | **Vertical slice "Kinshasa Demo"**: 5 communes polished, Joel and Nzola finished, 6 missions voiced in Lingala | Mar–Apr 2027 | M1 |
| **M2.5** | **Sponsor-ready slice**: ad slots (billboards, LED screens, sponsored taxis and buses, fuel stations, banks, telecom kiosks, radio), campaign swapping, impression reports, 100 placeholder billboard designs, a sponsor showcase (see `SPONSORSHIP.md`) | Apr–May 2027 | M2 |
| **M2.7** | **TOSAKANA Advertising Manager** for corporate sponsors: independent campaigns per placement (buses, taxis, wewa motos, billboards, LED screens), targeting by commune / vehicle type / premium location, scheduling, remote updates with offline fallback, admin approval of every creative, downloadable privacy-conscious sponsor reports | H2 2027 | M2.5 |
| **M3** | Public demo: Steam page, trailer, festival submissions, Windows build | May–Jun 2027 | M2 |
| **M4** | **Authentic Kinshasa living city** (see `LIVING_CITY.md`): Congolese taxis, esprit de mort minibuses, buses, trucks, embouteillages and rush hours, traffic police, vendors, pedestrians with routines, weather, city events, a different life in each of the 24 communes | H2 2027 | M2 |
| **M4.5** | **Multilingual Voice Engine**: Lingala first with natural French mixing; EN/FR/Lingala subtitles; many voices (not only yours); offline-cached generated lines; automatic lip sync; context conversations | starts now (research), H2 2027 | M2 |
| **M4.6** | **Complete motorcycle system**: wewa moto-taxi job, passengers, buy / customize / refuel / repair, real moto physics and rider animations, NPC wewa in all 24 communes, sponsor-ready delivery motos | H2 2027 | M4 |
| **M5** | RPG layer: phone, money, jobs, businesses, property, clothing stores, garages, interiors, activities; story chapters 1–2 | H2 2027 – H1 2028 | M4 |
| **M6** | The full 4,250 km² content-complete, then the whole province (9,965 km²) | 2028 | M4 |
| **M7** | **Steam Early Access** (Windows + Mac) | 2028 | M3, M5 |
| **M8** | Mobile edition (separate optimized build, Android first) | after M7 | M7 |
| **M9** | New cities: the Matadi corridor first, then Lubumbashi, Kisangani, Mbuji-Mayi | after M7 | M6 |
| **M10** | Consoles (with a publisher or partner: dev kits, certification) | after M7 | M7 + funding |

### M0 — Version 18 stabilized (now)
**Contents**
- Fix Gombe's renderer count (measured: 43,136 renderers, about 5 FPS)
- Combined release build: MetaHumans + Gombe in the true frame + the 4,250 km² world
- 100 km drive with the real car
- Full regression tests on the release copy

**Acceptance**
- In the built game, on the reference Mac:
  - Gombe ≥ 30 FPS average
  - Streamed city ≥ 60 FPS uncapped
  - 1 % low ≥ 30 FPS
  - No freeze over 1 s across 3 identical runs
- 100 km real-car drive: 0 falls through the ground, 0 holes
- Joel is the player in the built game
- Story missions 1–3 pass; save/load passes

**Cost:** $0

### M1 — Performance and stability
**Contents**
- Building level of detail (Gombe and the streamed city)
- Culling distances by layer
- GPU instancing for repeated props
- Mesh and buffer pooling
- Shader warm-up (no first-time compile hitches)
- Graphics presets Low / Medium / High / Ultra (Low, Medium and High done 27 Dec 2026, with a first-start choice; Ultra later)
- A Windows test machine

**Acceptance**
- **60 FPS average in Gombe** on the reference Mac (High)
- 1 % low ≥ 40
- **30 FPS on Low** on a 5-year-old mid-range Windows laptop
- 30-minute soak test with memory growth ≤ 5 %

**Cost:** $0. Optionally a used Windows test PC (~$300–500 once, only with your OK).

### M1.5 — V20: the first free public alpha (Feb–Mar 2027)
**Before V20 starts:** V19c passes all its tests:
- subtitles, the five vehicles, rain and dirt streets, heavy traffic, ads;
- then the 100 km drive in V19d.

**Contents**
- **Realistic Kinshasa graphics:**
  - polished Gombe streets (sidewalks, curbs, palms, street furniture, shop fronts, wear and dust);
  - lighting, day and night, rain.
- **Congolese vehicles:** taxi jaune, esprit de mort, midibus, city bus, and the **wewa** moto-taxi (rideable, with passengers).
- **Pedestrians** with Kinshasa clothing and routines; heavy, believable traffic.
- **Playable characters** (at least the main character, with clothing choices).
- **At least 3 enjoyable missions**, with Lingala/French/English subtitles. For example a wewa passenger run, a taxi fare under time pressure, and a story mission. Each is playtested until it is fun.
- **Feedback system:**
  - in game (F1 or the pause menu): report a bug, suggest a feature, rate the game 1–5;
  - it attaches the game version, the place in the city, the FPS and the settings (no personal data);
  - saved to a file the player can send; online sending only once you approve a service and its privacy note.
- **Install size:**
  - target 0.5–1.7 GB (`STORAGE_PLAN.md`);
  - today's whole-map build is 1.2 GB installed and about 0.5 GB to download.
- **Rights:**
  - every distributed asset and voice has commercial or redistribution rights, written in `LICENSES.md`;
  - **no non-commercial AI voice** in the alpha;
  - if no cleared AI voice is ready, the alpha ships with subtitles plus approved recordings only (`AI_VOICE_LICENSING.md`);
  - no real brand without a license.

**Release package (prepared, published only with your approval)**
- Windows and macOS builds. The Mac build is signed and notarized if you join the Apple Developer Program ($99/year, your decision); otherwise players must allow it by hand.
- An official trailer (60–90 s) from real gameplay footage.
- 10–20 screenshots.
- The itch.io page text (EN/FR, with Lingala), a press kit, credits and licenses, known issues, and system requirements.
- A crash-free check on several Macs and Windows PCs.

**Acceptance**
- 60 FPS target on the MacBook Air M5;
- no crash in a 2-hour session;
- all 3 missions completable;
- every asset license checked;
- your final approval.

**Cost:** itch.io is free (you choose its revenue share). A Windows PC for testing, or friends' PCs. Optional Apple Developer Program.

### M2 — Vertical slice "Kinshasa Demo" (the most important milestone)
**Contents**
1. **Area:** Gombe, Lingwala, Barumbu, Kinshasa and Kintambo with the river front and the Grand Marché, polished (Kinshasa facades, shop signs, parcel walls, vegetation, landmarks)
2. **Characters**
   - Joel and Nzola finished: clothing, shoes, hair, faces, lip sync
   - Motion capture (Mixamo first) for walk, run, sprint, jump, fights, car entry/exit (29 Dec: walk, jog, sprint, turning and camera approved by Joel for Joel and Nzola; jump not yet; small jerks left in fights and car entry)
   - At least 12 distinct pedestrian MetaHumans of different ages and builds
3. **Story:** 6 missions (about 45 minutes), cinematic cutscenes
4. **Voice:** **every line voiced in Lingala** by you and your friends (Kinshasa slang and French where people really use them), with Lingala / French / English subtitles
5. **Music:** 1 radio station with licensed or commissioned Congolese music

**Acceptance**
- M1 performance targets hold in the slice
- 0 open cultural-review issues
- 10 Congolese playtesters (Kinshasa + diaspora) rate "feels like Kinshasa" ≥ 4/5
- 0 crashes in 10 hours of playtesting

**Cost (estimate)**

| Item | Cost |
|---|---|
| Mixamo animations | free |
| MetaHuman-compatible clothing (Fab / Asset Store; free first, paid only with your OK) | $0–150 |
| Microphone and pop filter, if needed | $50–100 |
| Music | commission 2–3 Congolese artists, or license tracks by written agreement: $100–500, spread over months |

### M2.5 — Sponsor-ready slice
**Contents:** the advertising and sponsorship system of `SPONSORSHIP.md`, with original placeholder brands only until real sponsors sign. The sponsor showcase is for presentations to Congolese companies (telecoms, banks, breweries, fuel).

**Acceptance**
- At least 150 ad slots in the slice
- Campaigns swap without rebuilding the game
- Impression reports work
- A showcase video plus a build
- 100 placeholder designs approved by you
- 0 real brands in public builds

**Cost:** $0 (a designer and a contract review later, only when a sponsor is serious).

### M2.7 — TOSAKANA Advertising Manager (future)
A tool for sponsors and for us, built on the in-game ad system (`Assets/Scripts/Ads/AdSystem.cs`).

**Already in the game (V19, built, not yet fully tested):**
- Billboard and LED screen campaigns, swapped without a rebuild.
- Vehicle ads with their own campaign: bus side panels, taxi roof signs, wewa delivery boxes (`-adVehicleCampaign`, F6).
- Impression totals per slot and per brand (`ad_report.txt`).

**To build:**
| Feature | Notes |
|---|---|
| Independent campaigns per placement | buses, taxis, wewa motos, billboards, LED screens: each its own campaign file |
| Targeting | by commune, by vehicle type, by premium location (the 45 premium screens are named) |
| Scheduling | start and end dates, time of day (e.g. night slots on LED screens), share of voice between sponsors |
| Remote updates | signed campaign packages downloaded when online; checked before use |
| Offline fallback | the last approved campaign stays cached; if nothing is approved, our original placeholder ads show. The game never needs internet to run |
| Admin approval | every creative is approved by us before it can appear (content rules, license proof for real brands); unapproved packages are refused by the game |
| Sponsor reports | downloadable PDF/CSV: views, seconds in view, screen share, by placement and commune. **Totals only**: no player identity, no location history, no tracking IDs. Sending stats is opt-in for players |
| Web dashboard | for sponsors to upload creatives and read reports (later; hosting costs money, so you decide) |

**Acceptance**
- A sponsor's campaign can be limited to buses in Gombe, say, and the report proves it ran only there
- With internet cut, the game starts and shows the cached or placeholder ads
- An unapproved creative never appears in a test build
- A report can be produced and read by a non-technical person

**Cost:** $0 for the in-game parts. A web dashboard needs hosting (about $5–20 per month) and a privacy and contract review before real sponsors: only with your OK.

### M3 — Public demo
**Contents**
- Windows + Mac builds
- 2-minute trailer
- Steam page ("Coming soon", wishlists)
- Press kit
- Steam Next Fest, Africa-focused showcases, Kinshasa university events

**Acceptance:** the demo runs crash-free on 3 Windows machines and 2 Macs; the Steam page is live; 1,000 wishlists as a first target.

**Cost**

| Item | Cost |
|---|---|
| Steam Direct (per game, recouped after $1,000 of revenue) | $100 |
| Apple Developer Program (to sign and notarize the Mac build) | $99 / year |
| Trademark search, then a filing for "TOSAKANA" | from ~$350 per class in the US; separately in the DRC and the EU; ask a local lawyer |

### M4 — Living city (old phases 5–7)
**Contents**
- Traffic on the streamed road network:
  - lanes from OSM
  - junctions and traffic lights
  - taxis and taxi-bus stops
  - motos weaving through traffic
  - buses on real routes
- Pedestrians with daily routines (home → market → work → church → nganda), by time of day
- Vendors and markets
- Weather: rain, thunderstorms, wet roads, flooding in the real low areas (using the real elevation)
- Police patrols, roadblocks, a helicopter, ambulances
- City events: a wedding procession, a match night, a market fire, a funeral with a fanfare
- Nightlife
- Car damage and fuel

**Acceptance**
- 200 active vehicles and 300 pedestrians around you at 60 FPS
- **Never an empty city:** a minimum density per commune (from `LIVING_CITY.md`) holds at every quality setting
- Kinois reviewers confirm the vehicles, liveries, sounds and street talk feel like Kinshasa (research first, then modeling)
- 30 minutes of traffic without gridlock
- Weather changes without hitches

**Cost:** $0–100 for vehicle models (ask first).

### M4.5 — Multilingual Voice Engine (permanent requirement)
**Contents:** `LIVING_CITY.md` §3. First steps:
- test the free Lingala TTS models (download asked first)
- confirm Google Cloud's Lingala voice
- make a blind listening test with 3–5 Kinois
- build the dialogue table and the offline generator

**Acceptance**
- 500 cached street lines in Lingala/French, across at least 8 distinct voices (male, female, elderly, police...)
- Kinois raters score pronunciation and naturalness ≥ 3.5 / 5
- Lip sync works on generated audio
- Subtitles in 3 languages
- $0 recurring cost per player

**Cost:** $0 for free models. Paid TTS or Kinois voice actors only with your approval.

### M4.6 — Motorcycle system (permanent requirement)
**Contents:** `LIVING_CITY.md` §4, after research of real Kinshasa motos and the 2026 wewa rules.

**Acceptance:** `LIVING_CITY.md` §4.

**Cost:** $0 with our own models. A bought moto model only with your approval.

### M5 — RPG layer, activities and story (old phases 3, 4, 9)
**Contents**
- **Smartphone:** contacts, map, missions, bank
- **Economy:** wages, prices in Congolese francs and dollars
- **Jobs and activities:** taxi, delivery, market seller, street races, boxing tournaments, airport missions
- **Ownership:** businesses (nganda, car wash, wax-cloth shop, nightclub), property (homes, garages)
- **Places:** clothing stores (sapeur culture), restaurants
- **Interiors:** your home, shops, clubs, the clinic, the police station
- Character progression
- Story chapters 1–2 (about 20 missions)

**Acceptance:** every system has automated tests; saving and loading covers all progress; 20 missions with 0 blocking bugs.

**Cost:** voice recording sessions with friends (thank-you payments, about $50–100 per session).

### M6 — The whole province
**Contents**
- The 4,250 km² content-complete:
  - villages
  - farmland
  - forest
  - the N1
  - the river with boats
  - Maluku
- Then the rest of Maluku (9,965 km² in all)
- Coverage report per commune ≥ 95 % of OSM roads and names
- Building gaps filled with open building data (license checked)

**Acceptance:** 100 km drives in every direction with 0 holes; geographic checks (MASTER_PLAN §4) pass; memory ≤ 5 GB.

**Cost:** $0 (open data); maybe cloud storage for data ($5–10/month).

### M6.9 — Storage optimization (before any publication; permanent requirement)
Plan, measurements and steps: **`Docs/STORAGE_PLAN.md`**.

**Goal:** the smallest install without losing gameplay, graphics or any of Kinshasa. Target **0.5–1.5 GB** for the optimized desktop edition; the mobile edition is optimized separately.

**Contents**
- Only used assets in the build.
- Compressed textures, meshes, animations and audio.
- No AI models, tools, tests or temporary files in the build.
- No duplicate assets.
- Packed and compressed world tiles.
- Optional high-resolution texture pack.

**Acceptance:** the installed size and download size measured on Steam, Google Play and the App Store; no FPS or picture loss against the previous build (same benchmark routes).

### M7 — Steam Early Access
**Contents:** M2–M5 content, achievements, settings, controller support, Lingala / French / English.

**Acceptance:** 20 hours of content; crash rate < 1 % of sessions; positive playtest reviews.

**Cost:** marketing within the budget (trailers, creators' keys).

### M8 — Mobile
**Contents**
- A separate, optimized build:
  - smaller streaming radius
  - simpler shaders
  - fewer MetaHumans
  - touch controls
- Android first (Google Play: $25 once), then iOS (included in the Apple program)

**Acceptance:** 30 FPS on a mid-range Android phone (for example a Galaxy A54); download ≤ 1 GB if possible (M6.9), never more than 4 GB; 30-minute battery test.

### M9 — Other cities
Each city:
- run the world pipeline on its OSM / DEM / land-cover data
- add local landmarks and its language (Kikongo in Matadi, Swahili in Lubumbashi and Kisangani, Tshiluba in Mbuji-Mayi)
- a new story arc

### M10 — Consoles
Through a publisher or platform programs (dev kits, certification, rating fees). Funding needed first.

---

## 2. Budget plan (about $250 per month)

| Period | Monthly use | One-time (ask first) |
|---|---|---|
| Dec 2026 – Mar 2027 (M0–M2) | $50–100: clothing assets, voice sessions, a mic | — |
| Apr – Jun 2027 (M3) | $100–150: music, trailer tools | Steam $100, Apple $99/yr, trademark search |
| H2 2027 (M4–M5) | $100–200: vehicle models, voice sessions, music | Windows test PC (optional) |
| 2028 (M6–M7) | $150–250: marketing, music, storage | trademark filings |

The unused part of each month is saved for M7 marketing and legal costs. Grants worth applying for:
- Epic MegaGrants
- national and francophone culture funds
- African games and creative-industry programs
- university partnerships

---

## 3. How the two Claude sessions work together

| Session | Owns these files | Does not touch |
|---|---|---|
| **World engine** | `Assets/Scripts/World/*`, `WorldStreamer.cs`, `GombeBuilder.cs`, `GombeDetail.cs`, Gombe scenes and tiles, `Editor/Gombe*`, `Editor/WorldSetup.cs`, `Editor/TosakanaBuild.cs`, `tools/world/*`, `Docs/World/*`, `Docs/MASTER_PLAN.md`, `Docs/ROADMAP.md`, `Docs/STATUS.md`, `Docs/LICENSES.md`, world tests | MetaHuman files |
| **Characters** (MetaHuman session) | `MetaHuman*.cs`, `Body.cs`, `Editor/MetaHuman*`, `Assets/ThirdParty/MetaHumans`, MetaHuman tests | world files, Gombe builder / scenes |
| Shared (announce before editing) | `GombeStory.cs`, `BenchmarkPlay.cs`, `DayNight.cs`, `Voice.cs` | — |

**Rules**
- **The benchmark lock** `~/Tosakana_Data/BENCHMARK_RUNNING`: whoever runs a benchmark, build, film or heavy job holds it. The other waits, and its heavy jobs are paused automatically.
- **Commits:** stage only your own files by path; ask the user before pushing.
- **One release build** made from both sessions' work (`~/Tosakana_Data/make_release.sh`).
- **Monitoring:** `~/Tosakana_Data/monitor.csv` (CPU, RAM, swap, GPU, thermal, disk, lock holder).

---

## 4. What needs you
- **Sign-ins:** Adobe (Mixamo), Epic / Fab (clothing), Steam, Apple. You type passwords; Claude never does.
- **Voices:** the default voices will be AI or consented Kinois voices with commercial rights (`AI_VOICE_LICENSING.md`), not your personal voice. Your recordings stay a backup.
- **Publishing:** your final approval before anything goes public (itch.io, Steam, social media).
- **Purchases:** every one is asked first, with its price and license.
- **Cultural review:** 3–5 people you trust (MASTER_PLAN §8).
- **Playtesting** the builds on your Mac (and later a Windows PC).
- **Kinshasa buildings and landmarks:** some need Blender modeling (you, a friend, or a hired 3D artist later).
