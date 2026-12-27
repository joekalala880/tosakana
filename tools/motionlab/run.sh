#!/bin/zsh
# The motion lab: a small Unity project (the game's scripts and shaders, the MetaHumans, the CC0 mocap clips; no city) that films
# the people walking before / after. Takes the benchmark lock between two tests. Output: ~/Tosakana_Data/motionlab/out
L=~/Tosakana_Data/motionlab; S=~/Tosakana; U=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
A=~/Tosakana_Data/anim_src
source ~/Tosakana_Data/scripts/lock.sh
mkdir -p $L/Assets/Editor $L/Library $L/Assets/ThirdParty/Animations/Quaternius
[ -d $L/Library/PackageCache ] || cp -cR $S/Library/PackageCache $L/Library/
rsync -a $S/Packages/ $L/Packages/; rsync -a $S/ProjectSettings/ $L/ProjectSettings/
rsync -a $S/Assets/Settings/ $L/Assets/Settings/; cp $S/Assets/UniversalRenderPipelineGlobalSettings.asset* $L/Assets/ 2>/dev/null
rsync -a $S/Assets/Shaders/ $L/Assets/Shaders/; rsync -a --delete $S/Assets/Scripts/ $L/Assets/Scripts/
rsync -a $S/Assets/ThirdParty/MetaHumans/ $L/Assets/ThirdParty/MetaHumans/
cp "$A/ual1/Universal Animation Library[Standard]/Unity/UAL1_Standard_RM.fbx" "$A/ual2/Universal Animation Library 2[Standard]/Unity/UAL2_Standard_RM.fbx" $L/Assets/ThirdParty/Animations/Quaternius/
cp $S/Assets/Editor/LocomotionSetup.cs $S/tools/motionlab/MotionLab.cs $L/Assets/Editor/
rm -rf $L/out; mkdir -p $L/out
lock_take_between "motion lab"; echo "== lock taken $(date)"
nice -n 5 "$U" -batchmode -projectPath $L -executeMethod MotionLab.Run -logFile $L/lab.log
lock_release; echo "== done $(date)"
grep -E "error CS|MOTIONLAB|TOSAKANA-LOCO" $L/lab.log | head -20
for s in side feet; do [ -d $L/out/$s ] && ~/Tosakana_Data/scripts/frames2mp4 $L/out/$s $L/out/walk_$s.mp4 30; done; ls -la $L/out
