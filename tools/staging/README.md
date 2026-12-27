# Staging: code ready for V20, kept out of Assets until V19c's build has copied the project
(so the V19c tests measure only V19c.)
- `FeedbackPanel.cs` → `Assets/Scripts/FeedbackPanel.cs`. Hooks to add then:
  - `FeedbackPanel.Ensure()` in `GombeGame.Start` and `KinshasaWorld.Awake`;
  - a "Feedback" row in `GombeMenu`;
  - GombeMenu ignores Esc while `FeedbackPanel.Instance.IsOpen`;
  - a `-feedbackTest` probe in `WorldDriveTaker` that saves one report and checks the file.
  Compiles (checked 25 Dec 2026).

## Tile pack (V20 storage), staged 25 Dec 2026
Measured: `tools/world/pack_tiles.py` packs the 16,616 target4250 tiles from 254 MB in 16,616 files into **one 141 MB file**. All tiles came back byte for byte identical, both in Python and in the game's own runtime (Mono, `tests/PackCheck.cs`). All 16,616 parse with `WorldTile.Read`, so the map is not changed at all.
To apply after the V19c build has copied the project:
1. Copy `TilePack.cs` to `Assets/Scripts/World/`.
2. `KinshasaWorld.Awake`: if `<dir>/tiles.pak` exists, fill `tiles` from `pack.Keys`, and in `Request` read with `pack.Read(ix, iz)`. Otherwise keep the `t_*.bin` files (dev builds and tools keep working).
3. `tools/ops/make_release.sh`: put `tiles.pak` + `manifest.json` + `communes.json` + `routes.json` + `road_corrections.csv` in `World/target4250/` instead of the 16,616 files. Leave out the unused `core` region (64 MB; only used with `-tosakanaRegion core`, which nothing runs).
4. Check: the 100 km drive and heavy traffic with the pack must match V19c (FPS, 1 % low, longest frame, stuck count, navigation failures).

## Facade shader (V20 graphics): APPLIED 27 Dec 2026
Now in `Assets/Shaders/Facade.shader`; the 16 building materials in `Assets/Materials` point to it (same files, so the Gombe
scenes and the streamed world use it without a rebuild). Changes from the staged copy: glass reflects a simple sky (no
reflection probes in the streets), shallower window recesses, softer reveals. Undo: `git checkout` of those 16 `.mat` files.
Look lab note: with the lab's exponential-squared haze, both Tosakana/Building and Tosakana/Facade draw nothing (the game uses
linear fog, where both work), so judge facades with the in-game pictures: `perf_drive.sh` with `EXTRA='-archShots -shotTag x'`.

## (old notes) Facade shader, staged
`Facade.shader` (Tosakana/Facade) has the same properties as Tosakana/Building, plus `_Style`, `_FrameColor` and `_Grime`. The look lab renders it: `tools/lookdev/run.sh Street`.
To apply: `CityBuilder.Building()` and the world's wall materials use Tosakana/Facade with a style per material (houses 0/1, towers 2/3). Show before and after to Joel first.

## V20 graphics kit (staged 25 Dec 2026; apply only after V19c passes)
- `VehicleMeshes.cs` + `VehicleLooks.cs`: lofted bodies with wheel arches, glass, pillars and two-tone paint. The set: hatchback taxi, esprit de mort van, midibus, city bus, SUV, pick-up, old saloon, wewa and cargo tricycle. Apply: `VehicleFactory.Build` calls `VehicleLooks.Dress(t, look, seed, false)` in place of the `Box(...)` bodies. Keep the wheel pivots, colliders and the `Ad Slot*` objects. Then check that `CrowdBaker.BakeCar` handles multi-material parts.
- `StreetKit.cs`:
  - kerbs (red and white), median guard rail, double-arm lamp;
  - billboards on poles and rooftops, banner across the street, kiosk with parasol;
  - market stall, plastic chair, bananas on cardboard, wax-fabric stall;
  - royal palm, coconut palm, mango tree.
  Apply: a Gombe pass that places them along Boulevard du 30 Juin from the OSM centre line.
- `V20Look.cs` (Editor): switches the 16 building materials to Tosakana/Facade in place (same GUIDs), with the reference colours. Gombe and the streamed world change without a rebuild. Undo: git checkout of `Assets/Materials/*.mat`.
- Look lab: `tools/lookdev/run.sh Street | Vehicles | Boulevard` renders before and after from the same cameras.
