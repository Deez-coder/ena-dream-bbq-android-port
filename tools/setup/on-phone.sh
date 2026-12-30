#!/usr/bin/env bash
# The set-up on the phone, as a player does it. ASK THE OWNER AND THE PHONE SESSIONS FIRST. Usage: on-phone.sh check | aside | push | install | tap "<text>" | shot <name> | log [lines] | heat | back
# check: space, call, what is in front. aside: the ready data and code get the names play-dev and game-dev; saves stay. back: puts them back, the new ones become *-new.
# push: a copy of the PC game in Download/ENA Dream BBQ (the player's copy). tap: presses the button with that text, only in our launcher or Android's folder picker.
export MSYS_NO_PATHCONV=1; adb=$HOME/Tools/android-sdk/platform-tools/adb.exe
P=com.enaport.bbq; F=/storage/emulated/0/Android/data/$P/files; G="/c/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"; T="/storage/emulated/0/Download/ENA Dream BBQ/ENA-4-DreamBBQ_Data"; W=~/re/ena; w() { cygpath -w "$1"; }
S=$("$adb" devices | awk '$2=="device" && $1 !~ /^emulator/ {print $1}'); [ "$(echo "$S" | wc -w)" = 1 ] || { echo "need exactly one real phone, found: $S"; exit 1; }
a() { "$adb" -s "$S" "$@"; }
front() { a shell "dumpsys window | grep mCurrentFocus" | tr -d '\r'; }
case "$1" in
check) a shell "df -h /storage/emulated/0 | tail -1; dumpsys telephony.registry | grep -m1 mCallState=; dumpsys power | grep mWakefulness=; dumpsys window | grep isKeyguardShowing; dumpsys battery | grep -E '^  (level|temperature)'; free -m | head -2; ls -la $F; ls /storage/emulated/0/Download | grep -i ena; echo running: \$(pidof $P)"; front;;
aside) a shell "am force-stop $P; cd $F && for d in play game; do if [ -e \$d-dev ]; then echo \$d-dev is there already, nothing moved; elif [ -e \$d ]; then mv \$d \$d-dev; fi; done; ls -la";;
back) a shell "am force-stop $P; cd $F && for d in play game; do [ -e \$d-dev ] && { [ -e \$d ] && mv \$d \$d-new; mv \$d-dev \$d; }; done; ls -la";;
push) a shell "mkdir -p '$T'"; a push --sync "$(w "$G")\\." "$T/" | tail -1
  (cd "$G" && find . -type f -printf '%s %P\n' | sort) > "$W/notes/pc-files.txt"; a shell "cd '$T' && find . -type f -exec stat -c '%s %n' {} +" | tr -d '\r' | sed 's# \./# #' | sort > "$W/notes/phone-files.txt"; diff <(sort "$W/notes/pc-files.txt") <(sort "$W/notes/phone-files.txt") > /dev/null && echo "all $(wc -l < "$W/notes/pc-files.txt") files there, same sizes" || { echo "FAILED: files differ"; exit 1; };;
install) a install -r "$(w $W/unity/Builds/bbq.apk)" | tail -1; a shell am start -n $P/com.enaport.launcher.LauncherActivity;;
tap) front | grep -qE "$P|documentsui" || { echo "something else is in front, not touched: $(front)"; exit 2; }
  a shell "for i in 1 2 3 4 5 6; do uiautomator dump /sdcard/ena-ui.xml 2>/dev/null | grep -q dumped && break; done; cat /sdcard/ena-ui.xml; rm /sdcard/ena-ui.xml" | PYTHONUTF8=1 python -c "
import re,sys
t=sys.argv[1].lower(); s=sys.stdin.read()
f=[m for m in re.finditer(r'<node [^>]*?text=\"([^\"]*)\"[^>]*?bounds=\"\[(\d+),(\d+)\]\[(\d+),(\d+)\]\"',s) if m[1].lower()==t or len(t)>9 and m[1].lower().startswith(t)]
if f: m=f[-1]; print((int(m[2])+int(m[4]))//2,(int(m[3])+int(m[5]))//2)      # a heading can say the same as the button below it
else: print('none', file=sys.stderr); print('\n'.join(x for x in re.findall(r'text=\"([^\"]+)\"',s)), file=sys.stderr)" "$2" > "$W/notes/tap.txt"; read x y < "$W/notes/tap.txt" && a shell input tap $x ${y%$'\r'} && echo "tapped $2";;
shot) front | grep -qE "$P|documentsui" || { echo "something else is in front, no picture"; exit 2; }; mkdir -p "$W/captures"; a exec-out screencap -p > "$W/captures/setup-$2.png"; echo "$W/captures/setup-$2.png";;
log) a logcat -d -v time -s EnaSetup | tail -${2:-25} | cut -c1-220;;
heat) a shell "dumpsys battery | grep -E '^  (level|temperature)'; free -m | head -2; ps -A -o RSS,NAME | grep -iE 'ena|codec|vp8' | sort -rn | head -6; df -h /storage/emulated/0 | tail -1";;
*) sed -n 2,4p "$0";; esac
