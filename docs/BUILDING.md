# Building

You need your own copy of the game: the build reads its scripts and settings, but nothing of the game ends up in the app.

> These steps are written down from the scripts and haven't been tried on an empty PC yet. If something is missing, please open an issue.

## What you need

- Windows with Git Bash, and Python 3 with UnityPy
- Unity **2021.3.45f2** with Android support, and Unity Hub running while you build
- The Android NDK of Unity 2022.3 (`phone-libs.sh` looks for 2022.3.62f3; set `NDK_BIN` for another)
- .NET 8 SDK, Android SDK build tools in `~/Tools/android-sdk`, and [zig](https://ziglang.org) for the libraries that run on the PC
- [astcenc](https://github.com/ARM-software/astc-encoder) 5.7.1, as source
- FMOD Engine **2.02.22** for Android, from [fmod.com](https://www.fmod.com) (free account, read their licence)
- `classdata.tpk` from [UABEA](https://github.com/nesrak1/UABEA)
- About 5 GB of free memory while Unity builds

The game is expected at `C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ`. Some scripts have that path written in.

## The work folder

Everything private or built lives in `~/re/ena`, outside this repository. It holds game files, so never publish it.

| Folder | What |
|---|---|
| `unity`, `unity-win` | The Unity projects for the app and the PC viewer. The scripts copy `unity/Assets` and `unity/Packages` into them |
| `bin/convert`, `bin/stage` | The converter and the script step, built for the PC |
| `tools/astcenc` | astcenc's source |
| `work/kit` | Our shaders for the phone, and `classdata.tpk` |
| `work/game`, `work/game-phone` | The game's scripts, adjusted |
| `notes` | Logs |

## Once

Run from the repository, in Git Bash. `D` is the game's data folder and `W` the work folder:

```bash
D="C:/Program Files (x86)/Steam/steamapps/common/ENA Dream BBQ/ENA-4-DreamBBQ_Data"
W="$(cygpath -m ~/re/ena/work)"
mkdir -p ~/re/ena/{bin,notes,tools} ~/re/ena/work/{kit,kit-win,game}
```

1. Create two empty Unity 2021.3.45f2 projects at `~/re/ena/unity` and `~/re/ena/unity-win`, then copy this repository's `unity/Assets` and `unity/Packages` into both.
2. In each project, run `EnaPort.Build.Install` once (Unity's `-batchmode -quit -executeMethod`). It installs HybridCLR.
3. Build the two PC tools:
   ```bash
   dotnet build converter -c Release -o ~/re/ena/bin/convert
   dotnet build tools/stage -c Release -o ~/re/ena/bin/stage
   ```
4. Put `classdata.tpk` into `work/kit` and `work/kit-win`, and copy `tools/hot-assemblies.txt` to `work/game/list.txt`.
5. Read the game's settings and the shader versions it uses:
   ```bash
   L=level0,level1,level2,level3,level4,level5,level6,level7,level8,level9,level10,level11
   dotnet ~/re/ena/bin/convert/ena-convert.dll settings "$D" "$W/kit/classdata.tpk" "$W/settings.txt"
   dotnet ~/re/ena/bin/convert/ena-convert.dll keywords "$D" "$W/kit/classdata.tpk" $L "$W/keywords.txt"
   ```
6. Clone astcenc 5.7.1 into `~/re/ena/tools/astcenc`, and build it for the PC with `tools/astcenc-win.sh ~/re/ena/tools/astcenc`.
7. Put FMOD into the project: `tools/sound/libs.sh fmod <folder with FMOD's Android files>`.
8. Build the PC viewer: `tools/viewer-pc.sh`. The app's build also takes our compiled code from it.

## The app

```bash
tools/pack-play-android.sh
```

It builds the shaders, converts the game's data for tests, adjusts the scripts, and then runs `tools/build-app.sh`, which leaves the app at
`~/re/ena/unity/Builds/bbq.apk`. If you changed `unity/Assets/Boot`, let Unity compile the PC viewer again first; the build stops if that code is older than its source.

`tools/build-app.sh` alone is enough when only the app's own code changed.

## A release

1. `tools/release.sh` keeps the app and its symbols, checks that no file of the game is inside, and removes the PC's account name.
2. `tools/sign.ps1 <release>` signs it. The first run makes a key in `keys/`: back that folder up and never share it. Without it, no later version installs over the old one.
3. `python tools/share-texts.py <release> "<shown name>"` writes a readme and `THIRD-PARTY.txt`. Hand that one out with the app: the licences ask for it.

## Testing on the PC

`tools/play-pc.sh <folder> <Scene>` runs the game's scripts in the Windows viewer, hidden and silent. The comments at the top of each script in `tools` say what it does.
