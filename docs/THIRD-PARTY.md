# Third-party notices

Desktop application, scene assets, shader and original UI: https://github.com/pplayerr999/macintosh-wallpaper-windows, base commit `29987b251d39ff9d95942de095a501a356e6cdc9`, copyright (c) 2026 pplayerr999, MIT. The original license is included in `LICENSE`. The added C# configuration/transport/setup and rendering-scheduling code use that same MIT license.

The independent lock-screen companion derives from https://github.com/grn15RenS/lock-screen-live-wallpaper, commit `fae913826514f20d7529db71fb7333f6ef6b7f69`, by grn15RenS, GPL-3.0. Its complete modified single-file C++ source, build script and GPL text are included beside the DLL. No GPL code is linked into the desktop executable. The native setup and pixel IPC do not change the companion's license.

Windhawk is an external dependency, not bundled in these archives. First-use setup may download its official 1.7.3 installer from https://github.com/ramensoftware/windhawk/releases/tag/v1.7.3. The download is pinned to SHA-256 `4d93016570f982326eebdfc9068e924ff21f6448534ea32672bb4c1d52a8193b`, the signed official offline installer used during development. Its own installation and licensing remain separate.

Windows/.NET/D3D11/compiler runtimes are not redistributed as part of the desktop application. The companion reuses the installed Windhawk runtime libraries. Apple-derived artwork and names retain their respective owners' rights and existing upstream status; this contribution does not claim to create new artwork rights or official Apple/Windhawk endorsement.
