# V20 public alpha: release checklist

Ticked only when a test or a recording proves it. Nothing is published without Joel's final approval.

## The 13 major steps
- [x] 1. Performance: 1% low at least 30 fps under normal conditions (26 Dec: 32–33 in two 2 km drives; 27 Dec: 30 over an 80 km drive through 8 communes, 0 falls, 0 holes). The paused V19c/V19d bus rounds move to step 3
- [x] 2. All 219 gameplay checks re-run on the V20 build, failures fixed (26 Dec: 219 of 219; the one failure, background talk blocking answers to you, was fixed)
- [x] 3. Minibus, city bus and wewa models; bus physics in heavy traffic; basic passengers (models done, my own; passengers are simple shapes behind tinted glass; 30 Dec: buses ride on two axles, on the hill route the back axle stays within 0.86 m of its lane, old way 2.02 m, and a body end is more than 30 cm off the lane in 0.02% of samples)
- [x] 4. Real buildings for Gombe; a recognizable look per commune (facade shader, Gombe tower shapes and commune looks done; the looks are my own reading of the city, not a survey)
- [x] 5. Better distant crowd; better fighting moves (MetaHuman crowd with real shapes far away, mocap fighting, faces lit against the sun, attackers in different shirts; 219 of 219 checks, film 59.7 fps. Still open: up close everyone shares two faces)
- [x] 6. Taxi pickups, minibus stops, markets built from real props (27 Dec: people wave down taxis and minibuses, which pull over, let them in and let passengers off; 28 Dec: the 1,639 market stalls in Gombe are solid; 30 Dec: outside Gombe, 145 real bus stops get shelters and 67 real markets get solid stalls, from OpenStreetMap, checked in pictures, no size added)
- [ ] 7. Licensed or consented voices (or subtitles only); street conversations; mission dialogue stays clear
- [ ] 8. The 3 story missions completable start to finish (automatic test) and fun (rated 4/5 or more)
- [x] 9. In-game feedback (bug report, suggestion, rating) and graphics choice (26 Dec: F1 and pause menu; 27 Dec: Low / Medium / High change shadows, textures, anti-aliasing, view distance, houses, cars and people; the first start picks a level for the computer, the player can change it; automatic tests pass)
- [ ] 10. Windows build, tested on at least 2 PCs (30 Dec: first Windows build made on the Mac, 0 errors, Direct3D 11, Burst compiled: 1.39 GB installed, 607 MB zip. Not yet run on a Windows PC)
- [ ] 11. Licensing audit of everything shipped (MetaHuman terms, CC-BY credits, fonts, music, voices; 1 Jan 2027: Google's API terms, section 5e, may forbid selling or distributing the generated voices, so Google or a lawyer must answer before any voice ships, see Docs/AI_VOICE_LICENSING.md)
- [ ] 12. Private test: 20–50 players, 2 weeks, then fixes
- [ ] 13. Release package: trailer, screenshots, itch.io page (EN/FR), Joel's approval

## Release gates
- [ ] No crash or freeze in 2 hours of play
- [ ] Download under 1 GB (hard limit 1.5 GB), installed under 1.5 GB
- [ ] No real brand or logo without written permission
- [ ] No non-commercial voice, model or asset in the build
- [ ] Credits list every CC-BY asset
- [ ] Known issues written on the itch.io page
- [ ] AI-made content declared where each store asks (Steam's content survey asks for pre-made AI content, sound included): AI voices and anything else made with AI tools, including the MetaHuman characters if they count
