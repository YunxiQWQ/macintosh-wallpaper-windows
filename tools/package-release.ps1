param([string]$OutputDirectory='', [switch]$Build)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if($Build){& (Join-Path $root 'build.ps1') -WithLockScreen;if($LASTEXITCODE -ne 0){throw 'Build failed'}}
if(-not $OutputDirectory){$OutputDirectory=Join-Path $root 'release'}
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
$stage=Join-Path $OutputDirectory 'MacintoshWallpaper'
$component=Join-Path $stage 'components\lockscreen'
New-Item -ItemType Directory -Path $component -Force|Out-Null
$executable=Join-Path $root 'MacintoshWallpaper.exe'
$assembly=[Reflection.Assembly]::LoadFile($executable)
$stream=$assembly.GetManifestResourceStream('Macintosh.LockScreenManifest')
if(-not $stream){throw 'The executable does not include a lock-screen payload manifest. Build with -WithLockScreen first.'}
$reader=[IO.StreamReader]::new($stream)
try{$manifest=$reader.ReadToEnd()}finally{$reader.Dispose()}
foreach($name in @('macintosh-wallpaper-lockscreen.dll','macintosh-wallpaper-lockscreen.wh.cpp')){
 $hash=(Get-FileHash -LiteralPath (Join-Path $root ('extras\windhawk-lockscreen\'+$name))).Hash.ToLowerInvariant()
 if(-not $manifest.Contains($name+'='+$hash)){throw "The executable and companion payload do not match: $name"}
}
Copy-Item -LiteralPath $executable -Destination (Join-Path $stage 'MacintoshWallpaper.exe') -Force
Copy-Item -LiteralPath (Join-Path $root 'docs\使用说明.txt') -Destination (Join-Path $stage '使用说明.txt') -Force
Copy-Item -LiteralPath (Join-Path $root 'docs\THIRD-PARTY.md') -Destination (Join-Path $stage 'THIRD-PARTY.md') -Force
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $stage 'LICENSE') -Force
$documentation=Join-Path $stage 'docs'
New-Item -ItemType Directory -Path $documentation -Force|Out-Null
Copy-Item -LiteralPath (Join-Path $root 'docs\lockscreen.md') -Destination (Join-Path $documentation 'lockscreen.md') -Force
foreach($name in @('macintosh-wallpaper-lockscreen.dll','macintosh-wallpaper-lockscreen.wh.cpp','LICENSE-GPL-3.0.txt','build.ps1','windhawk-paths.ps1','README.md')){
 Copy-Item -LiteralPath (Join-Path $root ('extras\windhawk-lockscreen\'+$name)) -Destination (Join-Path $component $name) -Force
}
$checksums=Get-ChildItem -LiteralPath $stage -Recurse -File|Where-Object {$_.Name -ne 'SHA256SUMS.txt'}|ForEach-Object {((Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant())+'  '+$_.FullName.Substring($stage.Length+1)}
$checksums|Set-Content -LiteralPath (Join-Path $stage 'SHA256SUMS.txt') -Encoding utf8
$zip=Join-Path $OutputDirectory 'MacintoshWallpaper-in-app-setup-x64.zip'
Compress-Archive -LiteralPath $stage -DestinationPath $zip -CompressionLevel Optimal -Force
Get-Item -LiteralPath $zip|Select-Object FullName,Length
