# ENA: Dream BBQ, Android port: docs

Unofficial native Android (arm64) port, built on the phone from the player's **own** Steam copy. No game code, art,
sound or binaries go in this folder. Private workspace (never published): `~/re/ena/`.

| File | What |
|---|---|
| BUTTONS.md | Touch buttons to draw, and inputs still missing |
| BUILDS.txt | Every build with its number |
| THIRD-PARTY.md | Software by others |
| TESTERS.md | Notes for people who try the playtest build  |
| KNOWLEDGE.md | Confirmed facts about the game |
| DECISIONS.md | Route and alternatives |
| CHIPSETS.md | What could go wrong on chips we haven't tried, and which phones to look for |

The day-to-day work log (STATUS.md) stays out of the repository: it holds testers' private reports.

Target: Steam app 2134320, depot 2134322, build 18336138, game version `v1.1.0-f2-2025.05.04-steam`.
`JoelG.ENA4.dll` sha256 `a5605564...811e0cfb`; `globalgamemanagers` sha256 `b9e957ab...1fc010bad`.

## Where the code is
| Folder | What is in it |
|---|---|
| `unity/Assets/Boot` | The app's compiled code: loads the game, touch controls, sound, hiding, frame pacing, logs |
| `unity/Assets/Launcher` | The launcher and the set-up service (Java) |
| `unity/Assets/Shaders` | Our versions of the game's shaders |
| `converter` | Turns the game's files into Android ones, on the phone or a PC |
| `tools/stage` | Adjusts the player's own copy of the game's scripts for Android |
| `tools/hide` | Works out what is hidden behind walls (C++) |
| `tools/thin` | Makes simpler versions of heavy models, shown far away (C++) |
| `tools` | Build, signing, test and measuring scripts |

## Building
Unity 2021.3.45f2 with HybridCLR 8.15.0, the .NET 8 SDK, the Android NDK of Unity 2022.3, astcenc 5.7.1, FMOD Engine 2.02.22 for Android (from fmod.com), and Git Bash on Windows.
The scripts expect a private work folder (`~/re/ena`) made from your own copy of the game, and not every step for filling it is written down yet, so this repository alone doesn't build the app.
`tools/pack-play-android.sh` and `tools/build-app.sh` show the order.
