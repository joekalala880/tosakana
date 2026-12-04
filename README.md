# Tosakana: Kinshasa Streets

Tosakana means "let's play" in Lingala. It's an open-city game I'm making in Unity, set in Kinshasa, where I'm from. You walk around, take cars, do delivery jobs for money, get chased by the police, get into street fights, and people talk to you in Lingala.

It's a personal project and it's still in progress. I wanted to see my city in a game, with the real neighborhoods, the yellow-and-blue taxis, the roulage officers at the crossroads and the language people actually speak.

![Title screen](Docs/1_title.jpg)

| | |
|---|---|
| ![Driving on Boulevard du 30 Juin](Docs/3_driving_boulevard_du_30_juin.jpg) | ![Traffic at the Grand Marché](Docs/12_traffic_at_crossroads.jpg) |
| ![Police chase with wanted stars](Docs/14_police_chase.jpg) | ![Talking in Lingala in Lemba](Docs/16_talking_in_lingala.jpg) |
| ![A roulage officer directing traffic](Docs/19_roulage_officer.jpg) | ![Flying over Kinshasa](Docs/24_flying_over_kinshasa.jpg) |
| ![View from inside the car](Docs/29_view_from_inside.jpg) | ![The mission card](Docs/30_mission_card.jpg) |

More screenshots are in [`Docs/`](Docs).

## What's in the game

The main game (`Assets/Scenes/Main.unity`) is a small, hand-built Kinshasa with 17 communes like Gombe, Matonge, Lemba, Limete and N'djili:

- Walking, driving any car (press E and the driver gets out), and flying planes from N'djili airport
- Delivery missions with a timer and a mission card. You start with $1,000 and the goal is $25,000 to become "Mokonzi ya Kinshasa"
- Traffic and people on the sidewalks, roulage officers who stop and wave the traffic
- Police and wanted stars (up to 5). They chase you, and if they catch you, you're BUSTED and pay a fine
- Fights with punches, kicks, blocking and dodging, kuluna gangs, and a boxing ring with 5 fighters
- People speak Lingala out loud. I recorded all the voice lines myself (74 recordings), and the game changes the pitch so it sounds like different people. All the text is in `Assets/Scripts/Lingala.cs`
- Day and night, a car radio, a big map with GPS, save and load, and a character creator

There's also a newer scene, `Assets/Scenes/Gombe.unity`, built from real OpenStreetMap data for the area around Gombe. It has the real streets, buildings and markets, jobs, police, fights, and the first three story missions of Chapter 1. The city files for it are generated and aren't in git: run Tools > Tosakana > Build Gombe (V17 benchmark) in Unity (it takes a few minutes).

## Controls

| Key | What it does |
|---|---|
| W A S D | walk / drive |
| Mouse | look around |
| Shift | run |
| Space | jump / brake |
| E | get in or out of a car or plane |
| T | talk to someone |
| Left click / R | punch or shoot |
| G | kick |
| Right click / B | block |
| X | dodge |
| Q | switch fists / pistol |
| V | camera inside or behind the car |
| N | next radio station |
| Tab | big map |
| C | city view from the sky |
| Esc | pause menu (save, load, settings, stats) |

## How to open it

Open the folder in Unity Hub with Unity 2022.3 (it uses URP). Open `Assets/Scenes/Main.unity` and press Play.

## How I built it

I built it in versions, adding one big thing each time: first walking and driving, then traffic, police, the communes and Lingala, my voice recordings, fights, planes, day and night, save and load, and then the switch to URP with real photo textures. Most of the city, the people and the cars are made from code instead of 3D models I bought, so everything is scripts in `Assets/Scripts` and editor tools in `Assets/Editor`.

Now I'm working on "version 18": a real-scale Kinshasa streamed in tiles from map and terrain data, and realistic characters made with MetaHuman. The plan is in [`Docs/ROADMAP.md`](Docs/ROADMAP.md) and [`Docs/MASTER_PLAN.md`](Docs/MASTER_PLAN.md).

## Where it stands

I keep an honest status page in [`Docs/STATUS.md`](Docs/STATUS.md) with what's tested, what isn't, and what failed. The short version:

- The real-scale world data is done and tested, and driving 18.7 km through the streamed city center had no holes in the world. But traffic and people don't work in the streamed world yet, only inside Gombe.
- Performance isn't good enough yet. My goal is 60 FPS, and the built game measured 46 FPS on average with bad drops (1% low of 15 to 16 FPS). The Gombe scene alone has about 43,000 rendered objects, so I'm merging props to bring that down.
- The MetaHuman characters work in editor pictures but haven't been tested in the built game.

## What I learned

- How to plan a big project in small versions, so there's always something that works
- Unity scripting in C#: vehicles, AI for traffic and people, a police chase system, a fight system, saving and loading
- Working with real map data (OpenStreetMap) and turning it into a 3D city, and why you have to stream a big world in tiles instead of loading it all
- Measuring performance properly (average FPS, 1% lows, CPU vs GPU time) instead of guessing
- Keeping track of licenses for every outside file I use

## Credits

- Game idea, design and the Lingala voice recordings: me, Joel Kalala
- I built this with a lot of help from Claude Code, an AI coding assistant made by Anthropic. Every commit in this repo is co-authored with it.
- Photo textures and the sky: [Poly Haven](https://polyhaven.com) (CC0)
- Map data: © OpenStreetMap contributors (ODbL)
- Terrain and land cover for the real-scale world: Copernicus DEM GLO-30 and ESA WorldCover. Full credit lines are in [`Docs/LICENSES.md`](Docs/LICENSES.md)
- MetaHuman characters and clothing: Epic Games (MetaHuman and Fab licenses). These files are not in git
