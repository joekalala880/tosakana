#!/bin/zsh
# TOSAKANA machine monitor: every 10 s -> ~/Tosakana_Data/monitor.csv
# time, total CPU % (100 = one core), top process, memory used GB, swap used MB, GPU utilization %, CPU speed limit %, free disk GB, lock holder
F=~/Tosakana_Data/monitor.csv
[ -f $F ] || echo "time,cpu_total,top_process,top_cpu,mem_used_gb,swap_mb,gpu_util,cpu_speed_limit,disk_free_gb,lock" > $F
while true; do
  t=$(date +%FT%T)
  cpu=$(ps -A -o %cpu= | awk '{s+=$1} END {printf "%d", s}')
  top=$(ps -A -o %cpu=,comm= | sort -rn | head -1 | awk '{c=$1; $1=""; n=$0; sub(/.*\//,"",n); gsub(/,/," ",n); printf "%s,%s", n, c}')
  pg=$(vm_stat | awk '/page size of/ {ps=$8} /Pages active/ {a=$3} /Pages wired/ {w=$4} /occupied by compressor/ {c=$5} END {printf "%.1f", (a+w+c)*ps/1073741824}')
  swap=$(sysctl -n vm.swapusage | awk '{gsub("M","",$6); print $6}')
  gpu=$(ioreg -r -d 1 -w 0 -c IOAccelerator 2>/dev/null | grep -o '"Device Utilization %"=[0-9]*' | head -1 | cut -d= -f2)
  lim=$(pmset -g therm 2>/dev/null | awk -F= '/CPU_Speed_Limit/ {gsub(/ /,"",$2); print $2}')
  disk=$(df -g ~ | awk 'NR==2 {print $4}')
  lock=$([ -f ~/Tosakana_Data/BENCHMARK_RUNNING ] && cut -c1-40 ~/Tosakana_Data/BENCHMARK_RUNNING | tr ',' ' ' || echo none)
  echo "$t,$cpu,$top,$pg,$swap,${gpu:-?},${lim:-100},$disk,$lock" >> $F
  sleep 10
done
