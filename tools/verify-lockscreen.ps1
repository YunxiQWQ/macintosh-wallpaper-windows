$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$out=Join-Path $root 'verification-output'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$sources=Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object FullName
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:exe /platform:x64 /optimize+ /unsafe+ /main:VerifyLockScreen "/out:$out\VerifyLockScreen.exe" "/resource:$root\assets\macintosh.bin,Macintosh.Bin" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.ServiceProcess.dll $sources (Join-Path $PSScriptRoot 'VerifyLockScreen.cs')
if($LASTEXITCODE -ne 0){throw 'Verification build failed'}
& "$out\VerifyLockScreen.exe" $out | Tee-Object -FilePath (Join-Path $out 'integration.txt')
if($LASTEXITCODE -ne 0){throw 'Lock-screen integration checks failed'}
