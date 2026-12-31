#!/usr/bin/env bash
# Runs the game's scripts in the Windows player: starts in one scene, takes six pictures (work/<folder>/shot<N>.png), prints what went wrong. Private folders only.
# Usage: tools/play-pc.sh <folder in ~/re/ena/work> <Scene>     The folder comes from "ena-convert pack ... --windows" (the game's shaders) or "--pc" (ours, plus the kit's shaders and shaders.txt)
W=~/re/ena/work/$1; G="/c/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"; log=~/re/ena/notes/play-run-$1.log
echo "$2" > "$W/start.txt"; rm -f "$W"/shot*.png; cp "$G/RuntimeInitializeOnLoads.json" ~/re/ena/work/game/list.txt "$W/" || exit 1
python "$(cygpath -m "$(dirname "$0")")/quiet.py" ${T:-110} "$(cygpath -m ~/re/ena/unity-win/${VIEW:-Builds}/viewer.exe)" -play "$(cygpath -w $W)" -screen-width ${WIDE:-1560} -screen-height ${TALL:-720} -screen-fullscreen 0 -logFile "$(cygpath -w $log)" $EXTRA; echo "exit $?"
grep -aE "^ENA play|not compatible|Crash|referenced script" "$log" | cut -c1-${C:-700} | awk '!s[$0]++' | head -${N:-90}
