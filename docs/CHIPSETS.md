# Other chips: what could go wrong

Reviewed 2026-12-31 from the code and public reports, state of build 15; rows 1 to 3 are fixed in the code after it. The game has run on three graphics chips only: **Adreno 750** (Galaxy S24 Ultra), **Mali-G52** (a Galaxy A14 with 4 GB) and **Mali-G57** (a Huawei). Everything about other chips is a risk, not a finding, unless it says "in our code" or "seen". `?` = guess. Web reports were read in summaries and are leads, not proof.

## What to fix, most useful first
| # | What | Which phones | How sure | What helps today | Cheapest fix |
|---|---|---|---|---|---|
| 1 | **Vulkan starts but the game crashes.** Without any Vulkan Unity itself should take OpenGL `?` | old Mali and Adreno 5xx/6xx drivers, PowerVR, Tensor G5, Maleoon `?` | that it happens: guess | **Written, not run on a phone yet**: the launcher leaves `config/starting.txt` before a fresh start with Vulkan; the game removes it after 8 s of frames, or when the player leaves. Still there with the game gone: the launcher offers OpenGL, never by itself | not noticed: a black or wrong picture while the game keeps running |
| 2 | **The video check and the video encoder could be two different ones** | phones with several H.264 encoders | effect: guess | **Written, not run on a phone yet**: the encoder that was found is opened by name; the phone's usual one only if that fails | |
| 3 | **See-through videos need 3840x1080 H.264** (picture and mask side by side) | Unisoc, small Helio, Snapdragon 4xx and old 6xx `?` | guess | **Written; showing them checked on the PC** (menu at half size: same place, shape and see-through parts), encoding not run on a phone yet: half, then a quarter of the size; the converter writes the new size into the clip | plain clips too large stay VP8: they play without help, and two players in the game don't scale |
| 4 | **Pictures 5760 to 8192 wide** (at least 7 in the game's files) | chips that stop at 4096, perhaps small PowerVR `?` | sizes: counted; limits: not looked up | the log names the chip's largest size | all of them belong to sprites, which count in pixels: halving means rewriting the sprites too. Tried without that, it changed nothing, so taken out again. Wait for a phone that reports 4096 |
| 5 | **OpenGL has only run on the Adreno 750** | all others, and it is the way out for 1 | known gap | Vulkan is the default | picture test on both systems by every tester |
| 6 | **9 of 11 native libraries are made for 4 KB memory pages** (measured in build 15): Unity's (`libunity`, `libil2cpp`, `libmain`, burst), FMOD's two, our `libastcenc`, `libenaconvert`, `libenastage`. `libhide` and `libthin` are right | phones set to 16 KB pages: a developer option on newer Pixels, perhaps coming phones. Not a matter of the chip | measured; never run on one | Android 16 has a compatibility mode `?`; whether it covers our two set-up programs is unknown | ours: link with `-z max-page-size=16384`. Unity's needs a newer Unity (2021.3.48 `?`), FMOD's a newer FMOD `?` |
| 7 | **Weak chips are too slow at full settings** | Mali-G52 and below, PowerVR GE8xxx, Unisoc | seen on the A14 | settings by hand, advice for testers. An automatic low setting was declined by the owner | none planned |
| 8 | PowerVR: nothing tried. Unity has a report of an empty picture on the GE8320 with shadows and stacked cameras in URP | Helio G25, G35, P35 | guess | "Shadows: off" | wait for a tester |
| 9 | Videos stay black on OpenGL on Dimensity 9000 and 9300 (a Unity report); flicker on Tensor under load (another) | those | guess | Vulkan is the default | tell testers to stay on Vulkan |
| 10 | Android's makers stop long work in the background | Xiaomi, Huawei, Oppo, Vivo, Samsung | guess | foreground service, wake lock, set-up continues where it stopped | a hint: battery use "unrestricted" |
| 11 | **Bending characters on the graphics chip** (option, off by default, Vulkan only) could crash or show broken characters | Mali `?` | guess: Unity had such reports, versions unknown | not run on any phone yet; switch it off again in the launcher | test on the S24, then on a Mali |

**Exynos with Samsung's own graphics chip (Xclipse: S22, S24, A55 and others):** no report against our Unity version was found, and nothing was tried. That is "unknown", not "fine". It is the first phone to look for. Exynos with Mali (as in some A14) is close to what was tried.

## Seen before, cause unknown
- White picture in the Hub on the Mali-G57 with build 2; gone since build 3.
- The A14's stalls in Outworld, perhaps from too many points for a Mali chip `?`: the stutter test asks exactly this.
- Depth format D32S8 missing on the Mali-G57: solved when a level loads (`GameStart.cs`). A texture made later would not be covered.

## Looked at and fine
- **Processor**: no build flags beyond plain 64-bit ARM (ARMv8.0); the set-up programs ask before they use newer instructions. Old cores (A53, A73) should work `?`. Unity's own libraries were not taken apart.
- **Fast and small cores** (`Cores.cs`): off by default, and only for at most three fast and at least three other cores. Other layouts are left alone.
- **Pictures**: ASTC, which 64-bit phones have. Of the game's formats only BC6H is left as it is: 10 small sky and reflection cubes, unpacked by Unity where the chip can't read them.
- **Our shaders**: no geometry, tessellation, compute or framebuffer fetch. The far sky and the mist ask for their formats first and have a second way.
- **Clock and heat readings** are allowed to fail.
- Not looked at: edge smoothing (MSAA) and URP's own depth formats on other chips, limits for buffers and samplers, Maleoon.

## Phones to look for as testers
1. Samsung with **Exynos and Xclipse** (S24 or S24+ outside the US, S22, A55).
2. A cheap phone with **PowerVR** (Helio G35 or P35, 3 to 4 GB).
3. A **Pixel**: 10 (PowerVR) or 8/9 (Mali); it can also be set to 16 KB pages.
4. A cheap **Unisoc** T6xx phone with 4 GB: videos and memory.
5. An older **Snapdragon 6xx** (Adreno 610 to 619), best from Xiaomi.

What they should do: set the game up with the screen off, look at the menu's logo (no black box), then run the picture test once with Vulkan and once with OpenGL, and share a report after each.

## Sources
Unity's reports: [GE8320](https://issuetracker.unity3d.com/issues/camera-view-is-not-rendered-on-powervr-rogue-ge8320-gpus-if-shadows-are-enabled-in-urp-asset-and-camera-stack-contains-overlay-cameras), [Dimensity videos](https://issuetracker.unity3d.com/issues/android-opengl-player-displays-a-black-screen-when-video-player-plays-a-video-for-devices-using-mediatek-dimensity-9000-slash-9300-chipset), [Tensor videos](https://issuetracker.unity3d.com/issues/screen-blacks-out-or-certain-objects-flicker-on-google-tensor-devices-when-using-videoplayer-under-a-high-load). Android: [16 KB pages](https://developer.android.com/guide/practices/page-sizes), [compatibility mode](https://source.android.com/docs/core/architecture/16kb-page-size/16kb-backcompat-option).
