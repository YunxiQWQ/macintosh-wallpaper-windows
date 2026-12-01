# Macintosh Dynamic Wallpaper for Windows

1:1 native Direct3D 11 recreation of the **macOS Sequoia "Macintosh" Dynamic Wallpaper & Screen Saver** for Windows 10 & Windows 11 (including **24H2 / 25H2+ layered desktop composition**).

![Icon Garden Rainbow](docs/preview_rainbow.png)

| Icon Garden (Lime) | System 6 Control Panel (Live Clock) | 1984 Macintosh Launch |
| :---: | :---: | :---: |
| ![Lime](docs/preview_icongarden.png) | ![System 6](docs/preview_sys6.png) | ![1984](docs/preview_1984.png) |

## Features

- **15 Classic `512 × 342` Scenes & 17 Animated Sprites**: Icon Garden (Clarus the Dogcow, Happy Mac, ResEdit, Bomb, Trash, Disks), System 6 & System 1 Control Panels, MacWrite (`1984` & `Crazy Ones`), MacPaint FatBits & progressive `"hello"` calligraphy, Desk Accessories (Calculator & sliding 15-Puzzle), Finder Trash drag-and-drop, Alert Sounds, Startup & Welcome screens.
- **Real-Time System Clock & Date**: Live time and date rendered directly inside classic Control Panels using pixel-accurate `Geneva 12` and `Chicago 12` bitmap fonts.
- **Native Direct3D 11 Shader Engine**: Orthographic isometric camera (`±22.5°`, `45°`), screen-space `fwidth` anti-aliased pixel tiles, 4-way wave transitions, and soft floating drop shadows.
- **High-Refresh Hardware VSync (`DwmFlush` + PLL)**: Dedicated VBlank-locked render thread supporting 60 / 120 / 144 / 170 / 240Hz displays with zero tearing, zero micro-judder, and zero per-frame GC allocations.
- **18 Color Palettes**: Spectrum, Spectrum Dark, Auto Light/Dark, Windows Accent Color sync, Six-Color Apple Rainbow (Auto / Light / Dark), Lime, Classic 1984 Beige, Blue, Green, Orange, Red, Pink, Purple, Gray, Dark Gray, and Random.
- **Desktop & Screensaver Integration**:
  - Compatible with both Windows 10/11 `WorkerW` and Windows 11 24H2+ `Progman` (`WS_EX_NOREDIRECTIONBITMAP`) desktop architectures.
  - Set current frame or custom image directly as Windows default static wallpaper.
  - Auto-pause (`0% GPU`) when fullscreen/maximized apps or games are active.
  - Standalone **1.5 MB zero-dependency `.exe` & `.scr` screensaver** + 6K (`6400 × 3552`) lossless PNG export.

## Download & Usage

### Optional native Windows lock screen

An **off-by-default** lock-screen option shares the existing scene with a separate Windhawk companion. First enablement opens an in-app setup window that handles dependencies, UAC, installation checks and removal; end users do not run scripts. Mixed-GPU desktops use display-specific adapters and nonblocking frame transfer, with an optional 60 FPS compatibility mode. See [setup, validation and limitations](docs/lockscreen.md); the [GPL-3.0 companion](extras/windhawk-lockscreen/README.md) remains separate from the MIT desktop executable.

Download **`MacintoshWallpaper-v1.0.0-win-x64.zip`** from [**Releases**](../../releases):

1. **Live Desktop Wallpaper**: Run `MacintoshWallpaper.exe`. Double-click the Happy Mac tray icon anytime to open settings.
2. **Windows Screen Saver**: Right-click `MacintoshWallpaper.scr` and select **Install (安装)**.

## Build from Source

No external SDK or NuGet packages required — compiles directly using the built-in Windows `.NET Framework 4.x` compiler (`csc.exe`):

```powershell
.\build.ps1
```

## Credits & Acknowledgements

- Inspired by Apple's macOS Sequoia `WallpaperMacintoshExtension` & Susan Kare's iconic 1984 Macintosh pixel art.
- Color palette & Rainbow Light/Dark references from [Basic Apple Guy — Macintosh Wallpapers](https://basicappleguy.com/haberdashery/macintoshwallpapers).
