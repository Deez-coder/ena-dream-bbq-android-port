#!/usr/bin/env bash
# Builds our shaders and the empty templates for the converter into ~/re/ena/work/kit. Unity Hub must be running. Usage: tools/kit.sh <Scene,Scene> [win]  (after "ena-convert keywords ... work/keywords.txt")
here="$(cd "$(dirname "$0")/.." && pwd)"; proj=~/re/ena/unity; t=Android; k=kit; [ "$2" = win ] && { proj=~/re/ena/unity-win; t=Win64; k=kit-win; }; W="$(cygpath -m ~/re/ena/work)"; log=~/re/ena/notes/$k.log; mkdir -p "$W/$k"
cp -r "$here/unity/Assets" "$here/unity/Packages" "$proj/" || exit 1; tr -d '\r' < "$W/keywords.txt" > "$W/keywords-lf.txt"
# TextMeshPro keeps its shaders in a package inside its package: put only those into the private project
T="$(ls -d "$proj"/Library/PackageCache/com.unity.textmeshpro@*/ | head -1)Package Resources/TMP Essential Resources.unitypackage"; S="$proj/Assets/TextMeshPro/Shaders"
if [ ! -d "$S" ]; then X="$(mktemp -d)"; tar xzf "$T" -C "$X" && mkdir -p "$S"; for d in "$X"/*/; do n="$(head -1 "$d/pathname" | tr -d '\r')"; case "$n" in *.shader|*.cginc|*.hlsl) cp "$d/asset" "$S/$(basename "$n")";; esac; done; echo "text shaders: $(ls "$S" | wc -l)"; fi
"/c/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Unity.exe" -batchmode -nographics -quit -buildTarget $t -projectPath "$(cygpath -w $proj)" -executeMethod EnaPort.Kit.Build -keywords "$W/keywords-lf.txt" -scenes "$1" -out "$W/$k" -logFile "$(cygpath -w $log)"; echo "kit: exit $?"
grep -nE "error CS|^ENA|Exception:|Shader error|Shader warning in 'EnaPort|No valid" "$log" | cut -c1-300 | sort -u -t: -k2 | head -40; ls -la "$W/$k"
! grep -qE "Shader error in .EnaPort|error CS" "$log"   # fails when one of our shaders does not compile
