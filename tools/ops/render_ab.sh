#!/bin/zsh
# One development build, the same 3 km Gombe drive, one render setting changed per run.
D=~/Tosakana_Data; W=$D/TosakanaWorld; U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
source $D/scripts/lock.sh
lock_take "dev build for render A/B (session d39f4379)"
TOSAKANA_DEV=1 TOSAKANA_BUILD=$D/builds/Dev/Tosakana.app "$U" -batchmode -quit -projectPath $W -executeMethod TosakanaBuild.BuildMac -logFile $D/builds/build_Dev.log
grep -E "error CS|TOSAKANA-BUILD" $D/builds/build_Dev.log | head -3
lock_release
export APP=$D/builds/Dev/Tosakana.app NOQUIET=1
B=(-benchRoute gombe -benchKm 3 -benchRuns 1 -benchPictures 0)
$D/scripts/bench.sh ab_base $B
$D/scripts/bench.sh ab_noshadow $B -benchShadow 0
$D/scripts/bench.sh ab_cascade1 $B -benchCascades 1
$D/scripts/bench.sh ab_nossao $B -benchSSAO 0
$D/scripts/bench.sh ab_nomsaa $B -benchMSAA 1
$D/scripts/bench.sh ab_nopost $B -benchPost 0
$D/scripts/bench.sh ab_far1500 $B -benchFar 1500
$D/scripts/bench.sh ab_base2 $B
