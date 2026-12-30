#!/usr/bin/env bash
# Puts the sound libraries into the private Unity project, before tools/build-app.sh. Nothing of FMOD may ever get into this folder (Documents/BBQ).
# Usage: tools/sound/libs.sh standin          our silent stand-in, for the test (tools/sound/build.sh android makes it)
#        tools/sound/libs.sh fmod <folder>    FMOD's own files: any folder that holds fmod.jar and arm64-v8a/libfmod.so and arm64-v8a/libfmodstudio.so, however deep
#        tools/sound/libs.sh off              take them out again (only what this script put there)
P="${PROJ:-$HOME/re/ena/unity}/Assets/Plugins/Android"; L=$P/libs/arm64-v8a; S=~/re/ena/work/sound-check/android-libs/arm64-v8a
[ -d "${PROJ:-$HOME/re/ena/unity}/Assets" ] || { echo "no Unity project"; exit 1; }
out() { rm -f "$P/fmod.jar" "$P/fmod.jar.meta" "$L"/libfmod.so "$L"/libfmod.so.meta "$L"/libfmodstudio.so "$L"/libfmodstudio.so.meta; }
one() { local f; f=$(find "$1" -type f -path "*$2" | head -2); [ "$(echo "$f" | grep -c .)" = 1 ] || { echo "need exactly one $2 in $1, found: ${f:-none}" >&2; exit 1; }; echo "$f"; }
case "$1" in
off) out; echo "sound libraries taken out";;
standin) [ -f $S/libfmodstudio.so ] || { echo "first: tools/sound/build.sh android"; exit 1; }; out; mkdir -p "$L"; cp $S/libfmod.so $S/libfmodstudio.so "$L/" && echo "stand-in is in";;
fmod) [ -d "$2" ] || { echo "which folder?"; exit 1; }; a=$(one "$2" /fmod.jar) && b=$(one "$2" /arm64-v8a/libfmod.so) && c=$(one "$2" /arm64-v8a/libfmodstudio.so) || exit 1
  grep -aq EnaStandIn "$b" && { echo "that is our stand-in, not FMOD"; exit 1; }; out; mkdir -p "$L"; cp "$a" "$P/" && cp "$b" "$c" "$L/" && echo "FMOD is in";;
*) sed -n 3,5p "$0"; exit 2;; esac
