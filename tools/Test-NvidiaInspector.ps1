$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath (Join-Path (Split-Path $PSScriptRoot -Parent) 'NvidiaInspector.cs') -Raw
$source += @'

public static class InspectorDiscoveryTest {
    public static string Find(string[] registered, string[] winget, string[] portable) {
        return NvidiaInspector.FindIn(registered, winget, portable);
    }
    public static string OnThisPC() { return NvidiaInspector.Find(); }
}
'@
Add-Type -TypeDefinition $source
$tempParent = (Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$fixtureName = 'larp-inspector-test-' + [guid]::NewGuid().ToString('N')
$fixture = (New-Item -ItemType Directory -Path (Join-Path $tempParent $fixtureName)).FullName
function PlaceFile([string]$path) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
    [IO.File]::WriteAllText($path, 'Fixture only. Never executed.')
    return $path
}
function Check([string]$expected, [string]$reason) {
    $actual = [string][InspectorDiscoveryTest]::Find($registered, @($userRoot, $machineRoot), @($manual))
    if ($actual -ne $expected) { throw "$reason. Expected '$expected', found '$actual'." }
}
try {
    $exe = 'nvidiaProfileInspector.exe'
    $package = "Packages\Orbmu2k.nvidiaProfileInspector_Microsoft.Winget.Source_8wekyb3d8bbwe\$exe"
    $registered = @('relative-folder', (Join-Path $fixture 'old-install'), (Join-Path $fixture 'custom-install'))
    $userRoot = Join-Path $fixture 'User\Microsoft\WinGet'
    $machineRoot = Join-Path $fixture 'Machine\WinGet'
    $manual = Join-Path $fixture 'Program Files (x86)\nvidiaProfileInspector'
    $null = PlaceFile (Join-Path $fixture "relative-folder\$exe")
    $null = PlaceFile (Join-Path $userRoot "Packages\UnrelatedPackage\$exe")
    Push-Location -LiteralPath $fixture
    try { Check '' 'Unrelated packages and the current directory must never supply an executable' }
    finally { Pop-Location }
    $legacy = PlaceFile (Join-Path $manual $exe)
    Check $legacy 'Find the manually installed copy'
    $originalLink = PlaceFile (Join-Path $machineRoot "Links\$exe")
    Check $originalLink 'Find the original WinGet alias'
    $shortLink = PlaceFile (Join-Path $userRoot 'Links\nvpi.exe')
    Check $shortLink 'Find the documented WinGet command alias'
    $machine = PlaceFile (Join-Path $machineRoot $package)
    Check $machine 'Prefer the installed machine package to an alias'
    $user = PlaceFile (Join-Path $userRoot $package)
    Check $user 'Prefer the user package when both scopes are installed'
    $custom = PlaceFile (Join-Path $registered[2] $exe)
    Check $custom 'Recheck after install and recognize a custom registered location despite a stale entry'
    Write-Output 'PASS: fresh install discovery, per-user and system WinGet packages, both aliases, custom registration, manual install and stale paths.'
    if ([InspectorDiscoveryTest]::OnThisPC()) { Write-Output 'Read-only check: located an existing Inspector installation on this PC.' }
} finally {
    $actualFolder = Get-Item -LiteralPath $fixture
    if ($actualFolder.Parent.FullName -eq $tempParent -and $actualFolder.Name -eq $fixtureName -and
        ($actualFolder.Attributes -band [IO.FileAttributes]::ReparsePoint) -eq 0) {
        Remove-Item -LiteralPath $actualFolder.FullName -Recurse -Force
    }
}
