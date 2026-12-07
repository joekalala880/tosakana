#!/bin/zsh
# TOSAKANA watchdog (run every 2 minutes by launchd: ~/Library/LaunchAgents/com.tosakana.watchdog.plist)
#  1. a stale benchmark lock (holder process gone, or no heartbeat for 15 min) is removed
#  2. a Tosakana TEST game (started with -tosakanaWorld / -tosakanaFilm / -tosakanaDrive) that used < 1 % CPU and
#     wrote nothing to its log for 10 minutes is closed. Games you start yourself (no test flag) are never touched.
D=~/Tosakana_Data; LOG=$D/watchdog.log; LOCK=$D/BENCHMARK_RUNNING; ST=$D/state
now=$(date +%s)
if [ -f $LOCK ]; then
  pid=$(grep -o 'pid=[0-9]*' $LOCK | cut -d= -f2); age=$(( now - $(stat -f %m $LOCK) ))
  if { [ -n "$pid" ] && ! kill -0 $pid 2>/dev/null; } || [ $age -gt 900 ]; then
    echo "$(date '+%F %T') removed stale lock (holder pid ${pid:-?} alive=$(kill -0 ${pid:-0} 2>/dev/null && echo yes || echo no), last heartbeat ${age}s ago): $(cat $LOCK)" >> $LOG
    rm -f $LOCK
  fi
fi
ps -Ao pid=,%cpu=,args= | grep -E "Tosakana\.app/Contents/MacOS/.* -tosakana(World|Film|Drive)" | grep -v grep | while read pid cpu args; do
  logf=$(echo "$args" | grep -o -- '-logFile [^ ]*' | cut -d' ' -f2)
  silent=0; [ -n "$logf" ] && [ -f "$logf" ] && silent=$(( now - $(stat -f %m "$logf") ))
  f=$ST/idle_$pid
  if [ "${cpu%.*}" -lt 1 ] && [ $silent -gt 120 ]; then echo $(( $(cat $f 2>/dev/null || echo 0) + 1 )) > $f; else echo 0 > $f; fi
  if [ $(cat $f) -ge 5 ] && [ $silent -ge 600 ]; then
    echo "$(date '+%F %T') closed hung test game pid $pid (cpu ${cpu}%, log silent ${silent}s): ${args:0:160}" >> $LOG
    kill $pid; sleep 5; kill -0 $pid 2>/dev/null && kill -9 $pid; rm -f $f
  fi
done
find $ST -name 'idle_*' -mmin +60 -delete 2>/dev/null
