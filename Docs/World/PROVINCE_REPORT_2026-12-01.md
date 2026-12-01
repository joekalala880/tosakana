# Kinshasa province: data report, 1 Dec 2026

Made by `tools/world/province_report.py` from OpenStreetMap (Geofabrik DR Congo extract, 1 Dec 2026), Copernicus DEM GLO-30 and ESA WorldCover 2021. Machine-readable version: `province_report_2026-12-01.json`. © OpenStreetMap contributors (ODbL).

## Whole province

| | |
|---|---|
| Communes found in OSM | 24 of 24 |
| Province area (OSM boundary, UTM 33S) | 10,736.0 km² (official figure 9,965 km²) |
| Sum of the 24 communes | 10,663.0 km² |
| Built-up land (WorldCover) | 293.8 km² |
| Roads and paths | 15,072.7 km |
| Drivable roads (incl. tracks) | 14,658.0 km |
| Unique street names | 3,771 |
| Buildings in OSM | 670,093 |
| Places | 73 markets, 1,185 schools, 1,325 hospitals/clinics/doctors, 1,461 churches, 32 other places of worship, 78 universities/colleges, 2,921 shops/offices/businesses |

## By commune

| Commune | km² | built km² | drivable road km | named % | street names | OSM buildings | buildings per built km² | elevation min / median / max (m) |
|---|---:|---:|---:|---:|---:|---:|---:|---|
| Bandalungwa | 7.2 | 6.3 | 145.0 | 34.9 | 123 | 2,034 | 323 | 276 / 290 / 308 |
| Barumbu | 4.5 | 3.7 | 74.4 | 60.6 | 62 | 1,285 | 347 | 266 / 279 / 289 |
| Bumbu | 4.4 | 4.3 | 96.3 | 73.9 | 57 | 1,722 | 400 | 295 / 311 / 353 |
| Gombe | 12.3 | 9.7 | 178.3 | 59.2 | 142 | 4,086 | 421 | 260 / 282 / 315 |
| Kalamu | 6.0 | 5.4 | 146.0 | 64.0 | 235 | 2,510 | 465 | 276 / 290 / 301 |
| Kasa-Vubu | 3.8 | 3.4 | 75.8 | 76.5 | 74 | 775 | 228 | 279 / 291 / 300 |
| Kimbanseke | 77.6 | 23.2 | 1,327.8 | 20.2 | 356 | 105,739 | 4,558 | 276 / 334 / 466 |
| Kinshasa | 3.1 | 2.9 | 74.3 | 87.8 | 60 | 2,016 | 695 | 266 / 281 / 304 |
| Kintambo | 4.0 | 3.5 | 73.8 | 64.1 | 89 | 2,084 | 595 | 271 / 293 / 320 |
| Kisenso | 15.8 | 8.1 | 303.3 | 78.0 | 476 | 41,969 | 5,181 | 274 / 329 / 430 |
| Lemba | 13.7 | 9.0 | 235.3 | 55.0 | 313 | 24,793 | 2,755 | 286 / 347 / 504 |
| Limete | 28.8 | 19.2 | 392.2 | 51.0 | 408 | 39,519 | 2,058 | 263 / 282 / 305 |
| Lingwala | 2.8 | 2.6 | 62.4 | 67.4 | 52 | 1,107 | 426 | 275 / 283 / 304 |
| Makala | 5.2 | 4.5 | 113.6 | 51.0 | 89 | 3,605 | 801 | 293 / 308 / 413 |
| Maluku | 8,639.5 | 11.2 | 3,919.2 | 0.0 | 4 | 54,905 | 4,902 | 268 / 651 / 796 |
| Masina | 38.8 | 12.1 | 326.1 | 60.3 | 428 | 52,077 | 4,304 | 264 / 273 / 308 |
| Matete | 4.8 | 4.2 | 97.9 | 42.0 | 63 | 17,881 | 4,257 | 274 / 295 / 308 |
| Mont Ngafula | 477.6 | 45.2 | 2,376.4 | 12.2 | 450 | 130,569 | 2,889 | 236 / 363 / 646 |
| N'djili | 9.3 | 7.6 | 212.0 | 57.5 | 298 | 27,180 | 3,576 | 274 / 300 / 314 |
| Ngaba | 2.9 | 2.9 | 65.1 | 65.0 | 50 | 7,653 | 2,639 | 290 / 300 / 328 |
| Ngaliema | 67.1 | 42.0 | 985.2 | 26.0 | 370 | 35,102 | 836 | 218 / 341 / 550 |
| Ngiri-Ngiri | 3.0 | 2.9 | 61.7 | 92.9 | 45 | 7,848 | 2,706 | 290 / 298 / 306 |
| Nsele | 1,211.3 | 45.9 | 2,984.9 | 2.9 | 97 | 50,257 | 1,095 | 265 / 360 / 729 |
| Selembao | 19.5 | 14.0 | 331.0 | 24.1 | 150 | 53,377 | 3,813 | 293 / 368 / 517 |

## What this tells us (missing or weak data)

1. **Buildings in the old city are badly under-mapped.**
   - Dense neighborhoods have only **228–465 buildings per km² of built-up land** in OSM:
     - Kasa-Vubu 228
     - Bandalungwa 323
     - Barumbu 347
     - Bumbu 400
     - Lingwala 426
     - Kalamu 465
   - Kinshasa (695) and Kintambo (595) are not much better.
   - Well-mapped communes have **2,600–5,200**: Kisenso, Kimbanseke, Masina, Matete, N'djili, Ngaba, Ngiri-Ngiri.
   - Gombe (421) is partly natural: its downtown has big buildings.
   - **Fix:** open building datasets (Google Open Buildings / Microsoft, license check first), generated parcels flagged as generated, and mapping given back to OSM.
2. **Street names are missing in the outskirts.** Share of drivable road km with a name:
   - Maluku 0 % (4 names in 8,640 km²)
   - Nsele 2.9 %
   - Mont Ngafula 12 %
   - Kimbanseke 20 %
   - Selembao 24 %
   - Ngaliema 26 %
   - Bandalungwa 35 %

   The central communes have 51–93 %.
3. **Places are under-mapped.** Only 73 markets are in OSM for the whole province, while Kinshasa has many more neighborhood markets. Schools, churches and clinics are also certainly incomplete. **Fix:** a list of key landmarks for the demo, checked by hand and by the cultural review group.
4. **The area is bigger than the official figure.** The OSM boundary measures 10,736 km² against the official 9,965 km² (+7.7 %). Part of it is river: Nsele is 14 % water on WorldCover, because the boundary runs into the Congo River and Pool Malebo. The rest is boundary drawing differences. We use the OSM boundary for the map and report both figures.
5. **Rural Maluku is mostly grass and savanna** (74 % grass, 11 % trees). Its 3,919 km of "drivable" roads are mostly tracks (1,512 km). The real terrain rises to **796 m** on the Batéké plateau, while the river front is at about 220–265 m.
6. **Elevation is a surface model.** Copernicus measures the tops of roofs and trees, so the city ground must be flattened under roads and buildings (master plan §4.2).

## What the 4,250 km² target means

All 23 communes other than Maluku add up to **2,023 km²**. Reaching 4,250 km² means those plus about **2,230 km² of western Maluku** next to N'sele: the Batéké plateau edge, villages and farmland. The full province then adds the rest of Maluku.
