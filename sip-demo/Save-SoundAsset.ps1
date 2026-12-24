# Receives an authorized Sound resource link through nonterminal stdin.
# Uses Windows/.NET certificate validation; never disables TLS verification.
param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
try {
    $asset = [Console]::In.ReadToEnd() | ConvertFrom-Json
    $download = [uri]$asset._meta.'openai/downloadUrl'
    if ($asset.type -ne 'resource_link' -or $download.Scheme -ne 'https' -or $download.Host -notmatch '^sdmnt[a-z0-9]+\.oaiusercontent\.com$') { throw 'Invalid resource' }
    if ($asset.name -notmatch '^(music|sound)-[0-9]{1,3}(\.[0-9]{1,2})?s-[0-9a-f]{12}\.(wav|dat)$') { throw 'Invalid filename' }
    if ([long]$asset.size -le 0 -or [long]$asset.size -gt 116000000) { throw 'Invalid size' }
    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
    $destination = Join-Path $OutputDirectory $asset.name
    if (Test-Path -LiteralPath $destination) {
        if ((Get-Item -LiteralPath $destination).Length -eq [long]$asset.size) {
            @{path=$destination;bytes=[long]$asset.size;existing=$true} | ConvertTo-Json -Compress
            exit 0
        }
        throw 'Existing file has unexpected size'
    }
    Add-Type -AssemblyName System.Net.Http
    $handler = [System.Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect = $false
    $client = [System.Net.Http.HttpClient]::new($handler)
    $client.Timeout = [TimeSpan]::FromSeconds(90)
    try {
        $response = $client.GetAsync($download).GetAwaiter().GetResult()
        if ([int]$response.StatusCode -ne 200) { throw "HTTP status $([int]$response.StatusCode)" }
        $bytes = $response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
        if ($bytes.LongLength -ne [long]$asset.size) { throw 'Unexpected download size' }
        $stream = [IO.File]::Open($destination, [IO.FileMode]::CreateNew)
        try { $stream.Write($bytes,0,$bytes.Length) } finally { $stream.Dispose() }
        @{path=$destination;bytes=$bytes.LongLength;existing=$false} | ConvertTo-Json -Compress
    } finally { $client.Dispose(); $handler.Dispose() }
} catch {
    # Exception messages can contain signed URLs. Report types only.
    $types = [Collections.Generic.List[string]]::new()
    $exception = $_.Exception
    while ($null -ne $exception) { $types.Add($exception.GetType().Name); $exception=$exception.InnerException }
    @{error='Sound asset could not be saved';types=$types.ToArray()} | ConvertTo-Json -Compress
    exit 1
}
