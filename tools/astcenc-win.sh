#!/usr/bin/env bash
# Builds ARM's ASTC encoder (Apache-2.0) as a Windows library for ena-convert, with zig. Usage: tools/astcenc-win.sh <folder of github.com/ARM-software/astc-encoder, tag 5.7.1>
O=~/re/ena/tools/astcenc-win; mkdir -p "$O"; F=(); for f in "$1"/Source/astcenc*.cpp; do case "$f" in *astcenccli*) ;; *) F+=("$(cygpath -m "$f")");; esac; done
cd "$O" && zig c++ -target x86_64-windows-gnu -shared -std=c++14 -O3 -ffp-contract=fast -mavx2 -mfma -mpopcnt -mf16c -DASTCENC_DYNAMIC_LIBRARY=1 -DASTCENC_SSE=41 -DASTCENC_AVX=2 -DASTCENC_POPCNT=1 -DASTCENC_F16C=1 -DASTCENC_NEON=0 -DASTCENC_SVE=0 -DNDEBUG "${F[@]}" -o astcenc.dll
