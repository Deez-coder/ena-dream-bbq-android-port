#!/bin/bash
# The part that makes models simpler (thin.cpp and meshoptimizer): for Android into the Unity project, with "pc" for the converter on Windows (name it in THIN).
cd "$(dirname "$0")"; S="thin.cpp meshoptimizer/simplifier.cpp meshoptimizer/allocator.cpp"; F="-w -O3 -std=c++17 -shared -fvisibility=hidden"; new() { [ -f "$1" ] && [ -z "$(find . -newer "$1" \( -name '*.cpp' -o -name '*.h' \))" ]; }
if [ "$1" = pc ]; then O="$(cygpath -m ~/re/ena/tools/out)/thin.dll"; new "$O" || ~/AppData/Local/Microsoft/WinGet/Packages/zig.zig_Microsoft.Winget.Source_8wekyb3d8bbwe/zig-x86_64-windows-0.16.0/zig c++ $F -target x86_64-windows-gnu $S -o "$O" || exit 1; ls -la "$O"; exit; fi
N="C:/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Data/PlaybackEngines/AndroidPlayer/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/clang++.exe"; O="$(cygpath -m ~/re/ena/unity)/Assets/Plugins/Android/libs/arm64-v8a"; mkdir -p "$O"; new "$O/libthin.so" && exit 0
"$N" --target=aarch64-linux-android26 $F -fPIC -static-libstdc++ -Wl,-z,max-page-size=16384 -Wl,-s $S -o "$O/libthin.so" && ls -la "$O/libthin.so"
