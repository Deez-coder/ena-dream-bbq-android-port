#!/usr/bin/env bash
# Prepares the DLLs with the silent sound stand-in (work/game-silent, tests only) and proves on the PC that the scene runs with it and without FMOD's library. Usage: tools/silent-pc.sh [Scene] [folder]
cd "$(dirname "$0")/.." || exit 1; G="C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"; W="$(cygpath -m ~/re/ena/work)"; V=~/re/ena/unity-win/Builds/viewer_Data
dotnet "$(cygpath -m ~/re/ena/bin/stage/stage.dll)" "$G/Managed" tools/hot-assemblies.txt "$W/game-silent" "$(cygpath -m "$V")/Managed" --silent || exit 1; cp "$W/game/list.txt" "$W/game-silent/"
trap 'bash tools/viewer-pc.sh files >/dev/null' EXIT      # back to the real sound
bash tools/viewer-pc.sh files; cp "$W"/game-silent/*.dll "$V/Managed/"; rm -f "$V/Plugins/x86_64/fmodstudio.dll"
T=55 bash tools/play-pc.sh ${2:-play-ours} "${1:-Bathroom}" | grep -v memorysetup
