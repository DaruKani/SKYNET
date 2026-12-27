[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BotExecutable,
    [Parameter(Mandatory = $true)][string]$Database,
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [string]$Compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)

$ErrorActionPreference = 'Stop'
$runtime = Split-Path -Parent (Resolve-Path -LiteralPath $BotExecutable).Path
$databasePath = (Resolve-Path -LiteralPath $Database).Path
$compilerPath = (Resolve-Path -LiteralPath $Compiler).Path
$fixture = Join-Path $PSScriptRoot 'OgdoadicChecks.cs'
$output = (New-Item -ItemType Directory -Path $OutputDirectory).FullName
foreach ($directory in @('Decks', 'Dialogs', 'x64')) {
    New-Item -ItemType Directory -Path (Join-Path $output $directory) | Out-Null
}
Copy-Item -LiteralPath $BotExecutable -Destination (Join-Path $output 'WindBot.exe')
foreach ($file in @('Decks/AI_Ogdoadic.ydk', 'Dialogs/default.json', 'x64/sqlite3.dll')) {
    Copy-Item -LiteralPath (Join-Path $runtime $file) -Destination (Join-Path $output $file)
}

Push-Location -LiteralPath $output
try {
    & $compilerPath /nologo /target:exe /platform:x64 /r:WindBot.exe /out:OgdoadicChecks.exe $fixture
    if ($LASTEXITCODE -ne 0) { throw 'Ogdoadic fixture compilation failed.' }
    & ./OgdoadicChecks.exe $databasePath | Tee-Object -FilePath 'checks.log'
    if ($LASTEXITCODE -ne 0) { throw 'Ogdoadic synthetic checks failed.' }
}
finally {
    Pop-Location
}
