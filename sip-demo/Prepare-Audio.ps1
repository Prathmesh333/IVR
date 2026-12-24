param([string]$RecordingsDirectory = (Join-Path $PSScriptRoot 'recordings'))
$ErrorActionPreference = 'Stop'
$ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
$output = Join-Path $PSScriptRoot 'audio'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$plan = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'audio-plan.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$missing = [Collections.Generic.List[string]]::new()

foreach ($batch in $plan) {
    $source = Join-Path $RecordingsDirectory ($batch.name + '.wav')
    if (-not (Test-Path -LiteralPath $source)) { $missing.Add($source); continue }
    foreach ($clip in $batch.clips) {
        $destination = Join-Path $output ($clip.id + '.raw')
        # Copies only existing speech, converts to telephone PCM, and trims the
        # scheduled inter-prompt silence. Never synthesizes replacement speech.
        & $ffmpeg -hide_banner -loglevel error -y -ss $clip.start -t ($clip.end - $clip.start) -i $source -vn -ac 1 -ar 8000 -af 'silenceremove=start_periods=1:start_duration=0.02:start_threshold=-48dB:stop_periods=-1:stop_duration=0.8:stop_threshold=-48dB:stop_silence=0.3,apad=pad_dur=0.15' -f s16le $destination
        if ($LASTEXITCODE -ne 0) { throw "Audio conversion failed: $($clip.id)" }
    }
}

# Main menu and nine submenus share the browser demo's existing recordings.
$menus = @('main','accounts','balance','cards','payments','loans','deposits','digital','complaints','branches')
foreach ($id in $menus) {
    $candidates = @(
        (Join-Path $RecordingsDirectory ($id + '.wav')),
        (Join-Path $RecordingsDirectory ($id + '.mp3')),
        (Join-Path $PSScriptRoot ("..\web\audio\$id.wav")),
        (Join-Path $PSScriptRoot ("..\web\audio\$id.mp3"))
    )
    $source = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $source) { $missing.Add("$id.wav or $id.mp3"); continue }
    & $ffmpeg -hide_banner -loglevel error -y -i $source -vn -ac 1 -ar 8000 -f s16le (Join-Path $output ($id + '.raw'))
    if ($LASTEXITCODE -ne 0) { throw "Audio conversion failed: $id" }
}
if ($missing.Count -gt 0) {
    Write-Output 'Some source recordings are missing. The server will not start until all required prompts exist:'
    $missing | ForEach-Object { Write-Output "  $_" }
    exit 1
}
Write-Output 'Converted the recordings. Listen to every extracted prompt before presenting.'
