param([string]$ListenAddress = "auto", [ValidateSet("bank", "hr")][string]$Menu = "bank")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$python = Join-Path $PSScriptRoot ".venv/Scripts/python.exe"
$dotnet = Join-Path $root "sip-demo/.tools/dotnet/dotnet.exe"
if (!(Test-Path $python)) { throw "Create the Python 3.11 venv and install requirements first. See README.md." }
if (!(Test-Path (Join-Path $PSScriptRoot ".models/indic-marathi/onnx/vocoder.onnx"))) { throw "Download the Marathi model first. See README.md." }
if (!(Test-Path $dotnet)) { $dotnet = (Get-Command dotnet -ErrorAction Stop).Source }
if (Get-NetTCPConnection -LocalPort 8082 -State Listen -ErrorAction SilentlyContinue) { throw "Port 8082 is already in use. Stop the previous bank service first." }
& $dotnet build (Join-Path $root "sip-demo/Saarthi.Sip.csproj") -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "SIP build failed." }
$server = $null
try {
    $server = Start-Process -FilePath $python -ArgumentList @(('"' + (Join-Path $PSScriptRoot "server.py") + '"'), "--menu", $Menu) -WorkingDirectory $PSScriptRoot -WindowStyle Hidden -RedirectStandardOutput (Join-Path $PSScriptRoot "server.log") -RedirectStandardError (Join-Path $PSScriptRoot "server-error.log") -PassThru
    $ready = $false
    for ($i = 0; $i -lt 120; $i++) {
        if ($server.HasExited) { break }
        try { $null = Invoke-RestMethod "http://127.0.0.1:8082/health" -TimeoutSec 1; $ready = $true; break } catch { Start-Sleep -Milliseconds 300 }
    }
    if (!$ready) { throw "Python service did not start. Read bank-local/server-error.log." }
    $sipArgs = @((Join-Path $root "sip-demo/bin/Release/net10.0/Saarthi.Sip.dll"), "--bank-api")
    if ($Menu -eq "hr") { $sipArgs += "--hr-identity" }
    if ($ListenAddress -ne "auto") { $sipArgs += @("--ip", $ListenAddress) }
    Push-Location (Join-Path $root "sip-demo")
    try { & $dotnet @sipArgs } finally { Pop-Location }
} finally {
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id }
}
