# ENA: Dream BBQ, Android port: docs

Unofficial native Android (arm64) port, built on the phone from the player's **own** Steam copy. No game code, art,
sound or binaries go in this folder. Private workspace (never published): `~/re/ena/`.

| File | What |
|---|---|
| [GUIDE.md](GUIDE.md) | For players: setting up, controls, slow phones, reporting a problem |
| [BUILDING.md](BUILDING.md) | How the app is built |
| [KNOWLEDGE.md](KNOWLEDGE.md) | Confirmed facts about the game |
| [DECISIONS.md](DECISIONS.md) | Why it is made this way |
| [CHIPSETS.md](CHIPSETS.md) | What could go wrong on chips we haven't tried |
| [BUTTONS.md](BUTTONS.md) | Touch buttons to draw, and inputs still missing |
| [THIRD-PARTY.md](THIRD-PARTY.md) | Software by others |
| [BUILDS.txt](BUILDS.txt) | Every build with its number |

`?` marks what isn't confirmed. Some notes name `STATUS.md`: that is the private work log, which holds testers' reports and stays out of the repository.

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
| `tools/music` | Repacks music so that it takes less work to play (C++) |
| `tools` | Build, signing, test and measuring scripts |

## Building
See [BUILDING.md](BUILDING.md).
