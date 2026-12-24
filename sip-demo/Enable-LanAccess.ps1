# Run once from an Administrator PowerShell on your trusted demo Wi-Fi.
# Only LAN peers, UDP SIP and the single-call RTP/RTCP pair are allowed.
# No network profile changes or router port forwarding are performed.
$ErrorActionPreference = 'Stop'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Open PowerShell as Administrator, then run this script again.'
}
$settings = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'appsettings.json') -Raw | ConvertFrom-Json
$ports = @([string]$settings.SipPort, "$($settings.RtpPort)-$($settings.RtpPort + 1)")
$ruleName = 'Saarthi-SIP-Demo-LAN'
$program = Join-Path $PSScriptRoot '.tools\dotnet\dotnet.exe'
if (Get-NetFirewallRule -Name $ruleName -ErrorAction SilentlyContinue) {
    Write-Output 'Saarthi LAN rule already exists. No change made.'
} else {
    New-NetFirewallRule -Name $ruleName -DisplayName 'Saarthi SIP Demo (LAN only)' -Direction Inbound -Action Allow -Program $program -Protocol UDP -LocalPort $ports -RemoteAddress LocalSubnet -Profile Any | Out-Null
    Write-Output 'Allowed LAN-only UDP 5060 and 10000-10001 (or configured equivalents).'
}
Write-Output "To remove later: Remove-NetFirewallRule -Name '$ruleName'"
@{ enabled=$true; rule=$ruleName; checkedAt=(Get-Date).ToString('o') } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'phone-access-status.json') -Encoding UTF8
