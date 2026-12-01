# Read standard installed Windhawk settings without assuming a drive or username.
function Get-MacintoshWindhawkContext {
 param([string]$WindhawkPath='')
 $candidates=[Collections.Generic.List[string]]::new()
 if($WindhawkPath){$candidates.Add($WindhawkPath)}
 $service=Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Services\Windhawk' -ErrorAction SilentlyContinue
 if($service.ImagePath){
  $image=[Environment]::ExpandEnvironmentVariables([string]$service.ImagePath)
  if($image -match '^"([^"]+)"'){$candidates.Add($Matches[1])}
  elseif($image -match '^(.*?\.exe)(?:\s|$)'){$candidates.Add($Matches[1])}
 }
 foreach($folder in @($env:ProgramFiles,${env:ProgramFiles(x86)})) {if($folder){$candidates.Add((Join-Path $folder 'Windhawk\windhawk.exe'))}}
 $exe=$null
 foreach($candidate in $candidates){
  if(Test-Path -LiteralPath $candidate -PathType Container){$candidate=Join-Path $candidate 'windhawk.exe'}
  if(Test-Path -LiteralPath $candidate -PathType Leaf){$exe=(Resolve-Path -LiteralPath $candidate).Path;break}
 }
 if(-not $exe){throw '未找到 Windhawk 正式安装版。请先从 https://windhawk.net 安装，再重试。'}
 $root=Split-Path -Parent $exe;$ini=Join-Path $root 'windhawk.ini'
 if(-not(Test-Path -LiteralPath $ini)){throw '缺少 windhawk.ini，无法确认安装配置。'}
 $storage=@{};$section=''
 foreach($line in Get-Content -LiteralPath $ini){
  if($line -match '^\s*\[([^\]]+)\]'){$section=$Matches[1];continue}
  if($section -eq 'Storage' -and $line -match '^\s*([^;#=]+?)\s*=\s*(.*?)\s*$'){$storage[$Matches[1]]=$Matches[2]}
 }
 if($storage['Portable'] -ne '0' -or $storage['RegistryKey'] -ne 'HKLM\SOFTWARE\Windhawk'){throw '自动安装仅支持 Windhawk 正式安装版（系统服务模式）。'}
 function Resolve-WindhawkValue([string]$Value) {
  if(-not $Value){throw 'Windhawk Storage 配置不完整。'}
  $expanded=[Environment]::ExpandEnvironmentVariables($Value)
  if([IO.Path]::IsPathRooted($expanded)){return [IO.Path]::GetFullPath($expanded)}
  return [IO.Path]::GetFullPath((Join-Path $root $expanded))
 }
 $engine=Resolve-WindhawkValue $storage['EnginePath']
 [pscustomobject]@{Exe=$exe;Root=$root;EngineRoot=$engine;EngineVersion=(Split-Path -Leaf $engine);CompilerRoot=(Resolve-WindhawkValue $storage['CompilerPath']);DataRoot=(Resolve-WindhawkValue $storage['AppDataPath']);RegistryRoot='HKLM:\SOFTWARE\Windhawk'}
}
