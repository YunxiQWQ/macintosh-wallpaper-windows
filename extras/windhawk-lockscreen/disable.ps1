$ErrorActionPreference='Stop'
. "$PSScriptRoot\windhawk-paths.ps1"
$context=Get-MacintoshWindhawkContext
if(-not ([Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process -FilePath (Get-Process -Id $PID).Path -Verb RunAs -WindowStyle Hidden -ArgumentList @('-NoProfile','-File',('"'+$PSCommandPath+'"'));exit
}
$mod='HKLM:\SOFTWARE\Windhawk\Engine\Mods\macintosh-wallpaper-lockscreen'
if(Test-Path $mod){Set-ItemProperty $mod -Name Disabled -Value 1}
Start-Process $context.Exe -ArgumentList '-app-settings-changed' -WindowStyle Hidden
# Keep the Windhawk service and other modules running. Original system background is restored.
