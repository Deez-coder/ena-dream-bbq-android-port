# Knowledge (build 18336138)

How confirmed: reading the files with UnityPy 1.25.4 (`~/re/ena/notes/census.py`, `c2.py`) and ilspycmd 9.1. `?` = not confirmed.

## Engine and code
- Unity **2021.3.35f1**, Mono, URP 12, linear colour. PC runs D3D11 only (shader platform 4).
- Own code: `JoelG.ENA4.dll`, 640 files, about 60,000 decompiled lines; 148 `Update`, 40 `LateUpdate`, 11 `FixedUpdate`, 1 `OnGUI` methods.
- Middleware: FMOD Studio **2.02.22** with Resonance Audio, Rewired, Yarn Spinner, Cinemachine, Timeline, TextMeshPro, DOTween Pro,
  Text Animator, Addressables 1.19.19, Kronnect SSR, UnityFx.Outline, ProBuilder, Newtonsoft.Json, Steamworks.NET.
- Native Windows plug-ins needing an Android answer: fmodstudio, resonanceaudio, steam_api64, Rewired (2), Burst output.
- No Denuvo-style protection seen by eye `?` (no scan with DIE). Steam use: achievements, cloud saves, DLC check, relaunch through Steam.

## Content
- 12 scenes: Boot, Outworld, Menu, Hub, USBright, USDark, PurgeON, Core, LostVillage, RainbowRoad, Bathroom, D1Grey.
- 4.0 GB, of which **2,595 MB is 95 VP8 WebM videos** (341 MB of that are the game's own 720p `_LQ` versions; the game has a quality setting).
  90 of 95 carry the tag `alpha_mode=1`, in capital or small letters (see-through video); 3 have Opus sound, which Unity refuses on PC too (log line "Unsupported codec").
- Textures: 954, about 515 MB (BC7, DXT1/5, crunched DXT, RGBA32). 1,089 meshes. No lightmaps. 4 real-time lights in the whole game.
- 121 shaders, about 4,850 variants; 1,922 of them are URP's UberPost. Most of the rest are URP/TMP/Unity stock or small unlit Shader Graphs.
- Biggest scenes by objects: Outworld (4,690 mesh renderers), USBright (2,470 + 339 skinned), D1Grey (1,771 + 275).
- Custom render passes: Blit, CRT, CustomSkybox, LanternLighting, MotionBlur, PixelEffect, RenderLayer, SSR, outlines, radial lighting; 5 compute shaders.

## Input
- All through Rewired player 0 by action number (0/1 move, 2 jump, 5 interact, 12 sprint, 13 focus, 14 crouch, 42 look modifier).
- Phone dialling reads the number keys directly (`PlayerPhoneDial`): needs an on-screen keypad.
- The game has options for sprint/crouch toggle, simpler quick-time events, frame limit, render scale.

## Saves
- `saves/steam/<id>/save_N.dat` with Steam, `saves/global/save_N.dat` without, encrypted by the game's own class. The PC and the port run the same code, so files should carry over `?`.

## Supporter Edition (paid DLC, app 3416090)
- **Owners have a folder `SupporterEdition`** beside the data folder: 65 files, 99 MB. The bundle with the videos and pictures (`supportercontent…bundle`, 469 MB) is in everybody's copy and proves nothing.
- **Check** (`Bonus.java`): sizes and SHA-256 of all 65 (`tools/setup/supporter-files.txt`), whatever their names. Only then the set-up converts the extras and leaves `supporter.txt` in the app's private folder.
- **The game asks one question** (`DLCOwnership.OwnsContent`). `tools/stage` step 3b sends it to `EnaPort.Supporter`, which looks for that note. "View Bonus Files" opens the phone's file manager.
- **Bundle** (`converter/Bundle.cs`): LZ4 blocks of 128 KB, read one at a time. 66 VP8 videos (43,157 pictures, 65 plain, 1 see-through) and 138 pictures. The game loads all pictures with its main menu, so they get a lighter setting: 95 MB instead of 213, lowest 36 dB, middle 43 dB.
- Four videos carry Vorbis sound and one an empty Opus track. The game's window for them has sound output off, so the sound is dropped.
- The game's catalog names the bundle for everybody. Adding the extras later therefore changes nothing else: one new file and the note.
- Collectables (`SupporterCollectableHider`, 14 in level files 1, 4, 5, 8, 9, 10) are removed at the start of a level for non-owners.
- A full-screen video can only be left by key. Our MENU button appears there and goes one step back; everywhere else a tap beside the video closes it.

## What the DLLs need (tools/refs, 2026-12-26)
- Load list in dependency order: `tools/hot-assemblies.txt` (42). Everything else is stock Unity or .NET and is compiled into the app.
- Nearly all name their types through `netstandard`; `Yarn.Antlr4` through the `System.*` facades. Both must be redirected to the defining libraries before loading.
- Rewired_Core and Rewired_Windows have 271 and 513 overrides made by an `.override` note on a class method (scrambled names): the HybridCLR problem described in the knowledge base (`tools/hybridclr.md`). Must be repaired before loading.
- Native calls: fmodstudio 583 functions, steam_api64 944, Rewired_Windows (Windows only). The game's own DLL has none.
- The game's files list a start-up method in `Rewired_Android`, but that DLL is not in the PC game. Without it Rewired must run on its Unity fallback or on our own input `?`.

## Package versions that match the game (2026-12-26)
Checked with `tools/fieldcheck` (saved fields, name + type + order, against editor builds of the packages):
- Exact: Cinemachine 2.8.9, ProBuilder 5.2.2, Resource Manager (Addressables 1.19.19). Timeline 1.6.5: one attribute differs, no saved fields. Addressables: one editor-only field.
- **TextMeshPro 3.2.0-pre.12**, not the 3.0.6 Unity suggests: 18 classes differ with 3.0.6. pre.12 found by its fields and by two messages that pre.11 lacks. Confirmed with fieldcheck: 130 of 130 classes the same.
- URP 12.1.15 (the editor's own): needs the XR and VR modules (`xrSystemData` is a saved field). With them no class is missing. `m_AnyShadowsSupported` is editor-only (read in the source). Left: small differences in Renderer2DData and PixelPerfectCamera (2D, whether the game uses them is not checked `?`) and in classes that are not saved.
- UnityEngine.UI and Visual Effect Graph: exact, once the UI Toolkit and terrain modules are in.

## Scenes and rendering set-up (2026-12-26, read with `converter`)
- PurgeON (level6) is nearly empty: a cutscene room with 2 mesh renderers, 4 fish and the player. Bathroom (level10) has 184 mesh renderers: better for a first look.
- `UniversalRP-HighQuality`: HDR, depth and opaque textures on, no MSAA, main light with shadows (1024, 2 cascades, 50 m, soft), **no additional lights**, colour grading in HDR with a 16 LUT. `LowQuality` turns HDR off and uses 1 cascade.
- Renderers, by number: 0 main, 1 silhouettes (layer 22), 2 hands (layer 31), 3 overlay (layer 21). Main copies depth in mode 2 (forced prepass) and has 9 extra passes: Shiny SSRR, Outlines, Custom Skybox, Render Purge Lighting, LanternREVEAL, LanternHIDE, Pixel Effect (switched off in the asset), Motion Blur, CRT (read in the asset and printed at start, 2026-12-27).
- Outlines: black, 12 points wide, strength 1.6, blurred, hidden behind walls, for everything on layer 29 (its filter goes by layer, not by rendering layer). On it are only the tiny people: 47 in Lost Village, the walking and running ones of Rainbow Road, one in USBright (read in the assets; seen with the game's own shaders on the PC, 2026-12-31).
- **Far sky**: the Custom Skybox pass draws layer 28 with a second, shifted camera into `_SkyboxCameraColor` (16-bit float, full size); `Skybox/CustomSkybox` shows it, and its own cube only where that picture is empty. In USBright the cube is plain grey, so a grey sky means the pass did not run.
- PurgeON + Bathroom use 22 shaders: 8 stock, 2 TextMeshPro, 12 of the game's own. Most are unlit and short.
- The game's pixel look is computed in the shader: textures are filtered, sampled at texel centres, with a band one screen pixel wide between texels (our `PixelUV`).
- Vertex colours are raised to 2.2 unless the material has `VERTEX_SRGB`. Bump maps are the PC kind (x in alpha times red, y in green).

## Shaders: what our versions must do (2026-12-26, proven by picture comparison in Bathroom)
- `Skybox/FauxSkybox_point`: angle is atan2(z, x). Without `_ALPHACLIP` the alpha is `_Opacity`, with it 1: the smoke room's floor is a see-through sky over an upside-down copy of the scene.
- The renderer forces a depth pass (copy depth mode 2), so every opaque shader needs a `DepthOnly` pass; smoke fades by it.
- `ena-convert shaders` listings: the keyword line marked "before" belongs to the program in that file.
- **SimpleCel and SimpleCel_Transparent take the light direction from `_WorldSpaceLightPos0`** (the older renderer's variable, `$Globals` offset 125), not from URP's `_MainLightPosition`. In Bathroom the two differ. Proof: with it view 4 went from 0.05 to 0.00.
- A material without a bump map gets Unity's blank 4x4 one, on the PC (0.498, 0.498, 1, 1). Our shaders treat a map of 4 pixels or less as flat, since the value can differ on Android `?`.
- Hidden by the game's scripts, so hidden by the viewer: materials Collider, Trigger, Trigger_Game, M_MusicTrigger, M_SFXTrigger, m_sfx_proximity.

- **CustomUnlitMaster's own fog** (CUSTOMFOG): 0 at `_FogStart` to 1 at `_FogEnd` by distance to the camera, color `_FogColor` times the sky cube `_FogSkybox` looked up along the view (only 3 materials have one). Without `_ALPHAAFFECTSFOG_ON` the fog also adds to alpha. Read in its programs, proven by comparison in the Hub (2026-12-27).
- **Pictures inside shaders** (`m_NonModifiableTextures`): Door3_VFX, lines_theodora, OutworldLiquid, OutworldSolid, OutworldViewModel, CoralGraph. BloodOcean has such a slot too, but it is empty.

## Starting the game (2026-12-26, read in the code and run on the PC)
- Saves and settings go to `persistentDataPath` (`preferences.json`, `saves/global/*.dat`); ours is under company "EnaPort", apart from the player's real saves.
- `SteamManager` honours the game's own `-nosteam` switch; `tools/stage` makes that check always say yes, because it asks steam_api first and quits without it. DLC content stays locked.
- By name the game loads 222 `Resources` entries and 3 pipeline assets (Low, Medium, High). `TextAnimator GlobalData` and `TextMeshPro/Mobile/Bitmap` are reported missing at start; nothing breaks. Whether the original lacks them too was not checked `?`.
- **Controls** (`RewiredConsts.ActionID`): move 0/1, look 4/3 (stick) and 10/11 (mouse), jump 2 (also swims up), interact 5, pause 7, sprint 12, focus 13 (zoom: divides the field of view), crouch 14 (also swims down), inventory 15, next/previous tool 16/17, slots 18 to 27, use tool 31, second use 32, tool wheel 33, menus 34 to 41, free look 42, skip 43.
- **Touch buttons planned:** jump, interact, sprint, crouch, use, second use, tool wheel, inventory, focus, pause, skip (11) and a stick (ring and knob). The owner wants to draw them.
- **Skipping dialogue takes two steps**: pause (7) opens the skip window, then skip (43) is held. Our SKIP button does both. Closing menus: cancel (37) goes one step back, pause (7) closes the outermost.
- **Cursor**: locked = playing, also during dialogue; free = answers to choose, or a menu (CameraController sets it each frame).
- Sound banks: 16 TextAssets, 224 MB, each a whole FMOD bank ("RIFF"). `InitializeAssets.InitializeAfterAssembliesLoad` loads the labels fmod_master, c0, c1 (c2, c3 are empty) at the start and never releases them, and `asset.bytes` copies each into script memory.
  **The port reads them from files** (2026-12-27): `ena-convert aa` writes `aa/banks/<label>/<name>.bank`, `tools/stage` step 5c sends `AudioBankManager` and FMOD's `LoadBank` to `EnaPort.Banks`. Checked with the real FMOD on the PC: 16 banks, 9 channels in the Hub, FMOD holds 8 MB.
- **Levels by number** (read in the code, 2026-12-27): `GetDestinationScene` accepts a saved level only if Unity's build list knows its name, else Outworld. Order: Boot, Outworld, Menu, Hub, USBright, USDark, PurgeON, Core, LostVillage, RainbowRoad, Bathroom, D1Grey.
- **CustomUnlitMaster borrows its shadow and depth passes from URP's Lit** (`UsePass`).
- **The path search runs compiled** (2026-12-27): `tools/stage` step 8 sends PathCreation's `VertexPath.CalculateClosestPointOnPathData` to `EnaPort.Paths.Closest`; the original stays as `..._Original` so test line `paths <s>` can compare both.
- **Videos in the running levels** (PC, test line `videos <s>`): USBright 3 players (`vt_CodeWater` 360x1200 plays from the start, `vt_SealTentInteriorPool_USBright` 256x256 while its tent is on, one without a clip), Hub 1 (intro 1920x1080), Menu 3 (logo 960x540 at 60 fps, intro 1920x1080, Supporter window), Outworld 0.
  Characters' videos (`CharacterVideoPlayer`) have the game's own distance rule, at most 5 at once, and are left alone.
- **Test lines added**: `videos <s>` lists every player, `video-rest <s> 0|1` switches `Videos.cs`; pairs `videos:0`, `buttons:0`, `wiggle:0`.
- **Test lines for videos**: `video-shot <s> <clip> <picture> <file>` saves one exact picture, `video-watch <s> <clip> <seconds>` says how evenly it runs, `video-files <s> <folder> <picture>` plays loose files. On the phone: `profile-on-phone.py ... films`.

## Fog, quality and FMOD (2026-12-27)
- Fog is on in the saved settings of Core only: mode 3, density 0.01, black. The game's programs compute it from the clip-space z in the vertex program (Master: in the pixel program): `exp2(-(z * unity_FogParams.x)^2)`. Its Shader Graphs (Smoke, GodRay, HumanBoard, SimpleCel) have fog versions that do not use it. Confirmed by picture (0.02 of 255).
- The game runs on quality "High" (index 2 in its settings; no script changes it). Low and Medium: no HDR, no HDR colour table, one shadow cascade. With High, pure black comes out as about 3 of 255: the 16-step HDR colour table, the same in the original.
- FMOD: 583 declarations, 97 reachable (FMODUnity 64, game 41, Resonance 15; some shared), in 36 shapes; list in private `work/sound-notes/calls.txt`. Calls through `IChannelControl` were not followed. The game's Android settings for FMOD exist: buffer 1024 x 4, 256 virtual and 256 real channels, no plug-ins, no key. 16 banks, format 142, Vorbis except Master_NPC_Chatter (PCM16).

## Sound banks and FMOD's ADPCM (FMOD 2.02.22, `01_UncannyBrightMusic.bank`, confirmed 2026-12-31 by rebuilding it and playing it in the game)
- A bank is a RIFF file "FEV ". Its last chunk "SND " holds up to 31 bytes of filling and then one FSB5 file, which starts at a multiple of 32. "SNDH" (12 bytes) holds 0x80003, the FSB5's place and its size. A new size has to go into three places: RIFF, "SND ", "SNDH".
- FSB5, version 1: 60 bytes of head (count, size of the sound heads, of the names, of the data, kind: 15 Vorbis, 16 FADPCM). Each sound head is 8 bytes: bit 0 "more follows", 1 to 4 rate, 5 and 6 channels, 7 to 33 place / 32, from 34 the number of samples; then parts with bit 0 "more", 24 bits size, 7 bits type. Type 11 belongs to Vorbis and goes away; 13 stays.
- FADPCM: 256 values of one channel in 140 bytes, channels in turn. Eight filters (4 bits each), eight steps (4 bits each), the last two values (16 bits each), then 8 groups of 32 values with 4 bits each, low half first. Value = ((z << (step + 6)) + last * A - one before * B) >> 6 with A = 0, 60, 122, 115, 98 and B = 0, 0, 60, 52, 55. An unfinished block is filled with zeros.
