#!/usr/bin/env bash
# Our shaders against the game's own, on this PC: builds them for Windows, packs the scene with them, takes the same views, compares.
# Usage: tools/check-shaders.sh <Scene> [same]   Needs work/scenes-pc (made with --windows, plus hide.txt and views.txt) and the Windows viewer.
cd "$(dirname "$0")/.." || exit 1; W="$(cygpath -m ~/re/ena/work)"; D="C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"
bash tools/kit.sh PurgeON,Bathroom win || exit 1
dotnet "$(cygpath -m ~/re/ena/bin/convert/ena-convert.dll)" pack "$D" "$W/kit/classdata.tpk" level6,level10 "$W/kit-win" "$W/scenes-ours" --view --pc | grep -E 'stand-in|unread|error'
cp "$W/kit-win/shaders" "$W"/scenes-pc/{hide,views}.txt "$W/scenes-ours/" || exit 1
[ "$2" = same ] || bash tools/view-pc.sh scenes-pc "$1" | grep -E 'exit|done'      # these repeat exactly: "same" keeps the ones already there
bash tools/view-pc.sh scenes-ours "$1" | grep -E 'exit|done|rror|missing'
python -W ignore "$W/compare.py" "$W/scenes-pc" "$W/scenes-ours" "$W/cmp-ours.png"
