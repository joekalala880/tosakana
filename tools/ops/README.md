# Operations scripts (machine-side)

They run from `~/Tosakana_Data/scripts` on the development Mac. These copies are the backup in git.

| Script | What it does |
|---|---|
| `lock.sh` | the shared benchmark lock: `lock_take "<who>"` / `lock_release`, with a 60-second heartbeat |
| `watchdog.sh` + `com.tosakana.watchdog.plist` | launchd job every 2 min: removes stale locks; closes hung **test** games (`-tosakanaWorld/Film/Drive`). Log: `~/Tosakana_Data/watchdog.log` |
| `bench.sh` | runs a built game's benchmark under the lock, samples memory, recovers from hangs; results in `~/Tosakana_Data/benchmarks` |
| `render_ab*.sh`, `gombe_after.sh`, `profile_dev.sh` | the controlled performance experiments of Version 18 |
| `make_release.sh` | the combined release build: the project + the true-frame Gombe + the 4,250 km² world → `~/Tosakana_Builds/<name>` |
| `monitor.sh` | CPU, RAM, swap, GPU, thermal, disk and lock holder every 10 s → `~/Tosakana_Data/monitor.csv` |

**Install the watchdog:**
```bash
cp tools/ops/com.tosakana.watchdog.plist ~/Library/LaunchAgents/
launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/com.tosakana.watchdog.plist
```

**Remove it:**
```bash
launchctl bootout gui/$(id -u)/com.tosakana.watchdog
```
