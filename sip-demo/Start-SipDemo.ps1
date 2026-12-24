param([string]$ListenAddress = 'auto', [string]$PackDirectory = 'packs/starter')
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$localDotnet = Join-Path $PSScriptRoot '.tools\dotnet\dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $localDotnet) { $localDotnet } else { (Get-Command dotnet -ErrorAction Stop).Source }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
& $dotnet build --configuration Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$serverArguments = @('bin\Release\net10.0\Saarthi.Sip.dll', '--pack', $PackDirectory)
if ($ListenAddress -ne 'auto') { $serverArguments += @('--ip', $ListenAddress) }
& $dotnet @serverArguments
if ($LASTEXITCODE -ne 0) { throw 'SIP demo stopped with an error. Check the message above.' }
