#!/usr/bin/env bash
# Shows one converted scene on the phone and fetches its pictures into work/scenes-phone. ASK THE OWNER FIRST, the phone is shared. No taps, no settings changed.
# Usage: tools/scene-on-phone.sh <Scene> [run]     run = the app is already installed, only the files are sent
export MSYS_NO_PATHCONV=1
adb=$HOME/Tools/android-sdk/platform-tools/adb.exe   # the one every session uses: a different version restarts the adb server and cuts the others off
P=com.enaport.bbq; D=/storage/emulated/0/Android/data/$P/files; W=~/re/ena; O=$W/work/scenes-phone; L=$W/notes/phone-scene.log
S=$("$adb" devices | awk '$2=="device" && $1 !~ /^emulator/ {print $1}'); [ "$(echo "$S" | wc -w)" = 1 ] || { echo "need exactly one real phone, found: $S"; exit 1; }
a() { "$adb" -s "$S" "$@"; }
echo "$1" > $W/work/scenes/view.txt
if [ "$2" != run ]; then a install -r "$(cygpath -w $W/unity/Builds/bbq.apk)" || exit 1; fi
a shell am force-stop $P; a push "$(cygpath -w $W/work/scenes)" $D/ | tail -1; a shell "chmod -R 777 $D/scenes; rm -f $D/view*.png"
T=$(a shell date +%s | tr -d '\r').000; a shell am start -n $P/com.unity3d.player.UnityPlayerActivity >/dev/null
for i in $(seq 1 60); do sleep 1; a logcat -d -T "$T" -s Unity:V CRASH:V AndroidRuntime:E > $L; grep -qE 'ENA view: (done|FAIL)|Fatal signal|FATAL' $L && break; done
grep -E 'ENA view|Fatal|FATAL|rror|xception' $L | sed -E 's/^.*Unity +: //' | cut -c1-300 | sort | uniq -c | sort -rn | head -60
a shell dumpsys meminfo $P | grep -E 'TOTAL PSS|Graphics:|GL mtrack|Native Heap:' | head -4
mkdir -p $O; rm -f $O/view*.png; for i in $(seq 0 8); do a pull $D/view$i.png "$(cygpath -w $O)" >/dev/null 2>&1; done; ls $O | grep -c png
a shell am force-stop $P; a shell "rm -f $D/scenes/view.txt"      # without it the app does the first test again
