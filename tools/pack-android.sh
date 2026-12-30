#!/usr/bin/env bash
# Everything the phone needs for the scene view: Android shaders, packed scenes (work/scenes), the app. Usage: tools/pack-android.sh
cd "$(dirname "$0")/.." || exit 1; W="$(cygpath -m ~/re/ena/work)"; D="C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"
bash tools/kit.sh PurgeON,Bathroom || exit 1
dotnet "$(cygpath -m ~/re/ena/bin/convert/ena-convert.dll)" pack "$D" "$W/kit/classdata.tpk" level6,level10 "$W/kit" "$W/scenes" --view | grep -E 'reached|error'
cp "$W/kit/shaders" "$W"/scenes-pc/{hide,views}.txt "$W/scenes/" || exit 1
bash tools/build-app.sh apk
