#!/bin/zsh
# TOSAKANA release build: ~/Tosakana + the true-frame Gombe + the 4,250 km2 world -> ~/Tosakana_Builds/<name>/Tosakana.app
# usage: make_release.sh <name>       (holds the benchmark lock while it builds)
set -e
NAME=${1:-V18_Demo}
SRC=~/Tosakana
WORLDCOPY=/Users/kalalajoel/Tosakana_Data/TosakanaWorld
R=~/Tosakana_Release
OUT=~/Tosakana_Builds/$NAME
U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
while [ -f ~/Tosakana_Data/BENCHMARK_RUNNING ]; do echo "waiting for the lock: $(cat ~/Tosakana_Data/BENCHMARK_RUNNING)"; sleep 30; done
echo "release build $NAME (session d39f4379) $(date)" > ~/Tosakana_Data/BENCHMARK_RUNNING
trap 'rm -f ~/Tosakana_Data/BENCHMARK_RUNNING' EXIT
echo "1. copy the project (with its Library, so nothing is imported twice)"
rsync -a --delete --exclude .git --exclude Temp --exclude Logs --exclude "Assets/Editor/ReopenSceneOnce.cs*" --exclude "Assets/StreamingAssets/World" $SRC/ $R/
echo "2. the hand-built Gombe in the true world frame (rebuilt with the Version 18 builder)"
rsync -a --delete $WORLDCOPY/Assets/Gombe/ $R/Assets/Gombe/
rsync -a --delete "$WORLDCOPY/Assets/Scenes/Gombe Tiles/" "$R/Assets/Scenes/Gombe Tiles/"
cp $WORLDCOPY/Assets/Scenes/Gombe.unity $WORLDCOPY/Assets/Scenes/Gombe.unity.meta $R/Assets/Scenes/
cp $WORLDCOPY/ProjectSettings/EditorBuildSettings.asset $R/ProjectSettings/
echo "3. the world tiles: the 4,250 km2 region (default) and the urban core"
mkdir -p $R/Assets/StreamingAssets/World
rsync -a --delete ~/Tosakana_Data/work/tiles/target4250/ $R/Assets/StreamingAssets/World/target4250/
rsync -a --delete $SRC/Assets/StreamingAssets/World/core/ $R/Assets/StreamingAssets/World/core/
echo "4. build"
mkdir -p $OUT
TOSAKANA_BUILD=$OUT/Tosakana.app "$U" -batchmode -quit -projectPath $R -executeMethod TosakanaBuild.BuildMac -logFile $OUT/build.log
grep -E "error CS|TOSAKANA-BUILD" $OUT/build.log
du -sh $OUT/Tosakana.app
