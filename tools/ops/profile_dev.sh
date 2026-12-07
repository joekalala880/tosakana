#!/bin/zsh
D=~/Tosakana_Data; W=$D/TosakanaWorld; U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
while [ -f $D/BENCHMARK_RUNNING ] && ! grep -q d39f4379 $D/BENCHMARK_RUNNING; do sleep 15; done
echo "dev build (session d39f4379) $(date)" > $D/BENCHMARK_RUNNING
TOSAKANA_DEV=1 TOSAKANA_BUILD=$D/builds/Dev/Tosakana.app "$U" -batchmode -quit -projectPath $W -executeMethod TosakanaBuild.BuildMac -logFile $D/builds/build_Dev.log
grep -E "error CS|TOSAKANA-BUILD" $D/builds/build_Dev.log | head -3
rm -f $D/BENCHMARK_RUNNING
APP=$D/builds/Dev/Tosakana.app $D/scripts/bench.sh dev_gombe -benchRoute gombe -benchKm 4 -benchRuns 1 -benchPictures 0
APP=$D/builds/Dev/Tosakana.app $D/scripts/bench.sh dev_city -benchRoute benchmark -benchKm 6 -benchRuns 1 -benchPictures 0
