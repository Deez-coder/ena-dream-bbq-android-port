#!/bin/bash
# The part that repacks music (music.cpp): for Android into the Unity project, with "pc" a program for Windows.
cd "$(dirname "$0")"; S="music.cpp"; F="-w -O3 -std=c++17 -fvisibility=hidden"; new() { [ -f "$1" ] && [ -z "$(find . -newer "$1" \( -name '*.cpp' -o -name '*.h' \))" ]; }
if [ "$1" = pc ]; then O="$(cygpath -m ~/re/ena/tools/out)/music.exe"; new "$O" || ~/AppData/Local/Microsoft/WinGet/Packages/zig.zig_Microsoft.Winget.Source_8wekyb3d8bbwe/zig-x86_64-windows-0.16.0/zig c++ $F -target x86_64-windows-gnu $S -o "$O" || exit 1; ls -la "$O"; exit; fi
N="C:/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Data/PlaybackEngines/AndroidPlayer/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/clang++.exe"; O="$(cygpath -m ~/re/ena/unity)/Assets/Plugins/Android/libs/arm64-v8a"; mkdir -p "$O"; new "$O/libmusic.so" && exit 0
"$N" --target=aarch64-linux-android26 $F -shared -fPIC -static-libstdc++ -Wl,-z,max-page-size=16384 -Wl,-s $S -o "$O/libmusic.so" && ls -la "$O/libmusic.so"
