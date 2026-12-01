param([string]$OutName = "MacintoshWallpaper.exe", [switch]$WithLockScreen)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if ($WithLockScreen) {
    & (Join-Path $root "extras\windhawk-lockscreen\build.ps1")
    if ($LASTEXITCODE -ne 0) { throw "Companion build failed" }
}
$componentResources = @()
$componentDirectory = Join-Path $root "extras\windhawk-lockscreen"
if (Test-Path (Join-Path $componentDirectory "macintosh-wallpaper-lockscreen.dll")) {
    $generatedDirectory = Join-Path $root "build"
    New-Item -ItemType Directory -Path $generatedDirectory -Force | Out-Null
    $manifest = Join-Path $generatedDirectory "lockscreen-manifest.txt"
    @("macintosh-wallpaper-lockscreen.dll", "macintosh-wallpaper-lockscreen.wh.cpp") | ForEach-Object {
        $_ + "=" + (Get-FileHash -LiteralPath (Join-Path $componentDirectory $_) -Algorithm SHA256).Hash.ToLowerInvariant()
    } | Set-Content -LiteralPath $manifest -Encoding UTF8
    $componentResources += "/resource:$manifest,Macintosh.LockScreenManifest"
}
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$outExe = Join-Path $root $OutName
$outScr = Join-Path $root "MacintoshWallpaper.scr"
$oldExe = Join-Path $root "MacintoshWallpaper.old.exe"
$oldScr = Join-Path $root "MacintoshWallpaper.old.scr"

Remove-Item -Force (Join-Path $root "MacintoshWallpaper_v4.exe") -ErrorAction SilentlyContinue
Remove-Item -Force $oldExe -ErrorAction SilentlyContinue
Remove-Item -Force $oldScr -ErrorAction SilentlyContinue

if ((Test-Path $outExe) -and ($OutName -eq "MacintoshWallpaper.exe")) {
    try {
        Remove-Item -Force $outExe -ErrorAction Stop
    } catch {
        Move-Item -Force $outExe $oldExe
    }
}

$ico = Join-Path $root "assets\macintosh.ico"
$pak = Join-Path $root "assets\macintosh.bin"

& $csc /nologo /target:winexe /platform:x64 /optimize+ /unsafe+ `
    "/win32icon:$ico" `
    "/resource:$pak,Macintosh.Bin" `
    "/out:$outExe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.ServiceProcess.dll `
    $componentResources `
    (Join-Path $root "src\Assets.cs") `
    (Join-Path $root "src\ColorPalettes.cs") `
    (Join-Path $root "src\SceneDirector.cs") `
    (Join-Path $root "src\D3D11Renderer.cs") `
    (Join-Path $root "src\D3D11Renderer.LockScreen.cs") `
    (Join-Path $root "src\D3D11Renderer.Scheduling.cs") `
    (Join-Path $root "src\LockScreenFramePublisher.cs") `
    (Join-Path $root "src\LockScreenComponent.cs") `
    (Join-Path $root "src\LockScreenSetupForm.cs") `
    (Join-Path $root "src\AppConfig.cs") `
    (Join-Path $root "src\DesktopHost.cs") `
    (Join-Path $root "src\SettingsForm.cs") `
    (Join-Path $root "src\Program.cs")

if ($LASTEXITCODE -ne 0) { throw "csc compilation failed with exit code $LASTEXITCODE" }
if ($OutName -eq "MacintoshWallpaper.exe") {
    try {
        Copy-Item -Force $outExe $outScr -ErrorAction Stop
    } catch {
        Move-Item -Force $outScr $oldScr -ErrorAction SilentlyContinue
        Copy-Item -Force $outExe $outScr
    }
}
Write-Host "Successfully built:"
Write-Host "  -> $outExe"
Write-Host "  -> $outScr"
