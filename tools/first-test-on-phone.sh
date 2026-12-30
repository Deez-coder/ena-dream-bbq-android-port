#!/usr/bin/env bash
# First test on the phone: loads the player's prepared DLLs. ASK THE OWNER FIRST, the phone is shared. Uses no taps and changes no settings.
export MSYS_NO_PATHCONV=1
adb=$HOME/Tools/android-sdk/platform-tools/adb.exe   # the one every session uses: a different version restarts the adb server and cuts the others off
P=com.enaport.bbq; D=/storage/emulated/0/Android/data/$P/files; W=~/re/ena
S=$("$adb" devices | awk '$2=="device" && $1 !~ /^emulator/ {print $1}'); [ "$(echo "$S" | wc -w)" = 1 ] || { echo "need exactly one real phone, found: $S"; exit 1; }
a() { "$adb" -s "$S" "$@"; }
start() { a shell am start -n $P/com.unity3d.player.UnityPlayerActivity >/dev/null; }
if [ "$1" != run ]; then   # "run" = the app and files are already there
a install -r "$(cygpath -w $W/unity/Builds/bbq.apk)" || exit 1
start; for i in $(seq 1 20); do a shell "[ -d $D ]" && break; sleep 1; done; sleep 2; a shell am force-stop $P   # the app makes its own folder
for d in game aot; do a push "$(cygpath -w $W/work/$d)" $D/ | tail -1; done
a shell "chmod -R 777 $D/game $D/aot"
fi
T=$(a shell date +%s | tr -d '\r').000; start
for i in $(seq 1 25); do sleep 1; a logcat -d -T "$T" -s Unity:V CRASH:V AndroidRuntime:E > $W/notes/phone.log; grep -qE 'ENA result|Fatal signal|FATAL' $W/notes/phone.log && break; done
echo "log lines: $(wc -l < $W/notes/phone.log)"
grep -E 'ENA|Fatal|FATAL|Exception' $W/notes/phone.log | cut -c1-300 | head -60
a shell am force-stop $P
