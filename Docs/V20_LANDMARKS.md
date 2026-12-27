# V20 landmarks: real positions from OpenStreetMap

Made by `tools/world/landmarks.py` from `congo-democratic-republic-latest.osm.pbf` (read only, 76 s, 25 Dec 2026).
Full data with outlines: `~/Tosakana_Data/work/landmarks/landmarks.json` (99 features, 23 of 25 landmarks found).
`x, z` are game metres (the same projection as the world tiles). Models: `tools/staging/LandmarkKit.cs` and `StreetKit.StationFront`.

| Landmark | OSM feature | Footprint (m) | Game x, z | Model | To check |
|---|---|---|---|---|---|
| Gare Centrale | way/57358777 "Gare de l'Est" (Q3098110) | 113 x 89 | 1412, 428 | done (StationFront) | - |
| Stade des Martyrs | way/4402561 (Q2165655) | 227 x 294 | 483, -2839 | done (Stadium) | roof height |
| Palais du Peuple | relation/7335461 (Q3361176) | 210 x 139 | -323, -3040 | done (PalaisDuPeuple, 200 m wide) | - |
| Centre Financier | way/1225422631 | 155 x 179 (site) | see json | done (FinanceTowers) | tower heights (110 / 96 m are estimates) |
| Echangeur de Limete (tower) | way/57890331 "Place Echangeur", man_made=tower, 16 levels (Q63483561) | 180 x 181 (site) | 4381, -7728 | done (EchangeurTower) | real height: about 210 m is often quoted, OSM gives only 16 levels |
| N'djili airport | way/784957020 aerodrome (Q645492) | 4383 x 2995 (whole airport) | 15894, -9225 | terminal + control tower done | terminal footprint inside the airport |
| Palais de la Nation | way/29200135 (Q2878705) | 214 x 61 | -2868, 237 | to do | |
| Banque Centrale du Congo | relation/10927687 (Q2882989) | 210 x 78 | -2704, -65 | to do | |
| Cathedrale Notre-Dame du Congo | way/4714383 (Q24030906) | 66 x 35 | -1274, -2138 | to do | |
| Tour RTNC | way/4714517 | 34 x 35 | see json | to do | height |
| Hotel de Ville | way/361351442, 3 levels | 70 x 65 | 277, -199 | to do | |
| Grand Marche (Marche Central) | way/467008508 | 309 x 242 | see json | market kit | |
| Marche de la Liberte | way/4693467 | 324 x 240 | see json | market kit | |
| Mausolee L.-D. Kabila | way/204490038 | 180 x 132 | see json | to do | respectful treatment |
| Stade Tata Raphael | way/4650276 | 158 x 220 | see json | Stadium (smaller) | |
| Universite de Kinshasa | way/783572547 | 1067 x 1572 (campus) | 460, -12848 | to do | |
| Boulevard Triomphal | several ways | - | see json | street kit | |
| Rond-point Ngaba | way/466981973 | 309 x 341 | see json | to do | |
| Ponts (Matete, N'djili, Kinkole...) | several | - | see json | bridges | |
| Plage Ngobila, Kintambo Magasin | nodes | - | see json | to do | |
| Rond-point Victoire, Cite de l'OUA | **not found by name** | | | | find under other names |

Rules: models sit on these footprints and turn to their main direction; no logos, sponsor names or copied photos;
our own simplified shapes from the reference photos (research only). The Sozacom building is still waiting for a Kinois to confirm which one it is.
