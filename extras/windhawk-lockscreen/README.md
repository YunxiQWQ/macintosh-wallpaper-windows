# Optional Windhawk companion (GPL-3.0)

Normal users configure this component from the application's **锁屏动画** checkbox and **组件设置…** window. The application detects/reuses Windhawk, downloads a verified official installer if needed, requests Windows UAC, configures the component and checks readiness before enabling. Removal is also inside the application. No manual script execution is required.

Windhawk 1.7.3 installed/service mode is the validated host. It is downloaded from the official release only when needed and is not bundled here. The application ships the companion DLL and corresponding complete C++ source separately from its MIT desktop executable.

## Developer tools

The following scripts are optional development/administrator utilities. They are not instructions for normal users:

```powershell
.\extras\windhawk-lockscreen\build.ps1
.\extras\windhawk-lockscreen\install.ps1 -CheckOnly
.\extras\windhawk-lockscreen\install.ps1
.\extras\windhawk-lockscreen\disable.ps1
```

Module ID: `macintosh-wallpaper-lockscreen`; target: `LogonUI.exe`. Paths are discovered from the installed service and `windhawk.ini`. There is no required drive letter. The native installer supports the tested 1.7.3 storage format, changes its own registration and the explicit `LogonUI.exe` inclusion, and does not enable blanket injection into critical processes. It does not stop other mods or change authentication. Do not run competing background replacement mods simultaneously.

## Provenance and license

Based on https://github.com/grn15RenS/lock-screen-live-wallpaper, commit `fae913826514f20d7529db71fb7333f6ef6b7f69`, by grn15RenS, GPL-3.0. Complete derived source and license are included. Modifications provide a bounded session-local pixel consumer, continuity and alternating image sources for the native credential-page blur.

The single source retains the upstream decoder/preview implementation for provenance, but its LogonUI initialization returns through the native pixel-consumer path. The inherited source documentation describes the original video mod; [the current integration documentation](../../docs/lockscreen.md) describes this companion.

The combined DLL remains GPL-3.0. No GPL code is linked into the MIT desktop executable. Apple-derived names/art retain their existing third-party status. This contribution does not grant new artwork rights.
