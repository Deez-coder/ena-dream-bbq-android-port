#!/usr/bin/env bash
# Runs the game's scripts in one scene on the phone (with real sound), measures, fetches six pictures into work/play-phone. ASK THE OWNER AND THE PHONE SESSIONS FIRST. No settings changed.
# Usage: tools/play-on-phone.sh [run]     run = the app is already installed, only changed files are sent. work/play/fingers.txt (Touch.cs, GameStart.Tests) is played if it is there.
# Afterwards the app is ready to be opened and played by hand.
export MSYS_NO_PATHCONV=1
adb=$HOME/Tools/android-sdk/platform-tools/adb.exe   # the one every session uses: a different version restarts the adb server and cuts the others off
P=com.enaport.bbq; D=/storage/emulated/0/Android/data/$P/files; W=~/re/ena; O=$W/work/play-phone; L=$W/notes/phone-play.log; w() { cygpath -w "$1"; }
S=$("$adb" devices | awk '$2=="device" && $1 !~ /^emulator/ {print $1}'); [ "$(echo "$S" | wc -w)" = 1 ] || { echo "need exactly one real phone, found: $S"; exit 1; }
a() { "$adb" -s "$S" "$@"; }
# never over the owner's own use: awake, unlocked, no call, home screen (or our app) in front
B=$(a shell "dumpsys telephony.registry | grep -E '^ *mCallState=[12]'; dumpsys power | grep -E 'mWakefulness=(Asleep|Dozing)'; dumpsys window | grep -E 'isKeyguardShowing=true'")
F=$(a shell "dumpsys window | grep mCurrentFocus"); echo "$F" | grep -qE "launcher|$P" && [ -z "$B" ] || { echo "phone not ready: $B $F"; exit 2; }
trap 'a shell "am force-stop $P; rm -f $D/play/measure.txt $D/play/fingers.txt"' EXIT; trap 'exit 1' INT TERM
if [ "$1" != run ]; then a install -r "$(w $W/unity/Builds/bbq.apk)" || exit 1; fi
a shell "am force-stop $P; rm -f $D/*.png $D/play/fingers.txt; mkdir -p $D/play $D/game $D/aot"
for x in play:play ${GAME:-game-phone}:game aot:aot; do a push --sync "$(w $W/work/${x%:*})/." $D/${x#*:}/ | tail -1; done; a shell "chmod -R 777 $D/play $D/game $D/aot"
a shell "touch $D/play/measure.txt"; T=$(a shell date +%s | tr -d '\r').000; a shell am start -n $P/com.unity3d.player.UnityPlayerActivity >/dev/null
for i in $(seq 1 75); do sleep 1; a logcat -d -T "$T" -s Unity:V CRASH:V AndroidRuntime:E DEBUG:V > $L
  # real taps, only inside our own app and only while it is in front: the first time a state line names this label, press it once (TAPS="Resume Yes")
  for t in $TAPS; do XY=$(grep 'ENA play: state' $L | grep -oE "\[[^]]* [0-9]+,[0-9]+: $t\]" | tail -1 | grep -oE '[0-9]+,[0-9]+'); [ -n "$XY" ] && case " $DONE " in *" $t "*) ;; *) DONE="$DONE $t"; a shell "dumpsys window | grep mCurrentFocus | grep -q $P && input tap ${XY%,*} ${XY#*,}"; echo "tapped $t at $XY";; esac; done
  grep -qE 'ENA play: (done|FAIL (bundle|no))|Fatal signal|FATAL|backtrace' $L && break; done
a shell dumpsys meminfo $P | grep -E 'TOTAL PSS|Graphics:|Native Heap:' | head -4; a shell dumpsys battery | grep -m1 "^  temperature"
sed -E 's/^.*(Unity|CRASH|DEBUG) *: //' $L | grep -E 'ENA play|Fatal|FATAL|signal|#[0-9]+ pc' | cut -c1-900 | awk '!s[$0]++' | head -80
mkdir -p $O; rm -f $O/*.png; for i in $(a shell "ls $D | grep png" | tr -d '\r'); do a pull $D/$i "$(w $O)" >/dev/null 2>&1; done; echo "$(ls $O | grep -c png) pictures"
