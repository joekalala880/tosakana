# V20 graphics plan: from blocky to believable Kinshasa

- **Reference:** GTA IV is the minimum bar for V20 and GTA V is the long-term goal. The architecture, people and street life are Kinshasa's own.
- **Scope:** the whole 4,250 km² world stays. **Gombe gets the polish first**, then Boulevard du 30 Juin, then the other communes in order of player traffic.
- **Rule:** nothing ships without your approval of before-and-after screenshots and a video for that improvement.

**Update 25 Dec 2026:** Joel's 74 reference pictures are studied in [V20_VISUAL_RESEARCH.md](V20_VISUAL_RESEARCH.md). Its section 11 sets the order of work. The main corrections:
- the sky must be pale and hazy;
- towers are salmon, ochre or cream, with AC units on most windows;
- the boulevard needs a median guard rail, red-white kerbs and double-arm lamps;
- the laterite must be more orange;
- taxis are small hatchbacks, and the esprit de mort is a boxy van in yellow or blue and yellow;
- markets need parasols and plastic chairs.
Boulevard photos are now covered by the pack. Still needed from Kinois testers: confirm the Sozacom building (OSM 580446661?) and the grand hotel footprint.

## 1. Where we are (honest "before", V19b showcase, 25 Dec 2026)

See `~/Tosakana_Data/media/v19b/showcase_01..12.png`.

| Area | Now | Gap to GTA IV |
|---|---|---|
| Buildings | flat boxes, one window texture tiled, a few colours | **very large**: no balconies, ledges, shutters, AC units, water tanks, wear, roofs |
| Vehicles | stacked boxes; no glass, wheel arches or lights shape | **very large** |
| Pedestrians | simple figures, a few colours, basic walk | **very large** |
| Palms and trees | a few flat cards on a pole | large |
| Lighting | ACES, bloom, soft shadows, 4 cascades; **no ambient occlusion**; clean blue sky | medium: no haze, no contact shadows, light too "clean" for Kinshasa |
| Roads | real CC0 asphalt and dirt textures; clean paint | medium: no cracks, patches, sand drifts, faded paint, gutters |
| Shops and markets | coloured boxes with sign strips | large: no stalls, umbrellas, goods, crowds |
| Billboards | working ad system, placeholder brands | small: needs frames, lights, posters on walls |

**Conclusion:** the biggest wins are buildings, vehicles and people. Code alone cannot reach GTA IV for vehicles and people: they need real 3D models (section 4).

## 2. Workstreams, in order

Each step ends with before-and-after shots from the **same camera positions** (section 6).

### G1. Light and atmosphere (cheap, the whole city at once)
- Screen-space ambient occlusion (URP has it built in): contact shadows under cars, in doorways and under balconies.
- Tropical haze: warm, humid air with distance fog tinted by the hour.
- Kinshasa sky: hazy, pale, with afternoon cumulus. Never the clean postcard blue.
- Colour grading per time of day:
  - golden 17:30;
  - the short dusk;
  - night with sodium and LED lights and generator-lit shops.
- Reflection probes for wet roads (they work with the V19c rain).
- **Cost:** about 1–2 ms on the M5. A low-spec preset turns AO off.

### G2. Buildings and facades (biggest visual change)
- **Facade generator** using trim sheets. One 2K texture set holds ledges, balcony rails, louvres, roller shutters, window frames, stains and wall paint. Every building reuses it, so there are almost no new megabytes.
- **Kinshasa facade types:**
  1. **Gombe colonial** (1920–1950s): arcades at street level, tall shuttered windows, flat roofs, faded ochre and white.
  2. **Modernist towers** (1960–80s): concrete brise-soleil grids, AC units, stained concrete. This is Boulevard du 30 Juin.
  3. **New glass towers** (2010+): blue glass, tiled bases.
  4. **Cité houses**: one or two floors, painted plaster, metal gates, walls with broken-glass tops, corrugated roofs.
  5. **Shops and ngandas**: hand-painted signs, roller shutters, a plastic awning, a phone credit umbrella outside.
- **Life on the facade:**
  - water tanks and satellite dishes on roofs;
  - laundry on balconies;
  - generators;
  - tangled electric wires between poles;
  - rust streaks under AC units;
  - red-dust on the lower 50 cm of every wall.
- Every building keeps its real OSM footprint and height. Only the skin changes.
- **LOD:** full detail within 150 m; a baked flat texture beyond; a box with the baked texture beyond 600 m.

### G3. Boulevard du 30 Juin, recognizable
The boulevard gets a hand-made pass built from what a Kinois would recognize:
- the very wide divided boulevard;
- the central median with palms and lamps;
- the big modernist office towers;
- the Gare Centrale area and Place de la Gare;
- the roundabouts and their monuments;
- the hawkers at the crossings;
- the yellow taxis and esprits de mort at the stops.

**What I need from you or the private testers:**
- 20–40 recent photos of the boulevard, both directions;
- the 10 buildings and spots people would use to say "that's the Boulevard";
- your corrections from the first screenshots.

No company logos on buildings without a licence (signs become placeholders).

### G4. Roads and streets
- Decals:
  - cracks, patches, potholes on asphalt (the V19c dirt potholes are already done);
  - oil stains;
  - **red sand drifting onto the asphalt edges**;
  - faded and missing lane paint;
  - open gutters and broken kerbs.
- Speed bumps ("dos d'âne"), plastic bags, puddles that stay after rain.

### G5. Vegetation
- Proper palm models:
  - coconut palm and oil palm with real fronds;
  - the royal palms along the boulevards;
  - mango trees, banana plants;
  - roadside grass and weeds in the cracks.
- Wind sway in the shader. Instancing keeps the cost small.

### G6. Markets and street life
- Stall kits:
  - wooden tables;
  - parasols;
  - tarps;
  - basins of fish and pondu;
  - piles of bread;
  - phone credit sellers;
  - shoe-shine boxes;
  - charcoal sacks.
- Zando and the markets of Gambela and Liberté get dense stall layouts and crowds.

### G7. Vehicles (needs real models: section 4)
The five drivable kinds plus traffic:
- **yellow taxi:** a generic 1990s saloon, not a real brand;
- **esprit de mort:** a battered minibus with roof cargo;
- **taxi-bus;**
- **city bus;**
- **wewa motorcycle;**
- **traffic:** pick-ups, SUVs (with tinted glass), trucks.

Each has glass, a modelled interior at low detail, working lights, damage and dirt layers, and racks of luggage.

### G8. Pedestrians (needs real models: section 4)
- 30+ base bodies (men, women, children, elderly), with clothes swapped from a kit:
  - pagne/wax dresses;
  - football shirts (with no real clubs' logos);
  - suits for sapeurs and office workers;
  - school uniforms;
  - police and roulage uniforms.
- Animations:
  - walking and carrying loads on the head;
  - phone calls;
  - arguing and laughing in groups.
- LOD down to impostors beyond 80 m, so crowds stay dense.

## 3. Performance and size budget (V20 alpha)

| | Target |
|---|---|
| FPS (M5, Gombe, heavy traffic) | 60, 1 % low ≥ 30, no freeze > 1 s (unchanged rule) |
| Low-spec Windows (GTX 1050 / Intel Iris Xe class, 8 GB) | 30 FPS on the low preset |
| Graphics share of the download | **≤ 350 MB** of the < 1 GB total |
| Facade trim sheets | 4–6 sets × 2K, compressed (BC7 on PC, ASTC on Mac): ~40 MB |
| Vehicle models | 12 models × ~3 MB: ~40 MB |
| People | 30 bodies + clothing kit, shared textures: ~120 MB |
| Vegetation and props | ~40 MB |
| Optional high-res pack | 4K textures as a separate download, not in the base game |

- Every change is measured with the existing benchmarks (100 km drive, heavy traffic, showcase).
- A change that breaks the FPS rule is fixed or turned into a "high" option.

## 4. Where real models come from (no spending without your approval)

**Free sources that allow commercial use**, checked before each one is used. Licences go in `Docs/LICENSES.md`.

| Source | Licence | Good for |
|---|---|---|
| Poly Haven, ambientCG | CC0 | textures, HDRI skies, some props (already used) |
| Quaternius, Kenney | CC0 | props, simple vehicles (too stylized for heroes) |
| MakeHuman / MPFB (Blender) | CC0 for exported characters | **realistic base bodies for pedestrians** |
| Mixamo | free, royalty-free in games; needs an Adobe sign-in by you | animations |
| Sketchfab (CC-BY models only) | per model, with credit | some vehicles and props; each one checked |
| Blender | GPL; the models we make are ours | building our own vehicles and props |

**What this needs from you:**
1. **OK to download Blender** (free, about 350 MB) and the MPFB add-on (about 30 MB). With them I can script vehicle and people models that look far better than what code inside Unity can make.
2. Optional, **later and with your approval**: paid 3D artists for the hero vehicles and characters. A Congolese 3D artist would be best: they know the esprit de mort by heart.

## 5. What I can do now without anything new

- G1 light and atmosphere.
- G2 facade generator and its trim sheets, built from the CC0 textures we already have.
- G4 road decals.
- G5 better procedural palms.
- G6 market stall kits from simple shapes and CC0 textures.

These cover most of what you see on screen in Gombe.

## 6. Before and after, for your approval

- **Fixed shot list:** the same 12 camera positions as the V19b showcase:
  - Boulevard du 30 Juin;
  - Place de la Gare;
  - a market;
  - a cité street;
  - night;
  - rain;
  - and others.
  Plus one 60 s drive video on the boulevard.
- Every step adds a folder `~/Downloads/Tosakana_Files/V20_graphics/<step>/` with:
  - `before_XX.png` / `after_XX.png` side by side;
  - a short drive video;
  - the FPS and size measured.
- You approve or reject each step. Rejected steps are rolled back.

## 7. People, landmarks, sound and conversations (update, 25 Dec 2026)

Your note: clothes alone are not enough if the people underneath are capsules. Here is where each part stands. Nothing
below is in the game yet; it all waits for V19c to pass, and then for the in-game before/after footage.

### People: three levels
| Distance | Who | What they are |
|---|---|---|
| You, story characters, the crowd nearest the camera (about 45 m) | Joel, Nzola, Ya Kasongo, Mama Nzola, Bozi, Mpiana... | **MetaHumans** (already in the game since V17: `MetaHumanCast`, `MetaHumanMotion`, with moods, face animation and a talking mouth) |
| Middle and far crowd, passengers inside vehicles | everyone else | **New smooth skinned body** (`tools/staging/PeopleKit.cs`): one continuous skin (hips, waist, chest, shoulders, sculpted head with jaw, tapered limbs, hands, shoes), about 1,900 triangles, the same joints as `Body`, so all walk and fight animations still work. Replaces the capsules. |
| Very far | crowds beyond about 80 m | impostors (flat cards), later |

What still needs your OK or your help:
1. **More MetaHuman faces.** The crowd pool reuses Joel's and Nzola's bodies with changes. Real variety needs new
   MetaHumans (older people, children, more faces), made in MetaHuman Creator in your Unreal Engine 5.7. I can drive it
   with you, or you make them. Check the current MetaHuman licence each year (`Docs/LICENSES.md`).
2. **Realistic mid-crowd bodies.** The smooth body is a big step up from capsules, but it is not photoreal. The free way to
   get realistic bodies is MakeHuman / MPFB (CC0), which needs **Blender (about 350 MB) and MPFB (about 30 MB): still
   waiting for your OK to download**.

Clothing kit (done, in code, 0 bytes of download): six original wax-print patterns in six palettes, wrap skirts, head
wraps, football shirts (no real clubs), shirts, sapeur suits with hat and cane, head loads (eggs, fruit, bread, bundles).

### Vehicles: interiors and passengers (done in staging)
See-through glass; dashboard, steering wheel, seats with headrests; a driver always; taxis 1-3 passengers, esprits de
mort 6-11, midibuses and buses well filled; a wewa rider and often a passenger (women side-saddle).

### Landmarks (positions from OpenStreetMap)
`tools/world/landmarks.py` reads the full map file for real positions and footprints (`Docs/V20_LANDMARKS.md` when it has
run). Models in `tools/staging/LandmarkKit.cs`: Stade des Martyrs (oval bowl, colonnade, ring roof, coloured stands,
track, pitch, floodlights), Palais du Peuple (long block, pilasters, glass centre, lattice screens, podium and steps),
Centre Financier (two finned towers, red diagonal LED stripe, podium, round fountain plaza), Tour de l'Echangeur
(ribbed tower on the roundabout; height to confirm), N'djili terminal and control tower, Gare Centrale (done earlier).
Shapes are ours, from your reference photos (research only). No logos or sponsor names.

### Sound (made in code, 0 bytes of download)
`tools/staging/StreetAmbience.cs`: traffic rumble with distant horns, crowd murmur (voice-like sound on Lingala vowels,
no words), night crickets and frogs, rain on tin roofs, generators, wewa engines, and **original bar music**: every
bar plays its own rumba/sebene loop made from a seed (two guitars, bass, drums). No songs are copied. `AmbienceMixer`
blends the beds by place, time and weather.

### Conversations (drafts)
`tools/voice/street_conversations.tsv`: 12 conversations, 38 lines: greetings, market haggling, the taxi chargeur,
the bus receveur, a wewa ride, football, a sapeur, rain in the market, a phone call, a bar, a traffic argument, a mother
calling her children. **Every line is a draft written by AI and must be checked by a Kinois.** The game uses only lines
marked OK, and speaks them only with approved, licence-cleared voices (`StreetConversation.cs`, through `Voice.Say`).
Until then, people still talk with body language: the speaker gestures, the listeners turn to them, MetaHumans show the
emotion on their faces.
