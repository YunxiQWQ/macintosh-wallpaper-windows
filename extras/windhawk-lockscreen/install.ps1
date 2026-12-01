param([string]$WindhawkPath='',[switch]$CheckOnly)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\windhawk-paths.ps1"
$context=Get-MacintoshWindhawkContext -WindhawkPath $WindhawkPath
$result=Join-Path $PSScriptRoot 'installed-result.json'
$dll=Join-Path $PSScriptRoot 'macintosh-wallpaper-lockscreen.dll'
if(-not [Environment]::Is64BitOperatingSystem){throw '仅支持 x64 Windows。'}
if($context.EngineVersion -ne '1.7.3'){throw "预编译锁屏模组已验证 Windhawk 1.7.3；当前引擎为 $($context.EngineVersion)。请使用匹配版本，或由开发者重新编译验证。"}
if(-not(Test-Path -LiteralPath $dll)){throw '安装包不完整：缺少锁屏 DLL。'}
$dir=Join-Path $context.DataRoot 'Engine\Mods\64'
$runtimePairs=@(@('libc++.dll','libc++.whl'),@('libunwind.dll','libunwind.whl'),@('windhawk-mod-shim.dll','windhawk-mod-shim.dll'))
foreach($pair in $runtimePairs){
 if(-not(Test-Path -LiteralPath (Join-Path $dir $pair[1])) -and -not(Test-Path -LiteralPath (Join-Path $context.CompilerRoot ('x86_64-w64-mingw32\bin\'+$pair[0])))){throw "缺少 Windhawk 运行库 $($pair[0])；请在 Windhawk 中完成编译器组件安装。"}
}
if($CheckOnly){$context | ConvertTo-Json;return}
if(-not ([Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
 $argsList=@('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'),'-WindhawkPath',('"'+$context.Exe+'"'))
 $child=Start-Process -FilePath (Get-Process -Id $PID).Path -Verb RunAs -WindowStyle Hidden -ArgumentList $argsList -PassThru -Wait
 if($child.ExitCode -ne 0){throw "锁屏安装失败；查看 $result"}
 Write-Host '锁屏组件已启用。请运行 MacintoshWallpaper.exe，再测试 Win+L。';return
}
try {
 $global=$context.RegistryRoot+'\Engine\Settings';$mod=$context.RegistryRoot+'\Engine\Mods\macintosh-wallpaper-lockscreen'
 $cfg=Get-ItemProperty $global
 if(Test-Path $mod){$previous=[string](Get-ItemProperty $mod).LibraryFileName;if(-not $previous.StartsWith('macintosh-wallpaper-lockscreen_')){throw 'Module ID belongs to another installation'}}
 $hash=(Get-FileHash -LiteralPath $dll).Hash;$name='macintosh-wallpaper-lockscreen_1.0.0_'+$hash.Substring(0,12)+'.dll'
 New-Item -ItemType Directory -Path $dir -Force | Out-Null
 if(-not(Test-Path -LiteralPath (Join-Path $dir $name))){Copy-Item -LiteralPath $dll -Destination (Join-Path $dir $name)}
 foreach($pair in $runtimePairs){if(-not(Test-Path -LiteralPath (Join-Path $dir $pair[1]))){Copy-Item -LiteralPath (Join-Path $context.CompilerRoot ('x86_64-w64-mingw32\bin\'+$pair[0])) -Destination (Join-Path $dir $pair[1])}}
 New-Item $mod -Force | Out-Null
 foreach($kv in @{LibraryFileName=$name;Version='1.0.0';Include='LogonUI.exe';Architecture='x86-64';Exclude='';IncludeCustom='';ExcludeCustom=''}.GetEnumerator()){New-ItemProperty $mod -Name $kv.Key -Value $kv.Value -PropertyType String -Force | Out-Null}
 foreach($kv in @{Disabled=1;LoggingEnabled=1;DebugLoggingEnabled=0;PatternsMatchCriticalSystemProcesses=1;IncludeExcludeCustomOnly=0}.GetEnumerator()){New-ItemProperty $mod -Name $kv.Key -Value $kv.Value -PropertyType DWord -Force | Out-Null}
 New-Item "$mod\Settings" -Force | Out-Null
 New-ItemProperty "$mod\Settings" -Name debugLog -Value 1 -PropertyType DWord -Force | Out-Null
 $sourceDir=Join-Path $context.DataRoot 'ModsSource';New-Item -ItemType Directory -Path $sourceDir -Force | Out-Null
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'macintosh-wallpaper-lockscreen.wh.cpp') -Destination (Join-Path $sourceDir 'macintosh-wallpaper-lockscreen.wh.cpp') -Force
 $includes=@(([string]$cfg.Include -split '\|' | Where-Object {$_}))+@('LogonUI.exe')
 Set-ItemProperty $global -Name Include -Value (($includes|Select-Object -Unique)-join '|')
 Set-ItemProperty $mod -Name Disabled -Value 0
 Start-Process $context.Exe -ArgumentList '-app-settings-changed' -WindowStyle Hidden
 @{success=$true;id='macintosh-wallpaper-lockscreen';file=$name;sha256=$hash;windhawk=$context.Exe;time=(Get-Date).ToString('o')} | ConvertTo-Json | Set-Content $result -Encoding utf8
}catch{@{success=$false;error=$_.Exception.Message}|ConvertTo-Json|Set-Content $result -Encoding utf8;throw}
