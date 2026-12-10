param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference = 'Stop'
$binary = (Resolve-Path -LiteralPath $Launcher).Path
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$driver = Join-Path ([IO.Path]::GetTempPath()) ('larp-feed-tests-' + [guid]::NewGuid().ToString('N') + '.exe')
try {
    & $compiler /nologo /codepage:65001 "/out:$driver" "/r:$binary" (Join-Path $PSScriptRoot 'RuntimeFeedTests.cs')
    if ($LASTEXITCODE) { throw 'Could not build the release discovery tests.' }
    & $driver $binary
    if ($LASTEXITCODE) { throw 'Release discovery tests failed.' }
} finally {
    if (Test-Path -LiteralPath $driver -PathType Leaf) { Remove-Item -LiteralPath $driver }
}
