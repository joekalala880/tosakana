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
source ~/Tosakana_Data/scripts/lock.sh
lock_take "release build $NAME (session d39f4379)"
trap 'lock_release' EXIT
mkdir -p $OUT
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
echo "4. the shared materials made by code (the fused crowd's vertex-color material)"
"$U" -batchmode -quit -projectPath $R -executeMethod WorldSetup.CreateLook -logFile $OUT.look.log || true
grep -E "error CS|TOSAKANA-WORLD look" $OUT.look.log | head -3
test -f $R/Assets/Resources/World/CrowdVertexColor.mat || { echo "MISSING CrowdVertexColor.mat"; exit 1; }
echo "5. build"
TOSAKANA_BUILD=$OUT/Tosakana.app "$U" -batchmode -quit -projectPath $R -executeMethod TosakanaBuild.BuildMac -logFile $OUT/build.log
grep -E "error CS|TOSAKANA-BUILD" $OUT/build.log
if ! grep -q "TOSAKANA-BUILD Succeeded" $OUT/build.log; then
  grep -q "No valid Unity Editor license" $OUT/build.log && echo "BUILD FAILED: Unity is not signed in. Open Unity Hub and sign in, then run this again."
  echo "BUILD FAILED (see $OUT/build.log)"; exit 1
fi
du -sh $OUT/Tosakana.app
