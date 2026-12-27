#!/bin/zsh
# The look lab: a tiny Unity project with the game's shaders, render settings and CC0 textures (no city), to render
# before-and-after pictures of a test street. Usage: run.sh <method> [extra shaders...]. Takes the benchmark lock (it uses the GPU).
L=~/Tosakana_Data/lookdev; S=~/Tosakana; U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
source ~/Tosakana_Data/scripts/lock.sh
mkdir -p $L/Assets/Editor $L/Assets/Shaders $L/Assets/Textures $L/Library $L/out
[ -d $L/Library/PackageCache ] || cp -cR $S/Library/PackageCache $L/Library/
rsync -a $S/Packages/ $L/Packages/; rsync -a $S/ProjectSettings/ $L/ProjectSettings/
rsync -a $S/Assets/Settings/ $L/Assets/Settings/; cp $S/Assets/UniversalRenderPipelineGlobalSettings.asset* $L/Assets/ 2>/dev/null
rsync -a $S/Assets/Shaders/ $L/Assets/Shaders/; rsync -a $S/Assets/Textures/PolyHaven/ $L/Assets/Textures/PolyHaven/
cp $S/Assets/Textures/Windows.asset* $L/Assets/Textures/
cp $S/tools/staging/*.shader $L/Assets/Shaders/ 2>/dev/null; mkdir -p $L/Assets/Scripts; cp $S/tools/staging/VehicleMeshes.cs $S/tools/staging/VehicleLooks.cs $S/tools/staging/StreetKit.cs $S/tools/staging/PeopleKit.cs $S/tools/staging/LandmarkKit.cs $S/tools/staging/StreetAmbience.cs $L/Assets/Scripts/; cp $S/tools/lookdev/LookDev.cs $L/Assets/Editor/
echo "-define:TOSAKANA_LOOKLAB" > $L/Assets/csc.rsp   # (the lab has the full seated people: PeopleKit)
lock_take "look lab $1"
nice -n 5 "$U" -batchmode -projectPath $L -executeMethod LookDev.${1:-Street} -logFile $L/look.log
lock_release
grep -E "error|LOOKDEV|Shader error" $L/look.log | grep -v "Curl error" | head -20
