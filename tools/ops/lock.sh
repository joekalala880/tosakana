#!/bin/zsh
# TOSAKANA benchmark lock, shared by every session.  source this file, then:
#   lock_take "<who>"     waits for the lock, takes it, starts a heartbeat (touch every 60 s) tied to this shell
#   lock_release          stops the heartbeat and removes the lock (only if it is ours)
# The lock file holds: holder=<who> pid=<shell pid> since=<epoch>. The watchdog removes it if that pid is gone
# or the heartbeat stopped for 15 minutes.
LOCK=~/Tosakana_Data/BENCHMARK_RUNNING
lock_take() {
  while [ -f $LOCK ] && ! grep -q "pid=$$ " $LOCK; do sleep 15; done
  echo "holder=$1 pid=$$ since=$(date +%s) ($(date))" > $LOCK
  ( while [ -f $LOCK ] && grep -q "pid=$$ " $LOCK; do touch $LOCK; sleep 60; done ) &
  LOCK_BEAT=$!
}
lock_release() {
  [ -n "$LOCK_BEAT" ] && kill $LOCK_BEAT 2>/dev/null
  [ -f $LOCK ] && grep -q "pid=$$ " $LOCK && rm -f $LOCK
}
