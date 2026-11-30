# Tosakana – Kinshasa Streets

**Made by Joel Kalala** · Unity 2022.3

*"Tosakana" means "let's play" in Lingala.*

An open-city game set in a small Kinshasa. Walk the streets, take any car, and do delivery jobs across the city
before time runs out. Every job pays money.

![Title screen](Docs/1_title.jpg)

| | |
|---|---|
| ![On foot next to your taxi](Docs/2_on_foot_next_to_taxi.jpg) | ![Driving on Boulevard du 30 Juin](Docs/3_driving_boulevard_du_30_juin.jpg) |
| ![Delivery mission](Docs/5_package_picked_up.jpg) | ![Place du 30 Juin and the DRC flag](Docs/10_place_du_30_juin_flag.jpg) |
| ![Traffic at the Grand Marché](Docs/12_traffic_at_crossroads.jpg) | ![A seller carrying a basin](Docs/13_basin_seller.jpg) |
| ![Police chase with 3 wanted stars](Docs/14_police_chase.jpg) | ![BUSTED](Docs/15_busted.jpg) |
| ![Talking in Lingala in Lemba](Docs/16_talking_in_lingala.jpg) | ![Mont-Ngafula](Docs/18_bumbu_and_mont_ngafula.jpg) |
| ![A roulage officer on Boulevard du 30 Juin](Docs/19_roulage_officer.jpg) | ![They fight back](Docs/21_they_fight_back.jpg) |
| ![N'djili airport terminal](Docs/23_ndjili_terminal.jpg) | ![Flying over Kinshasa](Docs/24_flying_over_kinshasa.jpg) |
| ![The rich sapeur](Docs/25_rich_sapeur.jpg) | ![The pistol](Docs/27_pistol.jpg) |
| ![You driving, seen through the windows](Docs/28_you_driving.jpg) | ![The view from inside the car](Docs/29_view_from_inside.jpg) |
| ![The mission card](Docs/30_mission_card.jpg) | |

## Places in the city
- **Place du 30 Juin** – the square with the DRC flag (you start here)
- **Boulevard du 30 Juin** – the big street with palm trees
- **Grand Marché** – the market
- **Gombe** – the tall towers
- **Matonge** – colorful houses
- **Stade des Martyrs** – the stadium
- **Port de Ngobila** – on the Fleuve Congo

## Controls
| Key | What it does |
|---|---|
| W A S D | walk / drive |
| Mouse | look around |
| Shift | run |
| Space | jump / brake |
| E | get in or out of a car |
| H | horn |
| T | talk to someone (in Lingala) |
| Left click / R | punch (click fast for a combo: jab, cross, hook) — or shoot with the pistol |
| G | kick |
| Right click / B (hold) | block |
| X | dodge to the side |
| Q | fists / pistol |
| V | view from inside the car / from behind |
| N | next radio station (in a car) |
| O | change clothes: sapeur suit / street look / pagne |
| C | city view: all of Kinshasa from the sky, click a pin to go there |
| Tab | big map (click = waypoint, right click = remove, wheel = zoom) |
| M | show the mission card again |
| In a plane | W/S speed · A/D turn · ↑ or Space climb · ↓ or C dive |
| Esc | pause menu: save, load, settings, stats |

## Version 1 has
- Walking and running with a third-person camera
- Cars you can get into and drive (yellow-and-blue taxis too)
- Delivery missions with a timer, money, MISSION PASSED / MISSION FAILED
- A round mini-map that turns with you and shows where to go
- Area names (Gombe, Matonge, ...) at the bottom right
- Sounds: engine, horn, doors, crashes, mission music

## Version 2 adds
- **Traffic:** 18 cars (many yellow-and-blue taxis) drive on the right side of the road, turn at crossroads,
  stop for people and cars in front of them, and honk if you block the road
- **Take any car:** press E next to a traffic car, and the driver gets out and walks away
- **People:** about 45 people walk on the sidewalks. Some wear a pagne and head wrap, and some carry a basin of fruit on their head
- People cross the streets, jump out of the way of fast cars, and if you hit them they fall down and get back up

## Version 3 adds: police and wanted stars ⭐
- **Crimes give you stars (up to 5):** hitting a person with your car, taking a car while the police can see you,
  stealing a police car (+2), or ramming a police car
- **2 police cars patrol the city.** When you are wanted, they turn on red and blue lights and a siren and chase you
  through the streets. More stars bring more police cars.
- **BUSTED:** if the police catch you while you are stopped, you pay a $200 fine, lose your stars, and start again at Place du 30 Juin
- **Escape:** after the police find you, get far away from all of them. The stars blink while they search,
  then you see "YOU LOST THE POLICE"
- Police cars show as red and blue dots on the mini-map

## Version 4 adds: Kinshasa communes and Lingala 🇨🇩
- **A bigger city with 12 communes**, roughly where they really are:
  Gombe, Kintambo and Limete by the river; Lingwala, Ngiri-Ngiri, Bandal, Kalamu, Matonge in the middle;
  Bumbu, Selembao and Lemba further south; Mont-Ngafula with green land and mango trees
- Each commune has its own look (Gombe towers, Bumbu and Selembao small houses with tin roofs, bright Matonge, Limete warehouses)
- Each commune has a sign and a mission place. When you enter one: **"Bokomi malamu na LEMBA"** (Welcome to Lemba)
- **People speak Lingala** in speech bubbles, with the English under each line:
  - Press **T** near someone to talk: *"Mbote!"* → *"Mbote na yo, ndeko!"*
  - People say *"Keba!"* when a car comes, *"Moyibi!"* when you take a car, and *"Ozali liboma?"* if you hit them
  - Drivers shout *"Pesa nzela!"* and the police shout *"Kanga ye!"*
- Missions and big messages have Lingala too (*"Kende kozwa paquet na Gombe"*, *"Matondo!"*, *"Bakangi yo!"*)
- All the Lingala is in one file, `Assets/Scripts/Lingala.cs`, so it is easy to fix or add lines

## Version 5 adds: real voices and roulage 🎙️👮🏾
- **People speak out loud, no text bubbles.** Every Lingala line is spoken with Joel's own recorded voice
  (each person gets a slightly different pitch, so one voice becomes many people)
- **Voice recorder inside Unity:** Tools → Tosakana → Record Voices. 57 lines, with ● Record, ■ Stop and ▶ Listen.
  Lines not recorded yet play a soft murmur that follows the vowels of the words
- **End of a mission:** the customer thanks you and blesses you: *"Matondo mingi! Nzambe apambola yo!"*
- **Roulage officers** stand in the middle of 5 busy crossroads. They whistle, wave, and the traffic stops and goes when they say.
  They shout *"Leka! Leka!"* and *"Telema kuna!"* Hit one and you get 2 wanted stars

## Version 6 adds: fights, a bigger Kinshasa and N'djili airport 🥊
- **Punch** with left click or R. People fall, then run away (*"Bosalisa ngai!"*) or fight back (*"Yaka! Tobunda!"*)
- A **health bar**; if it runs out you are KNOCKED OUT (*"Babeti yo!"*)
- Wanted on foot: **police officers get out of their cars** and run at you (*"Maboko likolo!"*). Three punches knock one down
- The city grows east: **Matete, Masina, N'djili, Kimbanseke, Kingasani** and **Boulevard Lumumba** (17 communes, 845 buildings)
- **Aéroport International de N'djili**: runway, terminal, control tower, planes, and a plane that takes off again and again

## Version 7 adds: fly the planes ✈️
- Press **E** next to a plane at the terminal to get in
- W/S speed, A/D turn, ↑ or Space climb (when fast enough), ↓ or C dive; speed and height on the screen
- Hit a building or the ground too hard: **CRASHED** (*"Avion ekwei!"*)

## Version 8 adds: a rich man with a goal 🕴🏾🎯
- **The goal:** you start with $1,000. Earn **$25,000** to become **"Mokonzi ya Kinshasa"** (King of Kinshasa). Your progress is on the screen
- **A yellow arrow** floats over your head (or your car or plane) and points to your mission
- You are a **Kinshasa sapeur**: bright suit, white trousers, hat, sunglasses, tie, gold chain and gold watch. Your own car is a shiny black luxury car
- **Easier landing:** near the ground the plane levels out by itself, so you can land softly

## Version 9 adds: the pistol 🔫
- **Q** switches between your fists and a pistol; **left click** shoots where the + points
- People you shoot fall and don't get up; gunshots make everyone near run away
- Shooting brings wanted stars (shooting a police officer: +2)

## Version 10 adds: sit in the car, see where to go, know your mission 🚗🧭
- Cars have **see-through windows**, seats, a dashboard and a steering wheel. **You sit at the wheel** in your sapeur suit, and city drivers sit in their cars (when you take a car, its driver gets out)
- **V** = view from **inside the car**, looking out the front window
- A **direction arrow** at the top of the screen always points to your mission, with the place and the distance
- Every mission starts with a **mission card**: what to pick up (fufu, medicine, a wedding cake...), for whom, where to bring it, the pay, and how many more jobs until you are King of Kinshasa. **M** shows it again
- The mission box says **STEP 1 of 2** (pick up) and **STEP 2 of 2** (deliver); missions pay more (about 20 jobs to reach $25,000)

## Version 11 adds: day and night, the car radio, flags and new clothes 🌇📻🇨🇩
- **Day and night**: the sun moves across the sky (one day = 12 minutes). Sunset turns the sky orange; at night the windows glow, **street lamps** shine on the boulevard, and your car turns on its **headlights**. A clock shows the time
- **Car radio**: it plays when you get in a car. **N** = next station. *Tosakana FM* plays rumba (sebene guitar, bass, drums) that the game makes itself
- **Your own music**: put MP3 songs you own (for example Fally Ipupa, Koffi Olomide, JB Mpiana) in `Assets/Resources/Radio/Rumba`, `Ndombolo` or `Mix`. They become the stations *Kin Rumba FM*, *Ndombolo Radio* and *Mboka Mix*. This folder is **not** put on GitHub, because the songs belong to the artists
- **Spotify station** (Mac, with the Spotify app installed): when you pick *Spotify* with **N**, the game tells your own Spotify app to play, and pauses it when you get out of the car. The song name shows on the radio. The first time, macOS asks "Unity wants to control Spotify": click **OK**
- **DRC flags** wave in the wind at every commune, the airport, the stadium, the port and Place du 30 Juin
- **O** = change clothes: the sapeur suit, or the **street look** (Leopards jersey, jeans, white sneakers, red cap). You wear the same clothes when you sit in the car

## Version 12 adds: real bodies, real fights, kuluna and the ring 🥊
- **New bodies for everyone**: knees, elbows, shoulders, a spine and a head that move. People walk with bending knees and swinging arms
- **Real faces**: eyes, eyebrows, nose, lips, ears, hair, and a short beard for you (and some men in the street)
- **Better fighting**: click fast for a combo (**jab, cross, hook**), **G** = kick, hold **right click / B** to block, **X** to dodge. People have health now: a health bar shows who you fight. Watch for them pulling their fist back, then block or dodge!
- **Street fights**: sometimes two people near you start fighting each other and others stop to watch. Join in if you want
- **Kuluna** (street gangs) wait at a corner in Matete, Kimbanseke and Selembao (red dots on the map). Get close and all three attack you. Beat them all: **+$300** (no police stars: it's self-defense). They come back later
- **Ring ya Kin** at Place du 30 Juin (red dot on the map): walk into the ring to fight for money. 5 fighters, from Bokilo ($400) to Nkoy ya Kin ($1,500). Each win brings a stronger fighter

## Version 13 adds: steal cars, fights that grow, the big map and GPS 🗺️🚗
- **Carjacking**: press E next to a car with a driver and you pull them out. They fall on the road, shout, then run away... or run after you. Stop the car next to them and they **pull you out** and fight you
- **Fights grow**: more people hit back when you punch them, and a friend standing close may join the fight
- **Big map (Tab)**: all of Kinshasa from the sky with the names of the communes and places, and icons for you, your mission, the ring, the kuluna, the airport and the police. The game stops while it is open
- **Waypoint**: click on the big map to put a purple waypoint. It shows on the mini-map, and the arrow takes you there when you have no mission
- **GPS**: a line on the roads of the mini-map shows the way: yellow to your mission, purple to your waypoint

## Version 14 adds: a toy-city look, emoji pins, billboards and your own look 🎨📍
- **Your look**: before you enter Kinshasa you choose **man or woman**, your **skin** (6 colors), your **hair** (short, afro, braids, head wrap, bald) and your **clothes** (sapeur suit, street, pagne). "Surprise me" picks for you. Drag your character to turn them. The game remembers your look
- **Pagne**: a wax-print outfit: a long dress for a woman, a wax shirt for a man
- **Bright toy-city colors**: pale green blocks, light streets, a blue river, soft shadows
- **Emoji pins** float over every place: 🇨🇩 Place du 30 Juin, 🥊 the ring, 🧺 Grand Marché, 🏟️ Stade des Martyrs, ✈️ the airport, 🎷 Matonge, 🍲 Ngiri-Ngiri, ⛪ Selembao...
- **City view (C)**: Kinshasa from the sky. Drag to move, wheel to zoom, click a pin: a card tells you about the place, then **Go there** (on foot or in your car) or **Waypoint**
- **Billboards** around the city with ads made for the game (they change every few seconds), and **FLEUVE CONGO** written on the water

## Version 15 adds: save and load, the pause menu, settings and the respect ladder 💾
- **Esc = pause menu**: Resume, Save game, Load game, Settings, Stats, Back to the title
- **3 save slots + an autosave** (every 3 minutes and after each mission). **Continue** on the title screen loads your newest save
- **Settings**: music, effects and voice volume, mouse speed, invert mouse Y, graphics (Low / Medium / High). Remembered for next time
- **Stats**: missions passed, money earned, fights won, cars stolen, times busted, km walked and driven, time played
- **The game doesn't end at $25,000**: the respect ladder goes Mwana ya Kin → Bilenge ya Kin → Yaya ya quartier → Mokonzi ya Kinshasa → Nkolo ya Kin → Legend of Kin
- The full plan for the big open-world game is in [Docs/ROADMAP.md](Docs/ROADMAP.md)

## Version 16 adds: URP and a realistic, GTA-style look 🌆
- **Universal Render Pipeline (URP)** with a film look: ACES colors, bloom, ambient occlusion, a warm tropical white balance, long soft sun shadows
- **Real photo textures** (Poly Haven, CC0): cracked asphalt, concrete sidewalks, plaster walls, orange tile and rusty tin roofs, concrete towers, grass, red earth
- **A real sky photo** that darkens and turns gold in the evening; the brown Fleuve Congo
- **Street lights that really light the street** at night (Forward+ lighting)
- **No more floating emojis**: flat, professional map icons on the big map and the city view only
- Before the switch the whole project was backed up (git tag `backup-before-urp` + a full copy)
- Next: bought assets (roads, cars, minibus) and realistic people. See [Docs/ASSET_SHOPPING_LIST.md](Docs/ASSET_SHOPPING_LIST.md)

## Version 17 (in progress): the real Kinshasa, streamed 🗺️
- **Real streets and buildings from OpenStreetMap** (© OpenStreetMap contributors, ODbL): 9.3 × 5.1 km (47 km²) around Gombe,
  Lingwala, Barumbu, Kinshasa and Kintambo; 2,536 real roads and 31,207 buildings (14,232 real outlines + buildings along the streets)
- Raised sidewalks with curbs, lane markings, zebra crossings, palms, street lights; buildings with ledges, roof walls, water tanks, AC units, awnings
- Cars and yellow taxis on the real lanes, people on the sidewalks, street vendors (pooled near you)
- **Traffic lights** at 152 big crossroads (cars stop on red), the **Fleuve Congo** from its real banks, sloped **tin and tile roofs** on the small houses
- At eye level: 7,810 **shops** with rolling shutters and signs, 11,837 **walled yards** with metal gates, 8,041 **electric poles** with wires
- **Shop names** in French and Lingala (Alimentation Mama Nzola, Pharmacie de la Paix, Nganda chez Tonton...), 1,678 **painted wall ads** (made up for the game), the real **markets** (Grand Marché, Zigida, Somba Zigida, Kalembelembe) filled with 2,919 stalls and vendors, gas stations at their real places
- **World streaming**: 292 tiles of 400 m, each its own scene, loaded around you; distance culling (LOD)
- **Jobs in the real city**: pick up passengers and packages at 41 real places (markets, gas stations, the big avenues) and deliver them before the time runs out; a yellow light and an arrow show the way, a mini-map, the real **street name** on screen, money
- **Police in the real city**: hit someone with your car and you get wanted stars, police cars chase you on the real streets, lose them or get BUSTED; the **car radio** plays when you drive; **F5 = save, F9 = load** (autosave after each job)
- **Street fights in the real city**: punch (click / R, a jab-cross-hook combo), kick (G), block (B); people fight back, call a friend or run away; fighting gives a wanted star; knocked out = lose $100. Your look from the "Your look" screen is your character here too
- **Story, Chapter 1 "Ebandeli" (The beginning)**: meet Ya Kasongo, an old sapeur, at Place du Soldat Congolais, drive him to the Grand Marché, defend Mama Nzola from Bozi's boys, lose the police. Cutscenes with subtitles in Lingala, French and English (Space = next). Starts by itself the first time
- **Chapter 1, mission 2 "Bozi azongi" (Bozi comes back)**: meet Ya Kasongo at the Kalembelembe market, **chase Bozi's car** through the real streets, then beat Bozi (tougher than his boys) and lose the police. Story progress is saved
- **Chapter 1, mission 3 "Sape na Kin" (The sapeur's suit)**: Ya Kasongo's famous suit is stolen from the tailor Papa Mpiana at the Marché des Valeurs; chase the thief (sent by Bozi), beat him and his friends, and get Ya Kasongo to the sapeurs' contest at Place du Soldat Congolais
- **Steal any car from the traffic** (E next to it): the driver is pulled out and runs or fights; a wanted star
- Open `Assets/Scenes/Gombe.unity` (W A S D, E = car, C = view from the sky)
- The city files are generated (about 650 MB, not in git): **Tools → Tosakana → Build Gombe (V17 benchmark)** makes them (about 3 minutes)
- Plan: [Docs/V17_RECONSTRUCTION.md](Docs/V17_RECONSTRUCTION.md)

## How to open
Open the folder in Unity Hub (Unity 2022.3, URP). The game is in `Assets/Scenes/Main.unity`. Press ▶ Play.
To rebuild the city: **Tools → Tosakana → Build City**.

## Credits
Game design: Joel Kalala. Built with help from Claude (AI assistant).
Photo textures and the sky: [Poly Haven](https://polyhaven.com) (CC0, public domain), in `Assets/Textures/PolyHaven`.
