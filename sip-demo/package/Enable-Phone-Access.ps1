$ErrorActionPreference = 'Stop'
$principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run through Enable-Phone-Access.cmd and approve the administrator prompt.' }
$exe = Join-Path $PSScriptRoot 'Saarthi.Sip.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Extract the complete ZIP first.' }
$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'appsettings.json') -Raw | ConvertFrom-Json
$name = 'Saarthi-IVR-Portable-LAN'
if (Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue) { Remove-NetFirewallRule -Name $name }
New-NetFirewallRule -Name $name -DisplayName 'Saarthi IVR portable (local subnet)' -Direction Inbound -Action Allow -Program $exe -Protocol UDP -LocalPort @([string]$config.SipPort,"$($config.RtpPort)-$($config.RtpPort + 1)") -RemoteAddress LocalSubnet -Profile Any | Out-Null
Write-Output 'Phone access enabled from the local subnet. Run this again if you move the extracted folder.'
