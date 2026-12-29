# TOSAKANA: Kinshasa Streets

"Tosakana" means "let's play" in Lingala. It's an open-world game set in Kinshasa that I've been building in Unity since November 2026. I'm a software engineering student and I make games on my own time, and this is my biggest project so far.

I'm from the DR Congo, and I wanted a game that feels like the city: the yellow taxis, the wewa motorcycles, the roulage officers in the middle of the crossroads, the sapeurs, the markets, and Lingala everywhere. Open-world games like GTA IV and V showed me what a living city in a game can be. TOSAKANA takes that idea and builds it around Kinshasa, with its own story, people and streets.

![Driving through Ngaliema, 5 seconds of unedited gameplay](Docs/screenshots/v20/drive_clip.gif)

| | |
|---|---|
| ![Taxi passing in Gombe](Docs/screenshots/v20/taxi.jpg) | ![A chase through the market](Docs/screenshots/v20/market_chase.jpg) |
| ![Gombe at night](Docs/screenshots/v20/night.jpg) | ![A story cutscene](Docs/screenshots/v20/cutscene.jpg) |

## What works now

The map is the real province of Kinshasa at full scale: 4,253 km² in 16,616 tiles of 512 m, with all 24 communes, 11,714 km of roads, 3,514 street names and 625,664 buildings. Python tools in `tools/world` build it from OpenStreetMap, Copernicus terrain and ESA land cover data. The game streams the tiles on worker threads while you drive, and moves the world origin so positions stay precise far from the center.

Gombe is built in more detail, with three story missions, delivery jobs, police chases, street fights, stealing cars, money, and save and load. Outside Gombe, the communes have houses on their real outlines, cars on every street and people on the sidewalks. Each commune has its own look, toned after street photos: painted shop fronts and faded pastel walls in Matonge and Bandal, pale villas in Ngaliema, grey warehouses in Limete, and ochre and bare block walls under rusty tin roofs in the eastern communes. Traffic waits at crossroads, drivers give way to the right, honk in jams, pull aside to let others pass and take another street when one is blocked, and wewas slip through the gaps. People at the roadside wave down taxis and minibuses, which pull over to pick them up. The main characters are MetaHumans with motion-captured walking and running. People speak Lingala out loud, with subtitles in Lingala, French and English. I recorded all 74 voice lines myself for now.

Each build is checked automatically: 219 gameplay checks (menus, driving, collisions, missions, money, save and load), a test that plays all three missions start to finish, and drive tests that log speed, traffic and any problem on real roads.

## What's not done yet

This is pre-alpha. On my MacBook Air (M5) the game runs at 54 to 58 FPS on average; my target is 60. The settings have Low, Medium and High graphics, and the game picks one for your computer the first time it starts. Minibuses, city buses and wewas use my own simple models for now, cars have no interiors, the tall buildings in Gombe have balconies, shop canopies and roof clutter but no interiors, and people far away are simple shapes. There's no Windows build yet and no licensed voice actors. The honest, detailed status is in [`Docs/STATUS.md`](Docs/STATUS.md), and the plan for the first public alpha is in [`Docs/RELEASE_CHECKLIST.md`](Docs/RELEASE_CHECKLIST.md) and [`Docs/ROADMAP.md`](Docs/ROADMAP.md).

## Playing it

There's no public download yet. The first free alpha is planned for itch.io (Windows and macOS) in early 2027. The source opens in Unity 2022.3.62f2 with URP, but the world tiles and some licensed models are not in this repository because of their size and licenses, so a fresh clone won't run the full game.

Controls: WASD to walk, hold Shift to jog, press Shift twice and hold to sprint (Z = always jog), the mouse to look, E to get in or out of a car, T to talk, left click to punch, Tab for the map, Esc for the menu, F1 to send a bug report or a suggestion.

## Credits

Game idea, direction, Lingala and the voice recordings: me. The code is written with Claude Code (Anthropic), and the commits say so. Map data © OpenStreetMap contributors (ODbL). Terrain: Copernicus DEM GLO-30. Land cover: ESA WorldCover. Textures: Poly Haven (CC0). MetaHumans: Epic Games, under their license. The full list is in [`Docs/LICENSES.md`](Docs/LICENSES.md).
