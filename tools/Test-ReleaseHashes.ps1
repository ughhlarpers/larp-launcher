$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$verify = Join-Path $PSScriptRoot 'ReleaseHashes.ps1'
$root = Join-Path ([IO.Path]::GetTempPath()) ('larp-hash-fixture-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
$exe = Join-Path $root 'LarpLauncher.exe'
$zip = Join-Path $root 'example-installer.zip'
$manifest = Join-Path $root 'SHA256SUMS.txt'

function Expect-Reject([string]$Why, [scriptblock]$Action) {
    try { & $Action } catch {
        if ($_.Exception.Message -notmatch $Why) { throw }
        Write-Host "Expected failure: $($_.Exception.Message)"
        return
    }
    throw "Unexpected success: $Why"
}

try {
    [IO.File]::WriteAllText($exe, 'Not an executable; hash fixture only.')
    [IO.File]::WriteAllText($zip, 'Not an archive; hash fixture only.')
    & $verify -Directory $root -Create -Asset 'LarpLauncher.exe','example-installer.zip'
    & $verify -Directory $root -Required 'LarpLauncher.exe','example-installer.zip'
    $original = [IO.File]::ReadAllText($manifest)
    Expect-Reject 'already exists' { & $verify -Directory $root -Create -Asset 'LarpLauncher.exe' }
    if ([IO.File]::ReadAllText($manifest) -cne $original) { throw 'Creation clobbered a manifest.' }

    [IO.File]::AppendAllText($zip, '-changed')
    Expect-Reject 'SHA-256 mismatch' { & $verify -Directory $root }
    [IO.File]::Delete($zip)
    Expect-Reject 'Cannot find path' { & $verify -Directory $root }

    $record = (Get-Content -LiteralPath $manifest | Where-Object { $_ -like '*  LarpLauncher.exe' })
    [IO.File]::WriteAllLines($manifest, [string[]]@($record, ($record.ToLowerInvariant())))
    Expect-Reject 'Duplicate release asset' { & $verify -Directory $root }

    [IO.File]::WriteAllLines($manifest, [string[]]@($record.Replace('LarpLauncher.exe', '..\outside.exe')))
    Expect-Reject 'Invalid release asset name' { & $verify -Directory $root }

    [IO.File]::WriteAllLines($manifest, [string[]]@($record.Replace('LarpLauncher.exe', 'CON.txt')))
    Expect-Reject 'Invalid release asset name' { & $verify -Directory $root }

    [IO.File]::WriteAllLines($manifest, [string[]]@($record))
    Expect-Reject 'Required release asset absent' { & $verify -Directory $root -Required 'LarpLauncher.exe','example-installer.zip' }
    & $verify -Directory $root
    Write-Host 'Release hash fixture passed.'
} finally {
    [IO.File]::Delete($exe)
    [IO.File]::Delete($zip)
    [IO.File]::Delete($manifest)
    [IO.Directory]::Delete($root)
}
