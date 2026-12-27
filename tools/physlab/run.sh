#!/bin/zsh
# The physics lab in its own small Unity project (only the game's scripts, no city): ~/Tosakana_Data/physlab
L=~/Tosakana_Data/physlab; S=~/Tosakana; U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
mkdir -p $L/Assets/Editor $L/Library
[ -d $L/Library/PackageCache ] || cp -cR $S/Library/PackageCache $L/Library/
rsync -a $S/Packages/ $L/Packages/; rsync -a $S/ProjectSettings/ $L/ProjectSettings/
rsync -a --delete $S/Assets/Scripts/ $L/Assets/Scripts/; cp $S/tools/physlab/PhysLab.cs $L/Assets/Editor/
nice -n 19 "$U" -batchmode -nographics -projectPath $L -executeMethod PhysLab.Run -logFile $L/lab.log
grep -E "error CS|^PHYSLAB" $L/lab.log | sort -u -k1,99 | grep -E "error CS|control|FAILED|RESULT"; echo "OK checks: $(grep -c '^PHYSLAB OK' $L/lab.log)"
