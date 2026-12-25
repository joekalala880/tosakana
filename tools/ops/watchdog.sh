#!/bin/zsh
# TOSAKANA watchdog (run every 2 minutes by launchd: ~/Library/LaunchAgents/com.tosakana.watchdog.plist)
#  1. a stale benchmark lock (holder process gone, or no heartbeat for 15 min) is removed
#  2. a Tosakana TEST game (one writing its log into ~/Tosakana_Data/benchmarks) whose log has been silent for
#     10 minutes is closed. Games you start yourself are never touched.
D=~/Tosakana_Data; LOG=$D/watchdog.log; LOCK=$D/BENCHMARK_RUNNING; ST=$D/state
now=$(date +%s)
if [ -f $LOCK ]; then
  pid=$(grep -o 'pid=[0-9]*' $LOCK | cut -d= -f2); age=$(( now - $(stat -f %m $LOCK) ))
  if { [ -n "$pid" ] && ! kill -0 $pid 2>/dev/null; } || [ $age -gt 900 ]; then
    echo "$(date '+%F %T') removed stale lock (holder pid ${pid:-?} alive=$(kill -0 ${pid:-0} 2>/dev/null && echo yes || echo no), last heartbeat ${age}s ago): $(cat $LOCK)" >> $LOG
    rm -f $LOCK
  fi
fi
# Test games are found by the log file they write (games launched with `open --args` do not show their flags in ps):
# a Tosakana game writing to ~/Tosakana_Data/benchmarks/ is a test game. Its harness writes a heartbeat at least
# every 30 s, so a log silent for 10 minutes means it hung, busy (spinning) or idle alike.
for pid in $(pgrep -f "Tosakana\.app/Contents/MacOS/Tosakana"); do
  logf=$(lsof -p $pid 2>/dev/null | awk '{print $NF}' | grep "$D/benchmarks/.*\.log" | head -1)
  [ -z "$logf" ] && continue   # a game you started yourself: never touched
  silent=$(( now - $(stat -f %m "$logf") ))
  if [ $silent -ge 600 ]; then
    echo "$(date '+%F %T') closed hung test game pid $pid (cpu $(ps -o %cpu= -p $pid)%, log silent ${silent}s): $logf" >> $LOG
    kill $pid; sleep 5; kill -0 $pid 2>/dev/null && kill -9 $pid
  fi
done
find $ST -name 'idle_*' -mmin +60 -delete 2>/dev/null
