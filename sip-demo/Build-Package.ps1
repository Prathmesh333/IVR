param([string]$Runtime = 'win-x64')
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$localDotnet = Join-Path $PSScriptRoot '.tools\dotnet\dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $localDotnet) { $localDotnet } else { (Get-Command dotnet -ErrorAction Stop).Source }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$folder = Join-Path $repo "dist\Saarthi-IVR-$Runtime-$stamp"
New-Item -ItemType Directory -Path $folder -Force | Out-Null
& $dotnet publish (Join-Path $PSScriptRoot 'Saarthi.Sip.csproj') -c Release -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -o $folder
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
# Explicit allowlist: distribute only the app and neutral templates, never user data.
foreach ($name in @('appsettings.json','Import-Wav.ps1')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $folder
}
$starter = Join-Path $folder 'packs\starter'
New-Item -ItemType Directory -Path (Join-Path $starter 'audio') -Force | Out-Null
foreach ($template in @('pack.json','menu.json','README.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "packs\starter\$template") -Destination $starter
}
Copy-Item -LiteralPath (Join-Path $repo 'docs\MANUAL-GUIDE.md') -Destination (Join-Path $folder 'README.md')
Copy-Item -LiteralPath (Join-Path $repo 'docs\CUSTOM-MENUS.md') -Destination $folder
$assets = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'obj\project.assets.json') -Raw | ConvertFrom-Json
$licenses = Join-Path $folder 'third-party-notices'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
$notices = @('# Included .NET/NuGet components', '', 'Original package license files are copied below when supplied by the package.', '')
foreach ($library in $assets.libraries.PSObject.Properties) {
    if ($library.Value.type -ne 'package') { continue }
    $notices += "- $($library.Name): https://www.nuget.org/packages/$($library.Name)"
    foreach ($cache in $assets.packageFolders.PSObject.Properties.Name) {
        $packageRoot = Join-Path $cache $library.Value.path
        if (!(Test-Path -LiteralPath $packageRoot)) { continue }
        $destination = Join-Path $licenses ($library.Name.Replace('/', '-'))
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        Get-ChildItem -LiteralPath $packageRoot -File | Where-Object { $_.Name -match '^(LICENSE|LICENCE|NOTICE|COPYING|THIRD-PARTY)' } | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $destination
        }
    }
}
$notices += @('', 'No voice recordings or custom audio packs are included.')
$notices | Set-Content -LiteralPath (Join-Path $folder 'THIRD-PARTY-NOTICES.md') -Encoding UTF8
$configPath = Join-Path $folder 'appsettings.json'
$config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
$config.ListenAddress = 'auto'
if ($config.PSObject.Properties.Name -contains 'Remote') { $config.PSObject.Properties.Remove('Remote') }
$config | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $configPath -Encoding UTF8
@('@echo off','cd /d "%~dp0"','Saarthi.Sip.exe %*','pause') | Set-Content -LiteralPath (Join-Path $folder 'Start-Server.cmd') -Encoding ASCII
@('@echo off','cd /d "%~dp0"','Saarthi.Sip.exe --validate-menu %*','pause') | Set-Content -LiteralPath (Join-Path $folder 'Validate-Menu.cmd') -Encoding ASCII
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'package\Enable-Phone-Access.ps1') -Destination $folder
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'package\Enable-Phone-Access.cmd') -Destination $folder
$audioFiles = Get-ChildItem -LiteralPath $folder -Recurse -File | Where-Object { $_.Extension -in @('.raw','.wav','.mp3','.ogg','.flac','.m4a') }
if ($audioFiles) { throw 'Package must contain no voice recordings.' }
$archive = $folder + '.zip'
Compress-Archive -Path (Join-Path $folder '*') -DestinationPath $archive
Get-FileHash -LiteralPath $archive -Algorithm SHA256 | ForEach-Object { "$($_.Hash)  $([IO.Path]::GetFileName($archive))" } | Set-Content -LiteralPath ($archive + '.sha256') -Encoding ASCII
Write-Output "Portable package: $archive"
