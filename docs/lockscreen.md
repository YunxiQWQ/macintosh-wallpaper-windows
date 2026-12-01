# Optional native Windows lock-screen output

The existing scenes, palettes, shader and application identity are preserved. Lock-screen output defaults to **off**. Disabled output allocates no pixel mailbox or lock-screen readback surfaces.

## Normal user workflow

1. Download the complete build of this contribution and extract the archive.
2. Run `MacintoshWallpaper.exe` and enable **锁屏动画** in its settings.
3. If setup is needed, click **安装并启用** in the application's own setup window and approve the Windows administrator prompt. The application detects an existing supported Windhawk installation or downloads the pinned official installer, then configures its companion automatically. Users do not run PowerShell scripts, copy DLLs or edit Windhawk settings.
4. Test with **Win+L**, enter the normal credential screen, then unlock normally. The EXE must remain running. Enable the existing auto-start setting if wanted.

**组件设置…** opens status, repair and removal inside the application. Canceling download/UAC, incomplete payloads, failed installation or failed post-install verification never produce an enabled checkbox. Removing this companion clears the checkbox. The host service, other mods and shared runtimes are preserved.

The feature requires Windows 11 x64 and currently supports Windhawk **1.7.3** installed/service mode. An unsupported existing host is not downgraded automatically. A first-time host installation downloads approximately 142 MiB; an already complete host is reused. The official installer is pinned to its release SHA-256 before execution. Our application is not represented as an Apple or Windhawk official build.

## Developer build

```powershell
# Desktop-only development build still needs only the Windows Framework64 compiler:
.\build.ps1

# Build the separate companion with an installed Windhawk compiler, then embed
# its expected payload hashes in the desktop EXE:
.\build.ps1 -WithLockScreen

.\tools\verify-lockscreen.ps1
.\tools\verify-lockscreen-setup.ps1
```

The runtime distribution places the companion DLL, complete derived C++ source, build instructions and GPL license under `components/lockscreen`. Development builds also discover `extras/windhawk-lockscreen`. The desktop code remains MIT, the separately loaded companion is GPL-3.0; no GPL code is linked into the desktop executable.

The native setup path is part of the same application, elevated only for installation/removal. Its Windhawk storage adapter is explicitly version-pinned; this is not a claim that Windhawk exposes a stable public cross-version installer API. Legacy scripts under `extras` remain developer/administrator utilities, not the end-user workflow.

## Rendering and multi-monitor behavior

Each window selects the DXGI adapter that owns its monitor. Desktop submission uses a GPU completion query and nonblocking presentation, so a busy GPU skips a frame instead of accumulating a queue. The background render thread uses normal priority.

**多屏兼容（最高 60 FPS）** defaults on for multiple displays. It paces the render loop independently of incompatible monitor refresh rates. Single-monitor native-VSync behavior remains available. Assets, colors and shader code are unchanged.

Warm output reuses the already-rendered primary backbuffer, rather than drawing that scene a second time. It is sampled at up to 15 FPS with three asynchronous staging textures and `D3D11_MAP_FLAG_DO_NOT_WAIT`. GPU readback never waits synchronously for completion. While locked, the same scene state renders up to 60 FPS with its own clock. Actual rates depend on hardware. The separate consumer alternates two XAML bitmap sources so the credential page's original blur refreshes.

This design reduces stalls; it is not a zero-cost animation. On this 2560×1440 + mixed-DPI secondary-display laptop, a short compatibility-mode sample showed approximately 0.15% process CPU across 32 logical processors, 168 MiB working set, 3% NVIDIA 3D usage and 54% AMD 610M 3D usage. GPU percentages refer to separate engines and must not be summed or presented as total system use. The integrated GPU load is still significant. Measurements are short samples, not idle-power or battery-life results.

## Pixel protocol v1

Name: `Local\MacintoshWallpaper.LockScreen.Frame.v1.<session-id>`. Maximum allocation: `64 + 4096 * 2160 * 4` bytes, little endian.

| Offset | Type | Meaning |
| --- | --- | --- |
| 0 | int32 | Sequence, odd while writing and even when stable |
| 4 | uint32 | Magic `0x3144434d` |
| 8 | uint32 | Version `1` |
| 12, 16 | uint32 | Bounded width and height |
| 20 | uint32 | Producer PID in the same user session |
| 24 | uint32 | Enabled; disposal sets `0` |
| 28 | uint32 | Reserved |
| 32 | uint64 | `GetTickCount64` heartbeat |
| 40 | uint64 | Frame number; unchanged for heartbeat-only updates |
| 48–63 | bytes | Reserved |
| 64 onward | bytes | Tightly packed top-down opaque BGRA8 |

The consumer checks bounds, version, stable sequence, freshness and process/session lifetime. No media filename, shell command, executable path or authentication input is accepted through the mailbox. Windows retains control of the secure desktop and authentication.

## Validation and limits

Test host: Windows 11 Pro 26H2 x64, 26300.9974, Windhawk 1.7.3, NVIDIA RTX 4060 Laptop + AMD Radeon 610M, 100/165 Hz monitors.

- Real application UI: cancel leaves checkbox off; native install enables it; native removal removes only this companion and clears it; reinstallation succeeds without running a user-facing script.
- After a reported dual-screen/audio stall, display-specific adapter selection, asynchronous backbuffer readback, bounded presentation and normal-priority compatibility pacing were implemented. The user confirmed both desktops smooth and audio normal.
- The final build then entered the actual Windows lock and credential screens, played animation, unlocked normally and retained smooth desktops; the user confirmed the result. The test application was exited normally and temporary preferences restored.
- Four deterministic original render-suite PNGs remain byte-identical; the live-clock image is time-dependent. Integration checks cover opt-in/default-off, exact published pixels, async readback, warm paused heartbeat, resource cleanup, failure recovery and focus preservation. Setup checks include cancellation, failure, verification gating and a simulated first-install workflow.
- A ten-second dual-display diagnostic selected the correct NVIDIA/AMD adapters, reported about 51 FPS per screen including startup, and maximum individual Present calls below 7 ms. This is a short diagnostic, not a long-term frame-time guarantee.

**Not yet tested on a clean computer without Windhawk:** the actual first-time official host installation. Its UI flow is covered with a test service and the installer hash is pinned to a verified official release; that does not replace end-to-end fresh-machine validation. Existing-host native installation/removal is physically tested.

Other Windows/Windhawk versions, HDR, multi-monitor secure desktops, display changes while locked, sleep/hibernate, first sign-in after boot, full-screen/screensaver dual-GPU performance and long-duration operation remain unverified. Internal XAML names may change with Windows updates. Once tripped, the consumer's fail-safe remains inactive until the next lock-screen process.
