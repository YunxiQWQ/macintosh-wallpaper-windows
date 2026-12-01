$ErrorActionPreference='Stop'
# The generated single C++ source is checked in. Optional regeneration: node prepare.cjs.
. "$PSScriptRoot\windhawk-paths.ps1"
$context=Get-MacintoshWindhawkContext
$compiler=$context.CompilerRoot
$engine=Join-Path $context.EngineRoot '64\windhawk.lib'
$output=Join-Path $PSScriptRoot 'macintosh-wallpaper-lockscreen.dll'
$arguments=@('-std=c++23','-O2','-shared','-DUNICODE','-D_UNICODE','-DWINVER=0x0A00','-D_WIN32_WINNT=0x0A00','-D__USE_MINGW_ANSI_STDIO=0','-DWH_MOD','-DWH_MOD_ID=L"macintosh-wallpaper-lockscreen"','-DWH_MOD_VERSION=L"1.0.0"',$engine,'-include','windhawk_api.h','-target','x86_64-w64-mingw32','-Wl,--export-all-symbols','-o',$output,(Join-Path $PSScriptRoot 'macintosh-wallpaper-lockscreen.wh.cpp'),'-lole32','-loleaut32','-lruntimeobject','-lmfplat','-lmfreadwrite','-lmfuuid','-lwinmm','-luuid','-ld3d11','-lgdi32','-luser32','-lshell32','-luxtheme')
# Windows PowerShell 5.1 strips embedded native-argument quotes; PowerShell 7
# preserves them. Keep C++ wide-string macro values intact on both shells.
if($PSVersionTable.PSVersion.Major -le 5){$arguments=@($arguments | ForEach-Object {if($_ -match '^-DWH_MOD_(ID|VERSION)='){$_.Replace('"','\"')}else{$_}})}
Push-Location $compiler
try {& '.\bin\clang++.exe' @arguments;if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE"}}finally{Pop-Location}
Get-FileHash $output
