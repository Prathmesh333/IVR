param([string]$PromptId='main')
$ErrorActionPreference='Stop'
$apiKey=[Console]::In.ReadToEnd().Trim()
if ($PromptId -notmatch '^[a-z0-9-]+$') { throw 'Invalid prompt ID' }
Add-Type -AssemblyName System.Net.Http
$client=[Net.Http.HttpClient]::new()
$client.Timeout=[TimeSpan]::FromSeconds(120)
$client.DefaultRequestHeaders.Add('x-goog-api-key',$apiKey)
try {
    $path=Join-Path $PSScriptRoot ('recordings-en\'+$PromptId+'.wav')
    $encoded=[Convert]::ToBase64String([IO.File]::ReadAllBytes($path))
    $payload=@{
        model='gemini-3.5-flash'
        input=@(@{type='text';text='Transcribe the attached English telephone announcement exactly as spoken. Return only its spoken words. Do not correct it, add words, or describe the audio.'},@{type='audio';mime_type='audio/wav';data=$encoded})
        response_format=@{type='text'}
    } | ConvertTo-Json -Depth 10 -Compress
    $response=$client.PostAsync('https://generativelanguage.googleapis.com/v1beta/interactions',[Net.Http.StringContent]::new($payload,[Text.Encoding]::UTF8,'application/json')).GetAwaiter().GetResult()
    $result=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
    if (-not $response.IsSuccessStatusCode) {
        @{ok=$false;status=[int]$response.StatusCode;code=$result.error.status}|ConvertTo-Json -Compress
        exit 1
    }
    $transcript=(@($result.steps | Where-Object {$_.type -eq 'model_output'} | ForEach-Object {$_.content} | Where-Object {$_.type -eq 'text'} | ForEach-Object {$_.text}) -join ' ').Trim()
    $review=@{prompt=$PromptId;method='Gemini audio transcription, not human listening';transcript=$transcript}
    $review | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot ('recordings-en\'+$PromptId+'.review.json')) -Encoding UTF8
    $review | ConvertTo-Json -Compress
} catch {
    @{ok=$false;errorType=$_.Exception.GetType().Name}|ConvertTo-Json -Compress
    exit 1
} finally { $client.Dispose();$apiKey=$null }
