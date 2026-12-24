param(
    [ValidateSet('Models','Generate','GenerateAll')][string]$Mode = 'Models',
    [string]$Model = 'gemini-3.8-flash-tts',
    [string]$Voice = 'Kore',
    [string]$PromptId = 'main'
)
$ErrorActionPreference = 'Stop'
# Credentials are read from a nonterminal stdin pipe, never a file or URL.
$apiKey = [Console]::In.ReadToEnd().Trim()
if ([string]::IsNullOrWhiteSpace($apiKey)) { throw 'Missing API key on stdin' }
Add-Type -AssemblyName System.Net.Http
$handler = [Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$client = [Net.Http.HttpClient]::new($handler)
$client.Timeout = [TimeSpan]::FromSeconds(180)
$client.DefaultRequestHeaders.Add('x-goog-api-key',$apiKey)
try {
    if ($Mode -eq 'Models') {
        $response = $client.GetAsync('https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000').GetAwaiter().GetResult()
    } else {
        if ($Mode -eq 'GenerateAll') {
            $allScripts = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'scripts.en.json') -Raw -Encoding UTF8 | ConvertFrom-Json
            foreach ($entry in $allScripts.PSObject.Properties) {
                $existing = Join-Path $PSScriptRoot ('recordings-en\' + $entry.Name + '.wav')
                if (Test-Path -LiteralPath $existing) {
                    @{ok=$true;prompt=$entry.Name;existing=$true} | ConvertTo-Json -Compress
                    continue
                }
                # The child receives the credential through stdin, not its arguments.
                $start = [Diagnostics.ProcessStartInfo]::new()
                $start.FileName = 'powershell.exe'
                $start.Arguments = '-NoProfile -File "' + $PSCommandPath + '" -Mode Generate -Model ' + $Model + ' -Voice ' + $Voice + ' -PromptId ' + $entry.Name
                $start.UseShellExecute=$false
                $start.CreateNoWindow=$true
                $start.RedirectStandardInput=$true
                $start.RedirectStandardOutput=$true
                $start.RedirectStandardError=$true
                $attempt=0
                do {
                    $attempt++
                    $child=[Diagnostics.Process]::Start($start)
                    $child.StandardInput.Write($apiKey)
                    $child.StandardInput.Close()
                    $result=$child.StandardOutput.ReadToEnd()
                    $null=$child.StandardError.ReadToEnd()
                    $child.WaitForExit()
                    Write-Output $result.Trim()
                    if ($child.ExitCode -eq 0) { break }
                    $receipt=$result | ConvertFrom-Json
                    # A confirmed quota rejection has no generated recording.
                    # Do not retry timeouts, unknown submissions, or other failures.
                    if ($receipt.httpStatus -ne 429 -or $receipt.message -match 'per day|daily|Free Tier' -or $attempt -ge 3) { exit 1 }
                    Start-Sleep -Seconds 60
                } while ($true)
                Start-Sleep -Seconds 8
            }
            exit 0
        }
        if ($PromptId -notmatch '^[a-z0-9-]+$') { throw 'Invalid prompt ID' }
        $scripts = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'scripts.en.json') -Raw -Encoding UTF8 | ConvertFrom-Json
        $words = $scripts.$PromptId
        if (-not $words) { throw 'Unknown prompt ID' }
        $outDir = Join-Path $PSScriptRoot 'recordings-en'
        New-Item -ItemType Directory -Force -Path $outDir | Out-Null
        $path = Join-Path $outDir ($PromptId + '.wav')
        if (Test-Path -LiteralPath $path) { throw 'Recording already exists; refusing to overwrite' }
        $payload = @{
            model=$Model
            input=@(@{type='user_input';content=@(@{type='text';text=$words;annotations=@(@{type='speech_metadata';style='Professional bank telephone announcer. Calm, warm, clear English with a natural Indian accent. Moderate pace. Short pauses between menu options. Consistent volume. No music, sound effects, extra words, or introductions.'})})})
            response_format=@{type='audio';mime_type='audio/wav';sample_rate=24000}
            generation_config=@{speech_config=@(@{voice=$Voice})}
        } | ConvertTo-Json -Depth 12 -Compress
        $body = [Net.Http.StringContent]::new($payload,[Text.Encoding]::UTF8,'application/json')
        $response = $client.PostAsync('https://generativelanguage.googleapis.com/v1beta/interactions',$body).GetAwaiter().GetResult()
    }
    $json = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
    if (-not $response.IsSuccessStatusCode) {
        # Do not expose response messages, request headers, or the credential.
        $safeMessage=([string]$json.error.message).Replace($apiKey,'[redacted]')
        $receipt=@{ok=$false;prompt=$PromptId;time=(Get-Date).ToString('o');httpStatus=[int]$response.StatusCode;status=$json.error.status;code=$json.error.code;message=$safeMessage} | ConvertTo-Json -Compress
        if ($Mode -ne 'Models') { Add-Content -LiteralPath (Join-Path $PSScriptRoot 'generation-progress.en.jsonl') -Value $receipt -Encoding UTF8 }
        Write-Output $receipt
        exit 1
    }
    if ($Mode -eq 'Models') {
        @{ok=$true;models=@($json.models | Where-Object {$_.name -match 'tts|flash'} | Select-Object name,displayName,supportedGenerationMethods)} | ConvertTo-Json -Depth 6
    } else {
        $parts = @($json.steps | Where-Object {$_.type -eq 'model_output'} | ForEach-Object {$_.content} | Where-Object {$_.type -eq 'audio'})
        if ($parts.Count -ne 1 -or -not $parts[0].data) { throw 'Expected one generated audio output' }
        $bytes = [Convert]::FromBase64String($parts[0].data)
        if ($bytes.Length -lt 44 -or [Text.Encoding]::ASCII.GetString($bytes,0,4) -ne 'RIFF') { throw 'Expected a WAV response' }
        [IO.File]::WriteAllBytes($path,$bytes)
        $receipt=@{ok=$true;prompt=$PromptId;time=(Get-Date).ToString('o');path=$path;bytes=$bytes.Length;model=$Model;voice=$Voice} | ConvertTo-Json -Compress
        Add-Content -LiteralPath (Join-Path $PSScriptRoot 'generation-progress.en.jsonl') -Value $receipt -Encoding UTF8
        Write-Output $receipt
    }
} catch {
    @{ok=$false;errorType=$_.Exception.GetType().Name} | ConvertTo-Json -Compress
    exit 1
} finally {
    $client.Dispose();$handler.Dispose();$apiKey=$null
}
