# BBQ Port

An unofficial Android port of *ENA: Dream BBQ*. It runs natively on your phone, built from **your own Steam copy** of the
game (it's [free](https://store.steampowered.com/app/2134320/)). There are no game files in this repo or in the app.

**[Download](https://github.com/Deez-coder/ena-dream-bbq-android-port/releases)** · [Guide](docs/GUIDE.md) · [What's new](CHANGELOG.md)

## Features

- Sets itself up on your phone, no PC needed once the game is copied over
- Touch controls you can move and resize, and controller support
- Graphics options for weaker phones, and a performance overlay
- Adds the Supporter Edition extras if you own them

## What you need

- *ENA: Dream BBQ* from Steam
- A 64-bit phone with Android 8 or newer
- Enough free space:

| | Total space on your phone |
|---|---|
| The game files copied from your PC | about 4 GB |
| Setting up, game files kept | about 10 GB |
| Setting up with "Delete the game files as it goes" | about 7 GB |
| When it's done and the game files are deleted | about 5 GB |

The set-up numbers already include the game files. Once it's done you can delete the copied folder yourself. The
Supporter Edition extras take about 0.7 GB more.

## How to install

1. Copy the whole `ENA Dream BBQ` folder from your PC to your phone.
2. Install the app, pick that folder and start the set-up. It takes from 15 minutes to over an hour.
3. Press **Play**.

Install updates over the old version. **Uninstalling deletes your saves.**

Game slow, phone hot, or something not working? See the [guide](docs/GUIDE.md).

## Known problems

The game has been finished on a phone, but you may still run into bugs.

- Shiny floors and surfaces don't mirror their surroundings in four levels
- Some levels are slow on weak phones

## Credits

- **Port:** [Deez-coder](https://github.com/Deez-coder)
- **Code:** Claude by [Anthropic](https://www.anthropic.com), together with Deez-coder
- **App icon:** alpha (`privatealpha` on Discord)
- **Testers:** thank you to everyone who tried the early builds
- **The game:** Joel G and the ENA Team

Made with Unity and FMOD Studio by Firelight Technologies Pty Ltd. Other software used is listed in
[THIRD-PARTY.md](docs/THIRD-PARTY.md).

## For developers

Start with the [docs](docs/README.md) and [how to build it](docs/BUILDING.md).

## Licence

The code is under [GPL-3.0 or later](LICENSE). The app icon belongs to alpha. This is a fan project, not made or endorsed by the
makers of the game.
