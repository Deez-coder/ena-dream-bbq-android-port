# BBQ Port: ENA: Dream BBQ on Android

An unofficial native Android port of *ENA: Dream BBQ*, built on your phone from **your own copy** of the game.

This repository contains only original code: the launcher, the touch controls, the converter that turns the PC game's
files into something a phone can run, our own versions of the game's shaders, and the speed-ups that make it playable on
weaker phones. **It contains no game code, art, sound or other game content, and the app ships none.** You need the
Steam version of the game to use it.

> **Closed beta.** The port is at 1.0.0 beta 1 and only a few people are testing it. There is no public download yet.
> The start of the game has been played; later levels have only been visited, so expect bugs there.

## What it does

- Runs the PC game's own scripts and content natively on Android (arm64). It is not an emulator or a stream.
- Sets the game up on the phone itself. No PC is needed once the game's folder has been copied over. The set-up can be
  stopped and carries on later, and it can delete the original files as it goes to save space.
- Touch controls with a layout editor: move and resize every button, opacity, camera sensitivity, fixed joystick, auto-run.
- Graphics options: 3D resolution, shadows, frame rate limit, lighter cutscene videos, Vulkan or OpenGL ES, and a
  performance overlay.
- Draws only what you can see: things behind walls, empty layers and unseen characters cost as little as possible.
- A Help page with a picture test and a report you can share. Nothing is ever sent by itself.

Game controller support is built in, but has not been tried on a phone yet.

## How it runs so far

| Phone | Result |
| --- | --- |
| Galaxy S24 Ultra (Snapdragon 8 Gen 3) | Runs at a steady 60 fps in the levels measured. |
| Galaxy A14 (4 GB) | 30 fps or more in 8 of 11 levels, standing still, with 3D resolution at 50 % (build 7). The other three are being worked on. |

## Requirements

- Your own Steam copy of *ENA: Dream BBQ* for Windows.
- A 64-bit (arm64) phone with Android 8.0 or newer.
- Free space for the game's data folder (about 4 GB) plus 6 GB, or plus 3 GB with "Delete the game files as it goes".

## Installing

There is no public build yet. When there is one:

1. Copy the folder `ENA-4-DreamBBQ_Data` from the game's folder on your PC to your phone.
2. Install the app, open it, choose that folder and start the set-up. It takes about 15 minutes on a fast phone and much
   longer on slow ones, so keep the phone on a charger.
3. Press **Play**.

Install updates over the old version. Uninstalling deletes the converted game and your saves.

## Known gaps

- Not played through from start to end yet.
- Coloured outlines and some reflections are missing.
- The paid Supporter Edition is locked. Support is planned, with a proper check that you own it.

## Repository layout

| Folder | What is in it |
| --- | --- |
| `unity/Assets/Boot/` | The app's compiled code: loads the game, touch controls, sound bridge, hiding, frame pacing, logs. |
| `unity/Assets/Launcher/` | The launcher and the set-up service (Java). |
| `unity/Assets/Shaders/` | Our versions of the game's shaders, written for phones. |
| `unity/Assets/Editor/` | Build scripts for Unity. |
| `converter/` | Turns the game's files into Android ones: textures to ASTC, references, sound banks, wall shapes. Runs on the phone (.NET 8 NativeAOT) and on a PC. |
| `tools/stage/` | Adjusts the player's own copy of the game's scripts for Android, on the player's device. |
| `tools/hide/` | Works out what is hidden behind walls (C++). |
| `tools/` | Build, signing, test and measuring scripts. |
| `docs/` | What we learned about the game, decisions, and notes for testers. Start at [docs/README.md](docs/README.md). |

## Building from source

The app is a Unity 2021.3.45f2 project using [HybridCLR](https://github.com/focus-creative-games/hybridclr) 8.15.0 to run
the game's own scripts. You also need the .NET 8 SDK, an Android NDK as new as the one in Unity 2022.3 (for the converter),
[astcenc](https://github.com/ARM-software/astc-encoder) 5.7.1, and FMOD Engine 2.02.22 for Android from fmod.com, which
may not be included here. The scripts are written for Git Bash on Windows.

Honest note: the scripts expect a private work folder (`~/re/ena`) with files made from your own copy of the game, and some
steps for filling it aren't written down yet. Building the APK from this repository alone is not a one-step process.
`tools/pack-play-android.sh` and `tools/build-app.sh` show the order of things.

## Credits

- **Port:** [Deez-coder](https://github.com/Deez-coder)
- **Engineering:** Claude, an AI model by [Anthropic](https://www.anthropic.com), wrote much of the port's code with Deez-coder.
- **App icon:** drawn by a friend of Deez-coder.
- **Testers:** thank you to everyone who tries the early builds and sends reports.
- **The game:** *ENA: Dream BBQ* by Joel G and the ENA Team. It is [free on Steam](https://store.steampowered.com/app/2134320/); the
  Supporter Edition there is the way to support them.

### Third-party code

- Sound: made with FMOD Studio by Firelight Technologies Pty Ltd.
- [HybridCLR](https://github.com/focus-creative-games/hybridclr), [AssetsTools.NET](https://github.com/nesrak1/AssetsTools.NET),
  [Mono.Cecil](https://github.com/jbevain/cecil), [AssetRipper.TextureDecoder](https://github.com/AssetRipper/TextureDecoder),
  Newtonsoft.Json and .NET (all MIT).
- [astcenc](https://github.com/ARM-software/astc-encoder) by Arm Limited (Apache-2.0).
- The path functions in `Paths.cs` follow [Path Creator](https://github.com/SebLague/Path-Creator) by Sebastian Lague (MIT).
- Simplex noise in the shaders by Ashima Arts and Stefan Gustavson (MIT).
- The launcher's look comes from [SMO Android Port](https://github.com/Deez-coder/SMO-android-port) (GPL-3.0-or-later).
- Made with Unity. Unity is a trademark of Unity Technologies.

## Legal

BBQ Port is a fan project. It is not made, supported or endorsed by the makers of *ENA: Dream BBQ*. The game and all related
names, art and content belong to their owners. This project distributes no game files.

## Licence

BBQ Port's own code is licensed under the GNU General Public License v3.0 or later, see [LICENSE](LICENSE). The app icon
(`unity/Assets/Icon`) is not covered by it and belongs to its artist.
