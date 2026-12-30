#!/bin/bash
# The "what hides what" part (hide.cpp): for Android into the Unity project, with "pc" beside the PC viewer's plug-ins.
cd "$(dirname "$0")"; N="C:/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Data"; F="-w -O3 -ffast-math -std=c++17 -shared"
if [ "$1" = pc ]; then O="$(cygpath -m ~/re/ena/unity-win/Builds/viewer_Data/Plugins/x86_64)/hide.dll"; [ "$O" -nt hide.cpp ] || ~/AppData/Local/Microsoft/WinGet/Packages/zig.zig_Microsoft.Winget.Source_8wekyb3d8bbwe/zig-x86_64-windows-0.16.0/zig c++ $F -target x86_64-windows-gnu -mcpu=x86_64_v3 hide.cpp -o "$O" || exit 1; ls -la "$O"; exit; fi
O="$(cygpath -m ~/re/ena/unity)/Assets/Plugins/Android/libs/arm64-v8a"; mkdir -p "$O"; [ "$O/libhide.so" -nt hide.cpp ] && exit 0
"$N/PlaybackEngines/AndroidPlayer/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/clang++.exe" --target=aarch64-linux-android26 $F -fPIC -static-libstdc++ -Wl,-z,max-page-size=16384 -Wl,-s hide.cpp -llog -o "$O/libhide.so" && ls -la "$O/libhide.so"
