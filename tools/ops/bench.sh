#!/bin/zsh
# usage: [APP=<.app>] [NOQUIET=1] bench.sh <label> <game args...>
# Runs a built game's benchmark under the shared lock (with heartbeat), samples its memory, recovers from hangs.
# Without NOQUIET it first waits (up to 30 min) for a quiet Mac; NOQUIET=1 waits only 30 s (for A/B runs compared with each other).
L=~/Tosakana_Data
source $L/scripts/lock.sh
label=$1; shift
APP=${APP:-$L/WorldBuild/Tosakana.app}
defaults write com.Joel-Kalala.Tosakana NSAppSleepDisabled -bool YES
lock_take "world benchmark $label (session d39f4379)"
trap 'lock_release' EXIT
if [ -z "$NOQUIET" ]; then
  quiet=0; for i in $(seq 1 900); do c=$(ps -A -o %cpu= | awk '{s+=$1} END {printf "%d", s}'); if [ $c -lt 40 ]; then quiet=$((quiet+1)); else quiet=0; fi; [ $quiet -ge 15 ] && break; sleep 2; done
else sleep 30; fi
echo "$label: background CPU before start $(ps -A -o %cpu= | awk '{s+=$1} END {printf "%d", s}')%"
: > $L/benchmarks/rss_$label.txt
for attempt in 1 2; do
  open -n -a $APP --args -tosakanaWorld -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -benchLabel $label -logFile $L/benchmarks/player_$label.log "$@"
  sleep 5; idle=0; hung=0
  while true; do
    PID=$(pgrep -f "$APP/Contents/MacOS/" | head -1); [ -z "$PID" ] && break
    ps -o rss= -p $PID >> $L/benchmarks/rss_$label.txt
    c=$(ps -o %cpu= -p $PID | cut -d. -f1); [ "${c:-0}" -lt 2 ] && idle=$((idle+2)) || idle=0
    age=$(( $(date +%s) - $(stat -f %m $L/benchmarks/player_$label.log 2>/dev/null || date +%s) ))
    if [ $idle -ge 60 ] || [ $age -ge 180 ]; then echo "$label: HUNG (cpu idle ${idle}s, log silent ${age}s) - closed, attempt $attempt"; kill $PID; sleep 3; kill -9 $PID 2>/dev/null; hung=1; break; fi
    sleep 2
  done
  [ $hung -eq 0 ] && break
done
sort -n $L/benchmarks/rss_$label.txt | tail -1 | awk -v l=$label '{printf "%s: peak process memory %.0f MB\n", l, $1/1024}'
grep "TOSAKANA-WORLD-BENCH" $L/benchmarks/player_$label.log | grep -v heartbeat | sed 's/TOSAKANA-WORLD-BENCH //'
