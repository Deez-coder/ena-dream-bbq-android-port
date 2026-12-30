#!/usr/bin/env bash
# Builds the Windows player (project ~/re/ena/unity-win) for the scene view, and lays the player's own prepared DLLs and PC plug-ins next to it so it can run the game's scripts too.
# That folder then holds game files: private, never publish it. Unity Hub must be running. Usage: tools/viewer-pc.sh [files]   (files = only lay the game's files again)
here="$(cd "$(dirname "$0")/.." && pwd)"; proj=~/re/ena/unity-win; log=~/re/ena/notes/viewer.log; G="/c/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"; mkdir -p "$proj/ProjectSettings"
if [ "$1" != files ]; then
export ENA_SETTINGS="$(cygpath -m ~/re/ena/work/settings.txt)"      # "ena-convert settings"
cp -r "$here/unity/Assets" "$here/unity/Packages" "$proj/" && cp ~/re/ena/unity/ProjectSettings/ProjectVersion.txt "$proj/ProjectSettings/" || exit 1
"/c/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Unity.exe" -batchmode -nographics -quit -buildTarget Win64 -projectPath "$(cygpath -w $proj)" -executeMethod EnaPort.Build.Viewer -logFile "$(cygpath -w $log)"; r=$?; echo "viewer: exit $r"
grep -nE "error CS|^ENA|Exception:|Shader error|No valid" "$log" | cut -c1-400 | sort -u -t: -k2 | head -30; [ $r = 0 ] || exit $r
fi
V="$proj/Builds/viewer_Data"; cp ~/re/ena/work/game/*.dll "$V/Managed/" && cp "$G"/Plugins/x86_64/{fmodstudio,resonanceaudio,Rewired_DirectInput,Rewired_WindowsGamingInput}.dll "$V/Plugins/x86_64/" || exit 1
mkdir -p "$V/StreamingAssets"; [ -d "$V/StreamingAssets/aa" ] || cp -r "$G/StreamingAssets/aa" "$V/StreamingAssets/"
python - "$(cygpath -m $V)/ScriptingAssemblies.json" "$(cygpath -m ~/re/ena/work/game/list.txt)" <<'P'
import json,sys
d=json.load(open(sys.argv[1]));new=[l.strip()+'.dll' for l in open(sys.argv[2]) if l.strip()]
for n in new:
    if n not in d['names']: d['names'].append(n);d['types'].append(16)
json.dump(d,open(sys.argv[1],'w'));print(len(d['names']),'assemblies in the player')
P
