#!/bin/zsh
D=~/Tosakana_Data; W=$D/TosakanaWorld; U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
source $D/scripts/lock.sh
lock_take "dev build for render A/B 2 (session d39f4379)"
TOSAKANA_DEV=1 TOSAKANA_BUILD=$D/builds/Dev/Tosakana.app "$U" -batchmode -quit -projectPath $W -executeMethod TosakanaBuild.BuildMac -logFile $D/builds/build_Dev.log
grep -E "error CS|TOSAKANA-BUILD" $D/builds/build_Dev.log | head -3
lock_release
export APP=$D/builds/Dev/Tosakana.app NOQUIET=1
G=(-benchRoute gombe -benchKm 3 -benchRuns 2 -benchPictures 0)
C=(-benchRoute benchmark -benchStartKm 16 -benchKm 3 -benchRuns 2 -benchPictures 0)
$D/scripts/bench.sh ab2_gombe $G
$D/scripts/bench.sh ab2_gombe_nolights $G -benchLights 0
$D/scripts/bench.sh ab2_city_east $C
