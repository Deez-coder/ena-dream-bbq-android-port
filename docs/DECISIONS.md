# Decisions

## D1 (proposed 2026-12-26): same engine version, player's own files, no PC needed
Build the app with Unity 2021.3 so level and asset files keep their format (no upgrade of components). The app ships our launcher, converter, shaders and
touch controls. Stock packages (URP, Cinemachine, TextMeshPro, Timeline, Addressables) are compiled to native code in the app; only the game's own DLLs are
loaded at run time from the player's files through HybridCLR, which interprets them.
Converted on the phone: textures to ASTC, platform numbers, shader references. Videos and FMOD banks are copied `?`.
Rejected: Winlator-style emulation (not native, slow); moving to Unity 2022/6 (every component changes format); a PC-built APK (needs a PC per player).

## D2: Supporter Edition stays locked unless ownership is proven
The port must never unlock paid content by itself. Proof (2026-12-30): the 65 bonus files that Steam gives only to owners, all of them and unchanged. No sign-in and no program on the PC.
Rejected: asking Steam for an ownership ticket (a helper on the PC, or signing in on the phone): more work for the player, and not needed.

## D3 (version chosen by the owner 2026-12-26): Unity 2021.3.45f2 with HybridCLR 8.x
Web research, not tested here `?`: 2021.3.45f2 is the last public 2021.3 and has the fix for CVE-2025-59489, which the game's own 2021.3.35f1 lacks. HybridCLR 9 dropped 2021.3, so
the 8.x line is needed (the knowledge base's experience is with 9.1 on 2022.3). To prove in the first test: 45f2 reads 35f1's files unchanged. Fallback: 2021.3.35f1, still downloadable.
Limit: 16 KB memory pages need 2021.3.48f1 or later, which only paid Unity plans get. Such phones would depend on Android's compatibility mode.

## FMOD calls go through compiled code (2026-12-27)
The interpreter hands native functions raw numbers and addresses only; 33 of the 97 functions the game can reach need more (lists, yes/no values, callbacks). So `tools/stage --sound` redirects them all to `EnaPort.SoundNative`. Resonance Audio is left out: no scene, bank or game code uses it.

## The set-up on the phone (2026-12-27)
- **Same C# converter as on the PC**, built as native Android programs: one code path, so results can be compared byte for byte. Rejected: running it inside Unity (its memory counts against the app).
- **Videos with the phone's own H.264 chip**, not a shipped encoder: x264 is slow on a phone and adds a licence question. A clip a phone can't convert stays VP8: it plays, with black where it should be see-through.
- **Two ways to set up, as in the Ori port (the owner's wish, 2026-12-27):** keep the original files (default; the launcher offers to delete them afterwards), or delete each one once its converted copy is stored. Off by default: if a set-up fails for good, the game has to be copied to the phone again. Being stopped is fine, it carries on.

## FMOD
Needs FMOD's Android libraries, version 2.02.22, from fmod.com. They are only inside the app, never in this repository. The app is free and without income, and credits "FMOD Studio" and "Firelight Technologies Pty Ltd", as the licence that came with 2.02.22 asks for non-commercial use (read 2026-12-27).

## D4 (owner, 2026-12-26): audience, phones, DLC
- Public release later, so shareable from the start: only our own code, players bring their own Steam copy.
- Phones: must run well down to low-end with 4 GB. S24 Ultra first, then a low-memory mode. Vulkan first, OpenGL ES as a fallback.
- Supporter Edition: unlocked only by the owner's bonus files (D2).

## D5 (2026-12-26): same way of running the game's code as the released Ori port
The owner asked whether this is a decomp port like Ori. Ori's own docs (its D1, D2, D15): it began as decompiled C# rebuilt with IL2CPP on a PC, and moved to the player's patched DLLs under HybridCLR
because building on the phone without a PC was a must. Same requirement here, so same route. ENA's own scripts are interpreted; Unity and the stock packages are native.
From Ori's measurements (not ENA's): on two mid-range phones the processor was the limit (32-54 fps, main thread 18-27 ms) and interpreted game code counted. So for our low-end goal:
measure script time early, build the interpreter with `-O3` (Ori has done so since its 1.0.2; Unity's default was `-Os`), and move slow parts into our own compiled code.

## D6 (2026-12-28): 60 fps by default, one value per setting
Phones overheat at the game's 120. 60 is set once in the game's own option, not as a second limit of ours; no automatic lowering of quality. The owner wanted the game's options and ours in separate sections, so that they don't conflict:
the first section edits the game's file, the second holds only what the game doesn't offer or doesn't apply.

## Hiding what stands behind walls: worked out while playing (2026-12-29)
Unity's own occlusion data can't be made without the editor's scene, so it is worked out for each picture, as in an earlier port of the owner. The walls' shapes come from a file the converter makes, because most of the game's models can't be read while it runs. It never decides what a player sees: if in doubt a thing is drawn, and without the file everything is. Rejected: leaving out by distance or size (the picture would change).

## Joined streets in squares of 48 m (2026-12-30)
Outworld's market is joined into tiles that are always drawn whole. The converter cuts them into squares, simplifies each, and the app makes one object of what is alike in a square: 26 to 32 % fewer points and no more draws than with whole simpler tiles (PC). Rejected: 32 m (fewer triangles, up to 57 % more draws), 64 m (more triangles than before in one place), squares per tile without joining (three times the draws), only the near tiles (little gained). Costs 38 MB more on the phone.
**Mistake in builds 14 to 21, fixed 2026-12-31**: each square was handed to the hiding check before it had its model, so its box was a point in the middle of the world. Whenever that point was behind a wall the square's houses went, and they stayed away once the point had left the picture (looking up). Found with the test line `turn <s> 4 up`: up to 108,856 of 124,800 points wrong in three places, 242 at most afterwards. Measurements of the market made before the fix may be too good `?`.

## Our own outlines (2026-12-31)
`Outlines.cs`, `Outline.shader`: the people's shapes at half size, blurred in two steps, black around them, only inside the box they fill on the screen. Nobody in view: no pass at all. The original does it at full size over the whole picture. Compared side by side in Lost Village at 1920x1080: the same edge. Two small differences are left: gaps between arm and body are a little darker, thin lines a little softer.
Cost on an S24 Ultra (build 22, `pair <s> back:lines`, five people in front, 100 % resolution): graphics chip 0.70 of 5.31 ms (0.57 to 0.83), main thread about 0.5 of 7.6 (-0.2 to 1.2), 24 draws. Not measured on a weak phone when it was built, so there is a switch (launcher, "Graphics", on unless changed).

## One full check instead of a short one, with fixed dice (2026-12-31)
- The launcher's "Full check" (`Boot/Quick.cs`) covers what only a phone can tell: sound, frame rate limit, coming back, the first town (six views, held against everything drawn; over 6 % is marked "LOOKS WRONG"), and the outlines on and off in Lost Village and Rainbow Road.
- **The game rolls dice per save** (`SaveRandomizer`, `SaveFileData.saveHash`): Rainbow Road comes with a crowd or with a performance instead. The tests' own save was new each time, so the same test showed different scenes. Now it gets the number 2 (`Tour.Dice`): crowd in 4 of 4 runs on the PC, with 1 none. Picture tests from before build 23 may differ in what was on the road.
- Measured with it on a Galaxy S24 Ultra (build 23, 60 fps limit, 12 s each): outlines cost the graphics chip about 0.5 ms in Lost Village (5.2 against 4.7) and 0.5 to 0.9 ms on Rainbow Road (6.8 and 6.4 against 5.9). The whole check took 5.5 minutes there.
- On a Galaxy A14 (Mali-G52, 3D 50 %, 41 C): outlines on 33.4 and 33.5 fps, off 35.7 and 33.2 in Lost Village; on 41.7 and 34.1, off 33.1 on Rainbow Road. So at most about 2 fps, within what the runs differ by themselves: they stay on by default.
