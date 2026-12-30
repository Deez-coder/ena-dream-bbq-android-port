#!/usr/bin/env bash
# Shows a packed scene in the Windows viewer and saves its pictures as work/<folder>/view<N>.png. Usage: tools/view-pc.sh <scenes folder in ~/re/ena/work> <Scene>
W=~/re/ena/work/$1; echo "$2" > "$W/view.txt"; rm -f "$W"/view*.png; log=~/re/ena/notes/viewer-run-$1.log
python "$(cygpath -m "$(dirname "$0")")/quiet.py" 100 "$(cygpath -m ~/re/ena/unity-win/Builds/viewer.exe)" -scenes "$(cygpath -w $W)" -screen-width 1560 -screen-height 720 -screen-fullscreen 0 -logFile "$(cygpath -w $log)"; echo "exit $?"
grep -E "^ENA view|rror|xception|not compatible|Crash" "$log" | cut -c1-900 | sort | uniq -c | sort -k3 | head -70
