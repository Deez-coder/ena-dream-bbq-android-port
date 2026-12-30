#!/usr/bin/env bash
# Builds the silent stand-in library and the check, and runs the check on the PC under Unity's Mono (no editor). Usage: tools/sound/build.sh [android]   (android = also build both .so files and lay out a test set for the phone)
cd "$(dirname "$0")/../.." || exit 1; R="$(cygpath -m ~/re/ena)"; O=$R/work/sound-check; U="C:/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Data"; G="C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"
V=$R/unity-win/Library/ScriptAssemblies; M=$R/unity-win/Builds/viewer_Data/Managed; mkdir -p $O/{boot,pc,obj}; CSC="$(ls -d "/c/Program Files/dotnet/sdk/"*/Roslyn/bincore/csc.dll | tail -1)"; csc() { nice dotnet "$(cygpath -m "$CSC")" -nologo -noconfig -nostdlib -langversion:9 -deterministic -optimize+ -nowarn:1701,1702 "$@" || exit 1; }
nice zig cc -target x86_64-windows-gnu -shared -O2 -Wall -DCORE -DSTUDIO tools/sound/standin/standin.c -o $O/pc/fmodstudio.dll || exit 1
# our compiled code (all of unity/Assets/Boot) against the libraries of the Windows player; refs = every library it can name
refs() { for f in $M/{mscorlib,System,System.Core,netstandard}.dll $M/UnityEngine*.dll $M/Unity.RenderPipelines.*.dll $M/Unity.TextMeshPro.dll; do echo "-r:$f"; done | sort -u; }
csc -target:library -out:$O/boot/EnaPort.Boot.dll -define:UNITY_2021_3,UNITY_STANDALONE_WIN,UNITY_STANDALONE $(refs) -r:$V/HybridCLR.Runtime.dll unity/Assets/Boot/*.cs
# the other libraries are found in the game's own folder
nice dotnet $R/bin/stage-sound/stage.dll "$G/Managed" tools/hot-assemblies.txt $O/game $O/boot --sound > $O/stage.txt; r=$?; grep -E "sound|ERROR|LOST|errors|DLLs" $O/stage.txt; [ $r = 0 ] || exit 1
csc -target:library -out:$O/game/SoundCheck.dll -r:$M/mscorlib.dll -r:$M/System.dll -r:$M/System.Core.dll -r:$O/game/FMODUnity.dll tools/sound/check/SoundCheck.cs
csc -target:exe -out:$O/pc/Host.exe -r:$M/mscorlib.dll -r:$O/game/SoundCheck.dll tools/sound/check/Host.cs
nice zig cc -target x86_64-windows-gnu -O2 tools/sound/check/mono64.c -o $O/pc/mono64.exe || exit 1
cp $O/game/{SoundCheck,FMODUnity}.dll $O/boot/EnaPort.Boot.dll $O/pc/
B=$R/unity-win/Builds/MonoBleedingEdge; (cd $O/pc && ./mono64.exe $B/EmbedRuntime/mono-2.0-bdwgc.dll "$O/pc;$M" $B/etc Host.exe); r=$?; [ $r = 0 ] || exit $r
[ "$1" = android ] || exit 0
# ---- Android: both stand-in libraries, our compiled code with its Android half (only to see that it compiles), and the test set of DLLs. No Unity, no phone.
N="$U/PlaybackEngines/AndroidPlayer/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin"; A=$O/android-libs/arm64-v8a; mkdir -p $A
cc() { nice "$N/clang.exe" --target=aarch64-linux-android26 -shared -fPIC -O2 -Wall -fvisibility=hidden -Wl,-z,max-page-size=16384 -Wl,--no-undefined "$@" || exit 1; }
cc -DCORE tools/sound/standin/standin.c -Wl,-soname,libfmod.so -o $A/libfmod.so
cc -DSTUDIO tools/sound/standin/standin.c -L$A -lfmod -Wl,-soname,libfmodstudio.so -o $A/libfmodstudio.so
# every function our bridge asks for must be in the right one of the two
for x in Core:libfmod Studio:libfmodstudio; do "$N/llvm-readelf.exe" --dyn-syms $A/${x#*:}.so | awk '$7!="UND"{print $8}' | tr -d '\r' | sort -u > $O/obj/have.txt
  grep -hoE "DllImport\(${x%:*}[^)]*\)\].*extern [A-Za-z]+ [A-Za-z0-9_]+" unity/Assets/Boot/Sound*.cs | sed -E 's/.*EntryPoint = "([^"]+)".*/\1/; s/.* //' | sort -u > $O/obj/want.txt
  echo "${x#*:}.so: $(wc -l < $O/obj/want.txt) functions asked for, missing: $(comm -23 $O/obj/want.txt $O/obj/have.txt | wc -l) $(comm -23 $O/obj/want.txt $O/obj/have.txt | head -5 | tr '\n' ' ')"; done
D="$U/PlaybackEngines/AndroidPlayer/Variations/il2cpp/Managed"; mkdir -p $O/boot-android
csc -target:library -out:$O/boot-android/EnaPort.Boot.dll -define:UNITY_2021_3,UNITY_ANDROID,ENABLE_IL2CPP $(for f in $M/{mscorlib,System,System.Core,netstandard}.dll "$D"/UnityEngine*.dll $M/UnityEngine.UI.dll $M/Unity.RenderPipelines.*.dll $M/Unity.TextMeshPro.dll; do echo "-r:$(echo "$f" | sed 's#C:/Program Files/#C:/PROGRA~1/#')"; done) -r:$V/HybridCLR.Runtime.dll unity/Assets/Boot/*.cs ; [ -f $O/boot-android/EnaPort.Boot.dll ] && echo "Android half compiles"
for k in standin real; do T=$R/work/sound-phone-$k; nice dotnet $R/bin/stage-sound/stage.dll "$G/Managed" tools/hot-assemblies.txt $T $O/boot --sound --phone > $O/stage-$k.txt || { tail -5 $O/stage-$k.txt; exit 1; }; grep -E "^sound|DLLs" $O/stage-$k.txt; cp $R/work/game/list.txt $T/; done
T=$R/work/sound-phone-standin; cp $O/game/SoundCheck.dll $T/ && { grep -qx SoundCheck $T/list.txt || printf '\nSoundCheck\n' >> $T/list.txt; }; sed -i '/^\s*$/d' $T/list.txt; echo "test set: $T ($(wc -l < $T/list.txt) names, $(ls $T/*.dll | wc -l) DLLs)"
