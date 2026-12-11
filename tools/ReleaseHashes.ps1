[CmdletBinding(DefaultParameterSetName = 'Verify')]
param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory, ParameterSetName = 'Create')][switch]$Create,
    [Parameter(Mandatory, ParameterSetName = 'Create')][string[]]$Asset,
    [string[]]$Required = @('LarpLauncher.exe')
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Assert-AssetName([string]$Name) {
    if ($Name -notmatch '\A[A-Za-z0-9][A-Za-z0-9._-]*\z' -or
        $Name.EndsWith('.') -or $Name -ieq 'SHA256SUMS.txt' -or
        $Name -match '\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|\z)') {
        throw "Invalid release asset name: $Name"
    }
}

function Get-PlainFile([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Expected a regular file: $($item.Name)"
    }
    return $item
}

$root = Get-Item -LiteralPath $Directory -Force
if ($root -isnot [IO.DirectoryInfo]) { throw 'Supply a filesystem directory.' }
for ($parent = $root; $null -ne $parent; $parent = $parent.Parent) {
    if ($parent.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Release directory cannot be reached through a link: $($parent.Name)"
    }
}
$manifest = Join-Path $root.FullName 'SHA256SUMS.txt'
$expected = @{}
if ($Create) {
    foreach ($name in $Asset) {
        Assert-AssetName $name
        if ($expected.ContainsKey($name)) { throw "Duplicate release asset: $name" }
        $file = Get-PlainFile (Join-Path $root.FullName $name)
        $expected.Add($name, (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant())
    }
} else {
    $file = Get-PlainFile $manifest
    if ($file.Length -gt 32768) { throw 'Checksum manifest is too large.' }
    foreach ($line in Get-Content -LiteralPath $file.FullName) {
        if ($line -cnotmatch '\A([0-9A-Fa-f]{64})  (\S+)\z') { throw 'Invalid checksum record.' }
        $hash = $Matches[1]
        $name = $Matches[2]
        Assert-AssetName $name
        if ($expected.ContainsKey($name)) { throw "Duplicate release asset: $name" }
        $expected.Add($name, $hash)
    }
}
if ($expected.Count -eq 0) { throw 'No release assets were specified.' }
foreach ($name in $Required) {
    Assert-AssetName $name
    if (!$expected.ContainsKey($name)) { throw "Required release asset absent from checksums: $name" }
}

foreach ($name in ($expected.Keys | Sort-Object)) {
    $file = Get-PlainFile (Join-Path $root.FullName $name)
    if ((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ine $expected[$name]) {
        throw "SHA-256 mismatch: $name"
    }
    Write-Host "SHA-256 verified: $name"
}
if ($Create) {
    $lines = [string[]]@($expected.Keys | Sort-Object | ForEach-Object { "$($expected[$_])  $_" })
    $stream = [IO.File]::Open($manifest, [IO.FileMode]::CreateNew)
    try {
        $bytes = [Text.Encoding]::ASCII.GetBytes(($lines -join "`n") + "`n")
        $stream.Write($bytes, 0, $bytes.Length)
    } finally { $stream.Dispose() }
}
