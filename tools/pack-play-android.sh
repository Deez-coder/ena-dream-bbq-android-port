#!/usr/bin/env bash
# Everything the phone needs to run the game's scripts in Menu, Outworld, Hub, USBright, USDark and Bathroom: Android shaders, packed data (work/play), the app. Starts Unity Android builds, which restart adb: ASK THE PHONE SESSIONS FIRST.
cd "$(dirname "$0")/.." || exit 1; W="$(cygpath -m ~/re/ena/work)"; D="C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"
[ "$1" = data ] || bash tools/kit.sh Outworld,Menu,Hub,USBright,USDark,PurgeON,Core,LostVillage,RainbowRoad,Bathroom,D1Grey || exit 1
mkdir -p "$W/video/use"      # H.264 versions made with tools/videos.sh; the others stay VP8
export ASTCENC="$(cygpath -m ~/re/ena/tools/astcenc-win/astcenc.dll)"      # ARM's encoder 5.7.1, built with tools/astcenc-win.sh
[ -d "$W/astc/crunched" ] || python -X utf8 tools/uncrunch.py "$D" "$W/astc" || exit 1
dotnet "$(cygpath -m ~/re/ena/bin/convert/ena-convert.dll)" pack "$D" "$W/kit/classdata.tpk" level1,level2,level3,level4,level5,level6,level7,level8,level9,level10,level11 "$W/kit" "$W/play" --astc "$W/astc" --videos "$W/video/use" | grep -E 'reached|error|name|Nothing|KB|pictures|quality' || exit 1
V="$(cygpath -m ~/re/ena/unity-win/Library/ScriptAssemblies)"      # EnaPort.Boot.dll, for the names only
dotnet "$(cygpath -m ~/re/ena/bin/stage/stage.dll)" "$D/Managed" tools/hot-assemblies.txt "$W/game-phone" "$V" --sound --phone && cp "$W/game/list.txt" "$W/game-phone/" || exit 1      # real sound: needs FMOD in the project (tools/sound/libs.sh fmod <folder>)
dotnet "$(cygpath -m ~/re/ena/bin/convert/ena-convert.dll)" aa "$D" "$W/kit/classdata.tpk" "$W/play/aa" || exit 1
cp "$W/kit/shaders" "$W/kit/shaders.txt" "$D/RuntimeInitializeOnLoads.json" "$W/game/list.txt" "$W/play/" && echo Menu > "$W/play/start.txt" || exit 1
[ "$1" = data ] || bash tools/build-app.sh "$1"      # "data" = only pack the data again, no Unity; "apk" = our own code's calls did not change, skip the generate step
