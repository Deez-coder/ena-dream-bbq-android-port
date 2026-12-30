#!/usr/bin/env bash
# Keeps what a handed-out build was: the APK under its version, the symbols that turn a tester's crash into function names, checksums. Then checks what is in the APK. After tools/build-app.sh.
# Usage: tools/release.sh      Goes to ~/re/ena/releases/<name>-build-<id>/ (private: the symbols are for us only)
R=~/re/ena; B=$R/unity/Builds; T=$(ls -d ~/Tools/android-sdk/build-tools/*/ | tail -1); A="$(cygpath -m $B/bbq.apk)"
V=$("$T/aapt2.exe" dump badging "$A" | tr -d '\r'); N=$(sed -n "s/.*versionName='\([^']*\)'.*/\1/p" <<<"$V" | head -1); C=$(sed -n "s/.*versionCode='\([^']*\)'.*/\1/p" <<<"$V" | head -1); F="$(tr " " - <<<"$N")-build-$C"; O=$R/releases/$F
[ -n "$N" ] && [ -n "$C" ] || { echo "no version in the APK"; exit 1; }; [ -e "$O/PRIVATE-test-key-do-not-send-$F.apk" ] && { echo "$F was kept already"; exit 1; }
S=$(ls -t $B/*.symbols.zip 2>/dev/null | head -1); [ -n "$S" ] && [ "$S" -nt "$B/../ProjectSettings/ProjectVersion.txt" ] || { echo "no symbols"; exit 1; }
mkdir -p "$O"; cp "$B/bbq.apk" "$O/PRIVATE-test-key-do-not-send-$F.apk"; cp "$S" "$O/symbols.zip"; (cd "$O" && sha256sum * > sha256.txt; cat sha256.txt; ls -la)
grep -E "^package|sdkVersion|targetSdk|uses-permission|native-code|debuggable" <<<"$V"; java -jar "$(cygpath -m $T/lib/apksigner.jar)" verify --print-certs "$A" 2>/dev/null | grep -E 'DN|SHA-256'
# nothing of the game may be in it: no file with a name or size of one of the game's own files
G="/c/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"; python - "$A" "$(cygpath -m "$G")" <<'P'
import sys,zipfile,os,hashlib
z=zipfile.ZipFile(sys.argv[1]); sizes={}
for d,_,fs in os.walk(sys.argv[2]):
    for f in fs: p=os.path.join(d,f); sizes.setdefault(os.path.getsize(p),[]).append(p)
bad=[]
for i in z.infolist():
    for p in sizes.get(i.file_size,[]):
        if i.file_size>64 and hashlib.sha256(z.read(i)).digest()==hashlib.sha256(open(p,'rb').read()).digest(): bad.append((i.filename,os.path.basename(p)))
print('files of the game in the APK:',bad or 'none'); print('names to look at:',[n for n in z.namelist() if any(w in n.lower() for w in('joelg','assembly-csharp','rewired','.bank','sharedassets','level','.keystore'))] or 'none')
P
# without the Windows account name, ready for tools/sign.ps1
python "$(cygpath -m "$(dirname "$0")/clean-apk.py")" "$(cygpath -m "$O/PRIVATE-test-key-do-not-send-$F.apk")" "$(cygpath -m "$O/unsigned.apk")" && echo "now: tools/sign.ps1 $F"
