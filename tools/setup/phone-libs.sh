#!/usr/bin/env bash
# What the set-up on the phone needs, into the private Unity project: the two converters and ARM's encoder for Android (Assets/Plugins/Android/libs) and the helper files (Assets/StreamingAssets/setup).
# Nothing in it is the game's. Needs the .NET 8 SDK, the NDK of Unity 2022.3 (2021.3's is too old to link .NET 8: no outline atomics), the kit (tools/kit.sh) and in ~/re/ena/tools: astcenc
#   git clone --depth 1 --branch 5.7.1 https://github.com/ARM-software/astc-encoder astcenc
P="$(cd "$(dirname "$0")/../.." && pwd -W)"; R="$(cygpath -m ~/re/ena)"; U="$R/unity/Assets"; L="$U/Plugins/Android/libs/arm64-v8a"; K="$U/StreamingAssets/setup"; A="$R/tools/out/arm64/libastcenc.so"
N="${NDK_BIN:-/c/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Data/PlaybackEngines/AndroidPlayer/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin}"; [ -d "$N" ] || { echo "no NDK at $N (set NDK_BIN)"; exit 1; }
export PATH="$N:$PATH"; mkdir -p "$L" "$(dirname "$A")"; rm -rf "${K:?}"; mkdir -p "$K/ours"
[ -f "$A" ] || (cd "$R/tools/astcenc" && clang++ --target=aarch64-linux-android26 -fPIC -shared -static-libstdc++ -s -std=c++14 -O3 -ffp-contract=fast -fvisibility=hidden -DASTCENC_DYNAMIC_LIBRARY=1 -DASTCENC_NEON=1 -DASTCENC_SVE=0 -DASTCENC_SSE=0 -DASTCENC_AVX=0 -DASTCENC_POPCNT=0 -DASTCENC_F16C=0 $(ls Source/astcenc*.cpp | grep -v astcenccli) -o "$A") || exit 1
for p in Phone PhoneStage; do dotnet publish -c Release -v q "$P/converter/$p" 2>&1 | grep -E " error |rror :" && exit 1; done
bash "$P/tools/hide/build.sh" || exit 1      # what hides what (tools/hide/hide.cpp)
bash "$P/tools/thin/build.sh" || exit 1      # simpler models for far away (tools/thin)
bash "$P/tools/music/build.sh" || exit 1      # music that is lighter to play (tools/music)
BOOT="${BOOT_DLL:-$R/unity-win/Library/ScriptAssemblies/EnaPort.Boot.dll}"      # our compiled code, for the names the scripts ask for; it must be as new as its source
for f in "$P"/unity/Assets/Boot/*.cs; do [ "$f" -nt "$BOOT" ] && { echo "$BOOT is older than $(basename "$f"): compile it first, or set BOOT_DLL"; exit 1; }; done
O=bin/Release/net8.0/linux-bionic-arm64/publish; cp "$P/converter/Phone/$O/ena-convert" "$L/libenaconvert.so" && cp "$P/converter/PhoneStage/$O/ena-stage" "$L/libenastage.so" && cp "$A" "$L/" || exit 1
cp "$BOOT" "$K/ours/EnaPort.Boot.dll" && tr -d '\r' < "$P/tools/hot-assemblies.txt" > "$K/hot-assemblies.txt" && tr -d '\r' < "$P/tools/setup/supporter-files.txt" > "$K/supporter-files.txt" && cp "$R"/work/kit/{classdata.tpk,shaders,shaders.txt} "$R"/work/kit/template-* "$K/" || exit 1
ls -la "$L" | awk 'NR>3 && $9 !~ /meta/ {print $5,$9}'; du -sh "$K"
# the scripts' step as the phone will do it, with these very files: one lost name and every set-up would stop there
G="${ENA_GAME:-C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ}/ENA-4-DreamBBQ_Data/Managed"; T="$(cygpath -m "$(mktemp -d)")"; dotnet run -c Release --project "$P/tools/stage" -- "$G" "$K/hot-assemblies.txt" "$T" "$K/ours" --sound --phone > "$T/log.txt" 2>&1; r=$?
grep -E 'LOST|WRONG|ERROR|DLLs written' "$T/log.txt" | cut -c1-200; [ $r = 0 ] || { echo "the set-up on the phone would fail at the scripts"; exit 1; }
