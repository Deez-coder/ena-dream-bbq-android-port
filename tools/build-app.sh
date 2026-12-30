#!/usr/bin/env bash
# Generate the HybridCLR parts, then build the app. Unity Hub must be running. Usage: tools/build-app.sh [apk]  (apk = skip the generate step)
here="$(cd "$(dirname "$0")/.." && pwd)"; proj=~/re/ena/unity; notes=~/re/ena/notes
export ENA_GAME_DLLS="${ENA_GAME_DLLS:-$(cygpath -m ~/re/ena/work/game-phone)}"      # with the touch hooks: the generate step must see their calls into the app
export ENA_SETTINGS="$(cygpath -m ~/re/ena/work/settings.txt)"      # the game's own project settings ("ena-convert settings")
cp -r "$here/unity/Assets" "$here/unity/Packages" "$proj/" || exit 1
bash "$here/tools/setup/phone-libs.sh" || exit 1      # the converters and files for the set-up on the phone
# every build has its own number, one up from the last that succeeded, whatever the name (unity/VERSION)
ver="$here/unity/VERSION"; export ENA_VERSION="$(sed -n 's/^name //p' "$ver" | tr -d '\r')"; ENA_BUILD=$(( $(sed -n 's/^last-build //p' "$ver" | tr -d '\r') + 1 )); export ENA_BUILD; echo "$ENA_VERSION, build $ENA_BUILD"
run() { "/c/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Unity.exe" -batchmode -nographics -quit -buildTarget Android -projectPath "$(cygpath -w $proj)" -executeMethod "EnaPort.Build.$1" -logFile "$(cygpath -w $notes/$2.log)"; r=$?
  echo "$1: exit $r"; grep -nE 'error CS|^ENA|Exception:|could not be found|resolve .* failed|error: |Build Finished' "$notes/$2.log" | cut -c1-300 | sort -u -t: -k2 | head -25; return $r; }
if [ "$1" != apk ]; then run Generate generate || exit 1; fi
rm -f "$proj/Builds/bbq.apk"
run Apk apk || exit 1
printf 'name %s\nlast-build %s\n' "$ENA_VERSION" "$ENA_BUILD" > "$ver"; echo "$(date +%F)  build $ENA_BUILD  $ENA_VERSION" >> "$here/docs/BUILDS.txt"
# the app's own libraries as this build left them: the interpreter needs exactly these
for f in ~/re/ena/work/aot/*.dll; do cp "$proj/HybridCLRData/AssembliesPostIl2CppStrip/Android/$(basename "$f")" "$f" || exit 1; done
ls -la "$proj/Builds/bbq.apk"
