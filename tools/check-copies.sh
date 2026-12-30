#!/usr/bin/env bash
# Screens.cs lists which of our shaders read the camera's depth or picture copy. A shader missing there would lose its effect without any error, so compare the list with the files.
cd "$(dirname "$0")/../unity/Assets" || exit 1; bad=0
for f in Shaders/*.shader; do n=$(sed -nE 's/^Shader "EnaPort\/([^"]+)".*/\1/p' "$f"); for k in 'SampleSceneDepth|LoadSceneDepth|_CameraDepthTexture|DepthBehind:s_Depth' 'SampleSceneColor|_CameraOpaqueTexture:s_Picture'; do
  grep -qE "${k%%:*}" "$f" && u=1 || u=0; sed -nE "s/.*${k##*:} = new HashSet<string> \{([^}]*)\}.*/\1/p" Boot/Screens.cs | grep -q "\"$n\"" && l=1 || l=0
  [ $u = $l ] || { echo "WRONG: $n (${k##*:}) used $u listed $l"; bad=1; }; done; done
[ $bad = 0 ] && echo "list and shaders agree"; exit $bad
