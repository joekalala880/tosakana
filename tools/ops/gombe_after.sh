#!/bin/zsh
D=~/Tosakana_Data; W=$D/TosakanaWorld; U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
while [ -f $D/BENCHMARK_RUNNING ] && ! grep -q d39f4379 $D/BENCHMARK_RUNNING; do sleep 15; done
echo "build GombeAfter (session d39f4379) $(date)" > $D/BENCHMARK_RUNNING
mkdir -p $D/builds
TOSAKANA_BUILD=$D/builds/GombeAfter/Tosakana.app "$U" -batchmode -quit -projectPath $W -executeMethod TosakanaBuild.BuildMac -logFile $D/builds/build_GombeAfter.log
grep -E "error CS|TOSAKANA-BUILD" $D/builds/build_GombeAfter.log | head -3
rm -f $D/BENCHMARK_RUNNING
APP=$D/builds/GombeAfter/Tosakana.app $D/scripts/bench.sh gombe_after -benchRoute gombe -benchKm 8 -benchRuns 3 -benchPictures 0
