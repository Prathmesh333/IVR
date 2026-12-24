param(
    [Parameter(Mandatory=$true)][string]$InputWav,
    [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$PromptId,
    [string]$PackDirectory = 'packs/starter',
    [switch]$Replace
)
$ErrorActionPreference = 'Stop'
$inputPath = (Resolve-Path -LiteralPath $InputWav).Path
$packPath = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, $PackDirectory))
$manifest = Get-Content -LiteralPath (Join-Path $packPath 'pack.json') -Raw | ConvertFrom-Json
$outputDirectory = [IO.Path]::GetFullPath((Join-Path $packPath $manifest.AudioDirectory))
if (![string]::Equals($outputDirectory, $packPath, [StringComparison]::OrdinalIgnoreCase) -and !$outputDirectory.StartsWith($packPath.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'AudioDirectory must stay inside the selected pack.' }
$outputPath = Join-Path $outputDirectory ($PromptId + '.raw')
if ((Test-Path -LiteralPath $outputPath) -and !$Replace) { throw 'Prompt exists. Add -Replace to intentionally replace it.' }
$reader = [IO.BinaryReader]::new([IO.File]::OpenRead($inputPath))
try {
    if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(4)) -ne 'RIFF') { throw 'Not a RIFF WAV file.' }
    $null = $reader.ReadUInt32()
    if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(4)) -ne 'WAVE') { throw 'Not a WAV file.' }
    $validFormat = $false
    $pcm = $null
    while ($reader.BaseStream.Position + 8 -le $reader.BaseStream.Length) {
        $kind = [Text.Encoding]::ASCII.GetString($reader.ReadBytes(4))
        $length = $reader.ReadUInt32()
        $next = $reader.BaseStream.Position + $length + ($length % 2)
        if ($next -gt $reader.BaseStream.Length + 1) { throw 'Truncated WAV chunk.' }
        if ($kind -eq 'fmt ') {
            if ($length -lt 16) { throw 'Invalid WAV format chunk.' }
            $format = $reader.ReadUInt16(); $channels = $reader.ReadUInt16(); $rate = $reader.ReadUInt32()
            $null = $reader.ReadUInt32(); $null = $reader.ReadUInt16(); $bits = $reader.ReadUInt16()
            $validFormat = ($format -eq 1 -and $channels -eq 1 -and $rate -eq 8000 -and $bits -eq 16)
        } elseif ($kind -eq 'data') {
            if ($length -gt 32000000) { throw 'Recording exceeds the demo import limit.' }
            $pcm = $reader.ReadBytes([int]$length)
        }
        $reader.BaseStream.Position = $next
    }
    if (!$validFormat) { throw 'Export as WAV signed PCM 16-bit, mono, 8000 Hz first.' }
    if ($null -eq $pcm -or $pcm.Length -lt 320 -or $pcm.Length % 2) { throw 'Missing or invalid PCM audio.' }
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    [IO.File]::WriteAllBytes($outputPath, $pcm)
    Write-Output "Imported $PromptId ($($pcm.Length / 16000) seconds). Run --check-audio for this pack before starting."
} finally { $reader.Dispose() }
