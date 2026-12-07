# TOSAKANA — Advertising and sponsorship plan

*Version 1.0 · 7 December 2026 · part of the roadmap (milestone **M2.5**, see `ROADMAP.md`)*

## Why
TOSAKANA shows Kinshasa as it really looks, and Kinshasa's streets are full of telecom, bank, beer and fuel brands. Real brands make the city authentic, and brands paying to be there can fund the studio. A game sponsor gets something a roadside billboard cannot give: **measured attention** (how long players look at an ad, where and how often), a young and connected audience in Congo and the diaspora, and an association with Congolese creativity.

## Rules (non-negotiable)
1. **No real brand appears without a written license from its owner.** Until then, every ad, vehicle, shop and screen uses **original placeholder brands** made up for the game. No real names, logos, colors arranged to look like them, or slogans.
2. In-game advertising is disclosed in the credits and store page ("contains in-game advertising").
3. **Alcohol and gambling advertising** affect age ratings (ESRB / PEGI / IARC) and store rules. A beer sponsor (for example a brewery) is accepted only with a rating plan, and never targets minors.
4. No personal data is collected for advertising. Impressions are counted in the game and reported only as totals.

## What can be sponsored (the ad inventory)

| Placement | In the game | Data source / where |
|---|---|---|
| Roadside billboards (static and digital) | big boards on boulevards and at roundabouts, changing creatives | slots at major-road junctions from OpenStreetMap; the 8 Version 14 digital billboards already exist |
| Digital screens (LED walls) | big screens on landmark squares, animated | hand-placed at landmarks (Place Victoire, Boulevard du 30 Juin...) |
| **Sponsored vehicles** | taxis, taxi-buses, buses and delivery motos wrapped in a brand | traffic system (M4); a share of vehicles carry a campaign's wrap |
| Fuel stations | branded canopy, pumps, shop; you refuel your car | OSM: 99+ fuel stations in the urban core already in the world data |
| **Banks and ATMs** | branded branches; ATMs to deposit or withdraw your in-game money | OSM: banks in the data; the economy (M5) uses them |
| Telecom shops and kiosks | buy phone credit for the in-game phone, "cabine" kiosks on corners | OSM shops + the phone (M5) |
| Bars, ngandas, restaurants | brand on signs, fridges and umbrellas | OSM places + interiors (M5) |
| Radio | sponsored ad breaks on Tosakana FM | the existing car radio |
| Sports | stadium boards, a sponsored football night event | city events (M4) |
| Story missions | a brand as a mission partner (a delivery for a telecom shop, for example) | story (M5), only with a written agreement |

## How it works in the game (the system)
- **Ad slot:** any surface or object that can show a brand: a billboard face, a screen, a vehicle wrap, a shop sign, a pump. Each slot has a type, size and position.
- **Campaign:** a folder of creatives plus a small description file (brand, which slot types, dates, how often).
  - Swapping a campaign changes every slot in the city at once, with no new game build: `StreamingAssets/Ads/<campaign>/`.
- **Placeholder campaigns:** a set of original made-up brands (below) fills every slot until real sponsors sign.
- **Impression measurement**, per slot and per campaign:
  - seconds in view
  - share of the screen it covered
  - distance
  - day or night

  Players can switch this off in the settings. A sponsor report is a short table of these totals: what a sponsor pays for.

## The sponsor demonstration (for Vodacom, Orange, Airtel, Africell, Rawbank, Bralima and others)
A 5–7 minute "Sponsor Showcase" that a company can watch (as a video) or play (as a build):
1. A drive down Boulevard du 30 Juin and through Matonge with the company's **mock-up creatives** on billboards, screens, taxis and shops.
2. Interactive moments:
   - **telecom:** buy credit, call a story character
   - **bank:** ATM, deposit mission earnings
   - **brewery:** a nganda scene, rating-safe
   - **fuel:** refuel, a station mission
3. The **impression report** from that drive, shown as numbers.
4. Packages and prices (to be validated in conversations, not promised):
   - **Founding partner:** exclusivity in one category, many placements, credits, launch event
   - **Partner:** placements in one category
   - **Supporter:** some billboards and a radio spot

**Important:** the mock-ups of a real company's brand are made **only for a private presentation to that company**, never published, and only after you decide to approach them. Ideally the company provides its brand guidelines. The public game and trailers keep using the placeholder brands until a contract is signed.

## Original placeholder brands (made up for the game)
Each one has a name, colors and a Lingala / French slogan. None imitates a real company.

| Category | Placeholder brand | Slogan |
|---|---|---|
| Telecom | **Kin Mobile** (exists already), **Bolingo Net** | "Allo? Bolingo!" |
| Telecom | **Sango Telecom** | "Sango ya sika na téléphone na yo" |
| Bank | **Banque ya Kin** | "Mbongo na yo, kimya na yo" |
| Bank | **Lisanga Bank** | "Ensemble, on avance" |
| Beer / drinks | **Mbote Ya Sika** (soft drink), **Bière Malebo** | "Mbote!" |
| Fuel | **Fleuve Énergie** | "Kende malamu" |
| Fashion | **Sape na Kin** (exists) | "Be the best dressed" |
| Food | **Mama Ntemba** (exists) | "Pondu, fufu na mbisi" |
| Radio | **Tosakana FM 243** (exists) | "Rumba na ndombolo 24/24" |

## The 100 billboard designs
**Plan:** if you have 100 designs, they go in `StreamingAssets/Ads/placeholder/` as a campaign. If not, the game makes 100 original designs from the placeholder brands above, by code: brand, slogan in Lingala / French, colors, simple shapes and photos we own. You review them, and the best become hand-made art later.

## Cost
- **$0** to build the system and placeholders.
- A designer for polished creatives: later, optional, within the budget.
- Legal review of the first sponsorship contract: when a sponsor is serious.

## Milestone M2.5 — sponsor-ready slice (after M2)

**Acceptance**
1. At least 150 ad slots in the playable area (billboards, screens, 20 % of taxis and buses, every fuel station and bank in the slice).
2. Campaign swapping works without rebuilding the game.
3. An impression report is produced from a drive.
4. A sponsor showcase video plus a build.
5. 100 placeholder designs reviewed by you.
6. 0 real brands in public builds.
