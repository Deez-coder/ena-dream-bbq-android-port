#!/usr/bin/env bash
# Signs a release so that it installs over BOTH an app with the port's own key and one with the test key that Unity uses (build 1 was handed out with either, 2026-12-28). Android 9 and newer.
# How: a "lineage" (keys/from-test-key.lineage) in which the test key vouches for our key. Our key is the app's signer from then on; later releases made with tools/sign.ps1 install over it.
# Usage: tools/sign-over-test-key.sh <release>      after tools/release.sh; writes share/bbq-port-<release>-update.apk
set -e; R="$1"; D=~/re/ena/releases/$R; K="$(cd "$(dirname "$0")/.." && pwd)/keys"; T=$(ls -d ~/Tools/android-sdk/build-tools/*/ | tail -1)
J="/c/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/java.exe"; m() { cygpath -m "$1"; }; S() { "$J" -jar "$(m "$T/lib/apksigner.jar")" "$@"; }
OLD=(--ks "$(m ~/.android/debug.keystore)" --ks-key-alias androiddebugkey --ks-pass pass:android); NEW=(--ks "$(m "$K/bbq-port.keystore")" --ks-key-alias bbq-port --ks-pass "file:$(m "$K/password.txt")")
[ -s "$D/unsigned.apk" ] && [ -s "$K/bbq-port.keystore" ]; L="$K/from-test-key.lineage"
[ -s "$L" ] || S rotate --out "$(m "$L")" --old-signer "${OLD[@]}" --new-signer "${NEW[@]}"
"$T/zipalign.exe" -f -P 16 4 "$(m "$D/unsigned.apk")" "$(m "$D/aligned.apk")"; O="$D/share/bbq-port-$R-update.apk"
S sign "${OLD[@]}" --next-signer "${NEW[@]}" --lineage "$(m "$L")" --rotation-min-sdk-version 28 --v4-signing-enabled false --out "$(m "$O")" "$(m "$D/aligned.apk")"; rm "$D/aligned.apk"
S lineage --in "$(m "$O")" --print-certs | grep -E 'SHA-256|installed data|Signer'; for v in 26 28 29 34; do echo "Android level $v:"; S verify --min-sdk-version $v --max-sdk-version $v --print-certs "$(m "$O")" | grep 'certificate SHA-256'; done
"$T/zipalign.exe" -c -P 16 4 "$(m "$O")" && echo aligned; (cd "$D/share" && sha256sum *.apk | sed 's/ \*/  /' > sha256.txt; cat sha256.txt; ls -la)
