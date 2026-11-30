# TOSAKANA: Kinshasa Streets: the road to a full open-world game

The goal: Kinshasa's own GTA-style open-world game, with its own story, culture, characters and identity.
GTA IV and GTA V are the references for **quality, scale, freedom and depth**. Nothing is copied from them: no assets, no map, no characters, no story.

## Where we are (Version 14)

| Area | What works now |
|---|---|
| World | 13 × 6 blocks, 17 communes, the river, Boulevard du 30 Juin / Lumumba, N'djili airport, ~850 buildings |
| People | 110 pedestrians with faces and bodies, kuluna gangs, roulage officers, police on foot |
| Driving | your car, 36 traffic cars, carjacking, the car radio (Tosakana FM, your own songs, Spotify on Mac) |
| Flying | 3 planes you can fly at N'djili |
| Combat | jab/cross/hook, kick, block, dodge, pistol, street fights, the ring with 5 fighters |
| Police | wanted stars, police cars and officers, BUSTED |
| Missions | delivery missions with a timer (endless, random) |
| Look | day and night, flags, emoji pins, billboards, the toy-city colors, the "Your look" screen |
| Maps | mini-map, big map (Tab) with a waypoint, GPS line, the city view (C) |
| Voice | your own Lingala recordings, one voice at a time |
| Quality | 200+ automatic checks run on every version |

## Honest scope

- **20–30 hours of gameplay, 50 main missions and 100 side activities** is the work of a full studio team over years. We will get there **in phases**. After each phase the game is playable, tested and pushed.
- **I can build in code:** every system (save, phone, missions, story, shops, weather, traffic lights...) and a lot of content (missions, dialogue, buildings made from shapes, textures made in code).
- **I can't make on my own:** GTA-level realistic 3D models (people, cars, buildings), motion-captured animations, licensed music, or voice actors. Those need outside assets or people (see "What you need to provide" at the end).

## The phases

### Phase 1: Foundations (Version 15) ← starting now
- **Save and load:** 3 save slots plus an autosave. Saves your money, look, position, what you own, missions done, the time of day and stats
- **Pause menu (Esc):** Resume, Save, Load, Settings, Back to the title
- **Settings:** graphics quality, music, effects and voice volume, mouse sensitivity, invert mouse Y. Remembered for next time
- **The game doesn't end at $25,000.** "Mokonzi ya Kinshasa" becomes one rank in a **respect ladder** (Mwana ya Kin → Bilenge → Yaya → Mokonzi → Nkolo ya Kin), and there's always a next goal
- **Stats screen:** missions done, money earned, fights won, cars stolen, distance driven, time played

### Phase 2: Story mode, chapter 1 (Version 16)
- A **story system**: chapters, missions with steps (go to, talk, drive, follow, fight, escape the police, deliver), checkpoints, retry
- A **cutscene system**: camera shots, characters who walk and talk, subtitles in **Lingala + French + English**, skip with Space
- **Original characters:** the hero (your look), a family member, a mentor sapeur, a rival from another commune, a corrupt boss, a nightclub owner
- **Chapter 1: 5 main missions**, plus a mission list with progress

### Phase 3: The smartphone and the economy (Version 17)
- **Phone (↑ key):** contacts (call characters to start missions), map, missions, bank, settings, camera
- **Buy property:** apartments and houses (they become save points and spawn points), garages, cars
- **Businesses:** a nganda (bar), a car wash, a wax-cloth shop, a nightclub. They earn money every game day
- **Inventory:** weapons, food (health), phone credit, clothes

### Phase 4: Activities (Version 18)
- **Taxi jobs** (the yellow taxi, fares across Kin), **street races** with checkpoints, **boxing tournaments** (bigger than the ring), **airport missions** (cargo flights, landing challenges), food and parcel deliveries
- Side missions from people in the street (the "!" strangers), collectibles
- The target is to reach **100 side activities** over phases 4–9

### Phase 5: A bigger, more real Kinshasa (Versions 19–20)
- **A bigger map:** the hills of Ngaliema and Mont-Ngafula, a **highway** to the east, a **bridge**, the river port, the outskirts
- **Landmarks with our own names:** a tower like the Échangeur de Limete, the people's palace, the cathedral, the central market, the train station, the stadium, the big hotels
- **Places you can enter:** a nganda bar, a restaurant, a clinic, the police station, a gas station, a nightclub, your apartment
- **Traffic lights** that cars obey, **taxi-buses** and buses with stops, motorbike taxis

### Phase 6: Weather and a better look (Version 21)
- **Rain, thunderstorms, fog, wet shiny roads**, puddles, a dynamic sky
- Better light: post-processing (bloom, color grading, ambient occlusion). **This needs a Unity package** (see below)
- Cinematic cameras: slow-motion kill cam, a cinematic car camera, smoother third-person camera

### Phase 7: More realism (Version 22)
- **Cars:** suspension with wheel colliders, damage (dents, broken lights, smoke, fire), fuel and repair at the garage
- **People with daily routines:** home → work → market → nganda → home. Shops open and close
- **Smarter police:** patrols, roadblocks, a helicopter at 4–5 stars, losing them by hiding
- **City events:** a wedding procession, a football match night, a market fire, a protest, a funeral with a fanfare

### Phase 8: Realistic art (needs outside assets, see below)
- Swap the shape-built people, cars and buildings for **real 3D models**, keeping all the game systems

### Phase 9: Story chapters 2–10 and polish (Versions 23+)
- **9 more chapters × 5 missions = 50 main missions**, side stories with friends and rivals, the ending, and a free-roam game after the story
- Loading screens, controller support, menus, achievements, a Mac/Windows build

## What you need to provide (I'll ask each time)

| Need | Why | Options |
|---|---|---|
| **Unity packages** (free, from Unity) | post-processing / URP for GTA-like light, the new Input System for controllers | I add them to `Packages/manifest.json` **after you say yes** |
| **Realistic 3D people + animations** | GTA-quality characters | **Mixamo** (free, needs your Adobe account; you download), or Unity Asset Store packs (you buy/download) |
| **Realistic cars** | GTA-quality vehicles | Asset Store vehicle packs (free or paid). You download, I set them up |
| **Kinshasa buildings** | real Kinshasa architecture doesn't exist as ready-made models | made in **Blender** (by you or a 3D artist), or modular city kits adapted to Kin |
| **Music** | rumba and ndombolo on the radio | your own songs, Congolese artists who give you permission, or royalty-free music. Never copied songs |
| **Voices** | Lingala/French dialogue for the story | you and your friends, with **Tools → Tosakana → Record Voices** |
| **Manual Unity steps** | importing asset packs, some project settings | I'll tell you exactly what to click when it's needed |
