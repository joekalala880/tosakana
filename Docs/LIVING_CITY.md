# TOSAKANA — Authentic Kinshasa Living City, Multilingual Voice Engine and Motorcycles

*Version 1.0 · 7 December 2026 · permanent requirement of the master roadmap (milestones **M4**, **M4.5**, **M4.6** in `ROADMAP.md`)*

**The rule behind everything here:** TOSAKANA shows the real Congolese way of life. It must never feel like an American city with Congolese names. Every vehicle, voice, street and sound is checked against real Kinshasa (photos, videos, people from each commune) before it is called done.

**Two rules that do not change:**
- **60 FPS stays the target.** Every system below is built to scale up and down with a measured budget. It is benchmarked like the world (3 runs, 1 % lows, thermal state), and a feature that breaks the budget is not merged.
- **No real brand, logo or company livery without a written license.** Vehicles look like what drives in Kinshasa, but use original models with no badges. "Transco-style" means an original city-bus livery, not Transco's. Sponsor brands come only through the ad system (`SPONSORSHIP.md`).

---

## 0. Requirements checklist (from you, 7 and 24 Dec 2026)
Each line becomes done only with a measured test and a review by Kinois:
- [ ] yellow, blue and red Congolese liveries where they are right (taxis, taxi-bus, motos)
- [ ] wewa motorcycles with real moto physics (§4)
- [ ] esprit de mort minibuses, taxis, buses, private cars, trucks (§1)
- [ ] heavy embouteillages, real driver behavior, morning and evening rush hours (§2)
- [ ] drivers and pedestrians speaking natural Lingala mixed with French, with many voices, not only yours (§3)
- [ ] street vendors, markets, malewa, ngandas, local trade (§5)
- [ ] the 100 billboard designs and the sponsor infrastructure (`SPONSORSHIP.md`; Version 19 has 45 premium screens + ~676 roadside slots)
- [ ] vehicle sounds, horns, street conversations
- [ ] **research first:** photos, videos and people from Kinshasa before modeling anything
- [ ] **60 FPS without an empty city:** each commune has a minimum density (people and vehicles in view) that the quality settings never go below; performance comes from levels of detail, pooling and fused meshes, not from removing life
- [ ] the full 4,250 km² stays playable; the 24 communes grow toward the whole province

## 1. Vehicles

| Vehicle | In the game | Notes |
|---|---|---|
| Taxis | yellow / blue / red liveries, where each is right for the period and commune (to research and check with locals) | shared taxi: stops for passengers anywhere, 4–5 people inside |
| **Esprit de mort** minibus (fula-fula / taxi-bus) | the old, overloaded minibus with the receveur (conductor) hanging from the door, calling the destination | the iconic Kinshasa vehicle: high priority |
| City bus | an original "transport en commun" livery on real bus routes | |
| Wewa moto-taxis and other motos | see the motorcycle system (§4) | |
| Trucks | cargo, sand, beer and water deliveries, overloaded "Fuso"-type trucks | |
| 4×4 pickups and SUVs, family cars, luxury cars | original models in the shape of what is common in Kinshasa (Toyota-type pickups and Land-Cruiser-type 4×4s, Mercedes-type saloons), no badges | |
| Commercial vehicles | vans, delivery motos, water and drinks trucks with **ad slots** for sponsor wraps | connects to `SPONSORSHIP.md` |

**Research notes (24 Dec 2026, web sources; still to check with Kinois and photos):**
- **Esprit de mort:** a Kinshasa nickname for the old second-hand **Mercedes 207-type vans converted into minibuses, painted yellow and blue**, named for their crash record. We model an original van of that shape without the badge.
- **Esprit de vie:** the newer government-ordered buses (often Transco), smaller than the big Transco buses. We use an original livery.
- **Taxis:** yellow and blue is the common taxi and taxi-bus color pair. Other colors per period and commune still need photos.
- **Motos sold in Kinshasa:** classified ads are full of **Bajaj Boxer**-type 100–150 cc commuter bikes, **TVS** (also the TVS King and Bajaj passenger tricycles) and **Haojue**. This shows what is for sale, not what wewa really ride; to confirm with drivers and photos. Our models copy the general shape (a simple 125–150 cc commuter with a long seat and a rack), never a badge.

**Photo references from you (24 Dec 2026; screenshots of a web image collection, photographers unknown).** We use them **only as reference** for shapes, colors and proportions. They are never copied into the game, and the textures are our own:

| Vehicle | What the photos show | How we build it |
|---|---|---|
| **Taxi jaune** | small hatchback (Yaris-type): **yellow body, silver-grey lower body and bumpers**; white DRC plate with a small flag on the left; worn | original small hatchback, yellow over grey, no badge |
| **Esprit de mort** | old Mercedes-207-type van: **yellow lower body, bright blue roof and window band**, dented, missing parts, a pole/antenna on the roof; some have **green roofs** instead of blue; passengers packed inside | original boxy van in that shape, yellow + blue (or yellow + green), damage and rust decals, sliding side door, the receveur at the door |
| **Esprit de vie** | white Hyundai-County-type midibus (about 7 m), a **blue / yellow / red swoosh** (the flag colors) along the side, a fleet number on the front | original white midibus with a flag-color swoosh. Our own name and artwork, not the official "Esprit de vie" graphic, until checked |
| **Transco-type bus** | white 12 m city bus, LED destination sign, a thin flag-color stripe along the side; **some carry full-side advertising wraps** (a purple wrap seen in traffic) | original 12 m bus, white + flag stripe; a **full-side ad slot** for the sponsor system; no Transco name or logo |
| **Wewa** | 125–150 cc commuter motos (often a **red tank**), drivers with helmets, **one or two passengers behind**, wewa drivers in **red vests** with "Wewa" and a phone number on the back | original commuter moto; red vest with a made-up number; passengers |
| **Traffic scene** | a long jam of yellow taxi-bus vans plus motos filtering beside them, a bus with an ad wrap, **billboards along the road**, a green fence on the median | the embouteillage target picture for M4 |

For every vehicle:
- **Congolese license plates**: the real DRC plate format, checked from photos; made-up numbers
- **interiors** (seen from the driver's view and through windows)
- **damage**: dents, broken glass, smoke
- **dirt and age**: dust, rust, patched seats; Kinshasa cars are old and repaired
- **local sounds**: engines, horns, the receveur's calls

## 2. Traffic

- **Embouteillages**: real jams on the big roads, worst at the known spots (Victoire, UPN, Kintambo Magasin, Boulevard Lumumba, Rond-Point Ngaba).
- **Rush hours:**
  - morning (about 6–9 h) toward Gombe
  - evening (about 16–20 h) out of Gombe
  - quieter at night and on Sunday morning (church)
- **Driver behaviour:**
  - honking
  - arguing (out of the window, or getting out)
  - overtaking on the shoulder
  - stopping anywhere for passengers
  - receveurs calling destinations
- **Motos** filtering between cars and using the shoulders.
- **Traffic police** at junctions (whistles, hand signals, stopping drivers, a "rapport").
- Street vendors walking between stopped cars.
- Accidents and breakdowns: a car pushed by people, a minibus with its bonnet open.
- **A different density and mix for each commune**, from data:
  - Gombe: offices, SUVs
  - Matonge and Kalamu: dense, taxis and motos
  - outer communes: motos, sand roads, trucks
  - Maluku: rural, few cars

**How it stays at 60 FPS (scalable simulation):**
- **3 levels of detail:**
  - near: full physics and animation
  - middle: kinematic on the road spline
  - far: a statistical flow, only a number of cars per road segment
- Vehicles are pooled and recycled, never created and destroyed.
- The fused-mesh technique of Version 18 is used for all traffic: one draw call per vehicle body, measured 29 → 77 FPS in Gombe.
- A budget per frame (ms) for the traffic brain. Lowering the quality setting lowers density, never the map size.

## 3. Language and voices (the Multilingual Voice Engine)

### What it must do
- **Lingala is the main street language**, with French mixed in naturally ("Ndeko, ozali malamu? Ça va un peu..."), as Kinois really speak.
- **Subtitles** in English, French and Lingala (choice in the settings).
- **Many voices:** men, women, elderly people, young people, professionals (police, bank teller, pastor, vendor, receveur).
- **Not only your own recordings.** Your voice and your friends' voices stay for the main characters. AI voices and other actors fill the city.
- **Lip sync from the audio, automatically** (the MetaHuman lip sync of Version 18 already works from audio).
- **Context lines:**
  - greetings
  - arguments
  - jokes
  - bargaining and buying
  - police stops
  - taxi and wewa fares
  - reactions to the player (fights, crashes, the player's clothes)
- **Generated and cached offline:** common lines are made once and shipped as audio files. There is no recurring cost per player.
- Optional, later: dynamic AI conversations for a few important characters, only if the cost per player is measured and fits the budget.

### Research so far (7 Dec 2026; to be tested, not yet trusted)

| Option | Lingala? | French? | Cost / license | Status |
|---|---|---|---|---|
| **UBC-NLP Simba-TTS-lin** (MMS-TTS / VITS architecture) | yes | no (separate model) | free; the card says **CC-BY-4.0** (credit required). The metadata looks inconsistent, so confirm it on the official page before use | to download and test: **ask the user first** |
| **DigitalUmuganda lingala_vits_tts** (VITS) | yes | no | free; license to check | to check |
| Meta **MMS-TTS** (facebook/mms-tts-*) | Lingala checkpoint exists (mirrored as khof312/mms-tts-lin) | yes (fra) | **CC-BY-NC 4.0: not allowed in a commercial game** | for internal tests only, never shipped |
| **Google Cloud Text-to-Speech** | listed by a third party as supporting Lingala (Congo-Kinshasa); not yet confirmed on Google's own page | yes | paid per character, with a free tier; needs an account | to confirm; **account and billing need you** |
| Azure Speech | Lingala (ln-CD) only for speech-to-text; no Lingala voice found | yes | paid | not for Lingala voices |
| ElevenLabs and similar | not confirmed for Lingala | yes | paid subscription | to test with a free trial only if you agree |
| French voices | many good free options (Piper fr voices, MMS fra for tests, system voices) | yes | check each license | |

**License check (24 Dec 2026), see `LICENSES.md`:** Simba-TTS-lin works (61 lines generated offline, 0.14 s per line), but it is a fine-tune of Meta's non-commercial MMS weights. It is a **prototype only, never shipped**.

**Clean paths to commercial Lingala voices** (in order of preference):
1. **Kinois voice actors, recorded with contracts.** This gives the best authenticity (real slang, emotion, natural French switching). It costs money, so you decide.
2. **Our own TTS model.** Train an open-source VITS / Piper-type model (MIT or Apache code) only on recordings we own: the actors from 1, with consent and contracts. Then one recording session becomes thousands of cached lines and many voices.
3. A paid cloud TTS with a commercial license, if one truly supports Lingala (Google listed by a third party; to confirm). There is a cost per character, but lines are generated once and cached offline.

The voice engine pipeline is built now:
- the dialogue table
- the offline generator
- the blind tests
- caching
- subtitles

It is independent of the voice source, so switching to approved voices later changes no game code.

**The way to 3,500 lines:**
1. Kinois approve the voice quality.
2. Grow the lines in batches by context:
   - greetings
   - wewa fares
   - vendors' calls
   - police
   - jam arguments
   - NPC-to-NPC talk
   - radio, news, football and ads
3. Every batch is reviewed by native speakers before it is generated and cached.

**Honest expectation:** Lingala synthetic voices today are robotic next to French or English ones, and the training data is mostly Bible readings, so the accent and the emotion are limited. The likely best mix is:
1. **Main characters:** real people (you, friends, later paid Kinois actors, with contracts).
2. **City crowd:**
   - the best free Lingala TTS
   - plus voice conversion, so one recording can become many voices (open-source tools; check each license)
   - plus a library of short recorded barks
3. **The test**, before anything is accepted: 3–5 Kinois rate pronunciation, accent, emotion and Lingala↔French switching on a blind sample (MASTER_PLAN §8).

### Pipeline
- One dialogue table, with fields:
  - id, speaker type, context
  - Lingala/French text
  - English and French subtitles
  - emotion
- A generator script makes the audio offline and caches it: `StreamingAssets/Voice/<voice>/<id>.ogg`.
- Lip sync from the audio, and a missing-lines report, as the Version 18 `story_lines_to_record.txt` already does.

## 4. Motorcycle system (complete, not decorative)

### Research first
Before modeling, collect references of real Kinshasa motos, from photos, videos and articles:
- the common models: Boxer-type commuter bikes, and the Chinese brands sold in Kinshasa
- colors
- racks, seat covers, mud flaps, stickers
- helmets and the wewa vest

Recent rules to reflect:
- Kinshasa's 2026 provincial edict on wewa (moto-taxis):
  - two helmets per moto (driver and passenger)
  - an identification vest
  - plates
  - limits on who may be carried
- **Its status has to be confirmed.** Its rules also become police checks in the game.

### Types
| Type | Use |
|---|---|
| **Wewa moto-taxi** | the player's job, NPC taxis everywhere |
| Boxer-style commuter | the most common moto |
| Private motos | NPCs, for sale |
| Police motos | patrols, chases |
| **Delivery motos** | jobs; **branded for sponsors** through the ad system |
| Sports motos | rare, expensive, fast |

Colors:
- yellow, blue, red and black
- other colors seen in the streets (from the research)
- worn paint, stickers

### Player features
- **Ride:** get on or off, ride, fall off on a crash.
- **Carry passengers.** **The wewa job:**
  - pick up a passenger who waves
  - bargain the fare in Lingala
  - drive them through traffic
  - get paid, with a rating
- **Buy** motos at dealers, **customize** them (paint, seat, rack, horn, stickers, plate frame), **refuel** at stations (sponsor-ready), **repair** at garages.

### Physics and animation
- Leaning with speed and steering.
- Front and rear brakes.
- Acceleration by engine and gear.
- Suspension.
- Wheelies or stoppies only on sports motos.
- Falls.
- **Rider and passenger animations:**
  - getting on and off
  - leaning together
  - the passenger holding on
  - feet down at a stop
- **Sounds:** small-engine (125–150 cc), horn.

### NPC wewa
- Weave through traffic and use the shoulders.
- Pick up and drop off passengers.
- Speak Lingala and French ("Ozo kende wapi? Mille cinq cents!").
- Present in all 24 communes, with a density from the commune data.
- Same traffic levels of detail and pooling as cars, to keep 60 FPS.

### Acceptance (M4.6)
- A player can do 10 wewa fares in a row without a bug.
- A moto at full speed through a jam at 60 FPS (1 % low ≥ 30).
- 100 NPC motos around the player at 60 FPS.
- 3–5 Kinois say the motos and the wewa look and sound right.

## 5. Cultural authenticity
- Street markets:
  - Marché Central (Zando)
  - Gambela
  - Liberté
  - local markets in every commune
- Malewa restaurants (plastic chairs, pots, the menu board).
- Ngandas.
- Churches (Sunday crowds, music).
- Football (Leopards fans in a fictional form, without the federation's marks unless licensed; a match night on the street).
- La Sape.
- Wedding processions, funerals with fanfares.
- **Each of the 24 communes has its own feel:**
  - Gombe: offices and the river
  - Matonge and Kalamu: music and nightlife
  - Masina and Ndjili: dense and busy
  - Mont-Ngafula: hills and villas
  - Maluku: rural
- The 100 placeholder ad designs and the sponsor slots (`SPONSORSHIP.md`) are part of the street look.

## 6. Cost
- **$0** for the systems, the free TTS tests and the placeholder art.
- To ask you before spending anything:
  - paid TTS (if a free option is not good enough)
  - Kinois voice actors (contracts)
  - motorcycle and vehicle models from the Asset Store or Fab (each one with its price and license)

## V20 progress log
- **Passenger fares (code done, compiles; to test in the V20 build):** in a taxi jaune or a wewa, every job is a passenger.
  - The passenger is visible: behind the rider on the moto, on the back seat in the taxi.
  - Each pickup opens a short Lingala/French price haggle (3 variants), with the subtitle on screen. The lines are in the dialogue table to be voiced.
  - A wewa fare pays about 60 % of a taxi fare.
  - Next: passengers waving from the curb, several passengers in shared taxis (the Kinshasa "taxi-bus" way), and the receveur calling the destination.
- **Voice cast:** each character keeps one AI voice; only approved and licensed voices play (`VoiceCast.cs`, `cast.json`).
