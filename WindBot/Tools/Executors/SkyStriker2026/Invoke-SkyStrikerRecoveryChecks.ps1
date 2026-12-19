param(
    [Parameter(Mandatory = $true)][string]$BotExecutable,
    [Parameter(Mandatory = $true)][string]$CardDatabase,
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [switch]$RebuildSearchOnly
)
$ErrorActionPreference = 'Stop'
$binary = (Resolve-Path -LiteralPath $BotExecutable).Path
$database = (Resolve-Path -LiteralPath $CardDatabase).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Use a new evidence directory.' }
New-Item -ItemType Directory -Path $output | Out-Null
Copy-Item -LiteralPath (Split-Path $binary) -Destination (Join-Path $output 'runtime') -Recurse
$runtime = Join-Path $output 'runtime'
$copiedBinary = Join-Path $runtime (Split-Path $binary -Leaf)
$sourceHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $binary).Hash
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $copiedBinary).Hash -ne $sourceHash) {
    throw 'Copied test runtime differs from selected executable.'
}
Write-Output "Testing binary: $binary SHA256=$sourceHash"
$exe = Join-Path $runtime 'SkyStrikerRecoveryChecks.exe'
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:exe /platform:x64 `
    /r:System.Core.dll /r:System.Web.Extensions.dll "/r:$copiedBinary" "/out:$exe" `
    (Join-Path $PSScriptRoot 'SkyStrikerRecoveryChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Recovery harness compilation failed.' }
Push-Location $runtime
try {
    $options = @()
    if ($RebuildSearchOnly) { $options += '--rebuild-search' }
    & $exe $database (Join-Path $output 'report.json') @options | Tee-Object -FilePath (Join-Path $output 'decisions.log')
    $result = $LASTEXITCODE
} finally { Pop-Location }
Get-FileHash -Algorithm SHA256 -LiteralPath $binary, $database | Format-Table -AutoSize
if ($result -ne 0) { throw "Recovery checks failed: $output/report.json" }
