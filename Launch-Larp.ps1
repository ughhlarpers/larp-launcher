# LARP Launcher | Windows PowerShell 5.1 or PowerShell 7
[CmdletBinding()]
param(
    [string]$GameFolder,
    [ValidateSet('nvidia','amd')][string]$Gpu,
    [string]$Version,
    [switch]$AmdTest,
    [switch]$Play
)
$ErrorActionPreference='Stop'
if (!$GameFolder) { $GameFolder=Read-Host 'Folder containing your own game_scarlett_master.exe' }
$game=Get-Item -LiteralPath (Join-Path $GameFolder 'game_scarlett_master.exe')
if ($game.PSIsContainer) { throw 'Choose the game executable folder.' }
if ($AmdTest) {
    if ($Gpu -and $Gpu -ne "amd") { throw "AMD test builds require an AMD GPU selection." }
    $Gpu="amd"
}
if (!$Gpu) {
    $cards=@(Get-CimInstance Win32_VideoController | Select-Object -ExpandProperty Name)
    if ($cards -match 'NVIDIA') { $Gpu='nvidia' }
    elseif ($cards -match 'AMD|Radeon') { $Gpu='amd' }
    else { throw 'Specify -Gpu nvidia or -Gpu amd for a supported Windows GPU.' }
}
if ($Version -and $Version -notmatch '^v?\d+\.\d+\.\d+$') { throw 'Use a numeric runtime version.' }
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$repo='https://git.larpcity.xyz/larpcity/larp'
$api='https://git.larpcity.xyz/api/v1/repos/larpcity/larp/releases'
$headers=@{'User-Agent'='LarpLauncherScript'}
function Get-ReleaseChecksum($Release,$Asset) {
    $name=[regex]::Escape($Asset.name)
    $hashes=@(
        if ($Asset.digest -match '^sha256:([a-f0-9]{64})$') { $Matches[1].ToLowerInvariant() }
        foreach ($line in $Release.body -split '\r?\n') {
            if (($line -match ('^\s*'+$name+'\s+([a-f0-9]{64})\s*$')) -or
                ($line -match ('^\s*\|\s*`?'+$name+'`?\s*\|[^|]*\|\s*`?([a-f0-9]{64})`?\s*\|\s*$'))) {
                $Matches[1].ToLowerInvariant()
            }
        }
    )
    if (!$hashes.Count) {
        $sums=@($Release.assets | Where-Object { $_.name -ceq 'SHA256SUMS.txt' -and $_.size -gt 0 -and $_.size -le 64KB -and $_.browser_download_url -ceq "$repo/releases/download/$($Release.tag_name)/SHA256SUMS.txt" })
        if ($sums.Count -eq 1) {
            $body=(Invoke-WebRequest -UseBasicParsing $sums[0].browser_download_url -Headers $headers).Content
            if ($body -is [byte[]]) { $body=[Text.Encoding]::UTF8.GetString($body) }
            $hashes=@(foreach ($line in ($body -split '\r?\n')) {
                if ($line -match ('^\s*([a-f0-9]{64})\s+\*?'+$name+'\s*$')) { $Matches[1].ToLowerInvariant() }
            })
        }
    }
    $unique=@($hashes | Select-Object -Unique)
    if ($unique.Count -ne 1) { throw "Missing or conflicting SHA-256 for $($Asset.name) in the official release." }
    return $unique[0]
}
$pattern=if ($AmdTest) { '^v\d+\.\d+\.\d+-amd-(?:rc|test)\.\d+$' } elseif ($Gpu -eq 'amd') { '^v\d+\.\d+\.\d+(?:-amd)?$' } else { '^v\d+\.\d+\.\d+$' }
$asset=$null
for ($page=1;!$asset;$page++) {
    $rows=Invoke-RestMethod ("${api}?limit=50&page=$page") -Headers $headers
    foreach ($release in $rows) {
        if ($release.draft -or [bool]$release.prerelease -ne [bool]$AmdTest -or $release.tag_name -cnotmatch $pattern) { continue }
        $tag=$release.tag_name
        $base=$tag.Split('-')[0]
        if ($Version -and $base.TrimStart('v') -ne $Version.TrimStart('v')) { continue }
        $names=if ($Gpu -eq 'amd') { @("larp-$tag-windows-amd-FULL.zip","larp-$base-amd-windows-amd-FULL.zip","larp-$base-windows-amd-FULL.zip") } else { @("larp-$tag-windows-FULL.zip","larp-$tag-windows-nvidia-FULL.zip") }
        $asset=$release.assets | Where-Object { $names -ccontains $_.name -and $_.size -gt 0 -and $_.size -le 4GB -and $_.browser_download_url -ceq "$repo/releases/download/$tag/$($_.name)" } | Select-Object -First 1
        if ($asset) { break }
    }
    if ($rows.Count -lt 50) { break }
}
if (!$asset) { throw 'No matching Windows full package in the official LarpCity releases.' }
$checksum=Get-ReleaseChecksum $release $asset
$root=Join-Path $PSScriptRoot 'runtimes'
$dest=Join-Path $root "$tag-$Gpu"
$exe=Join-Path $dest 'larp.exe'
Write-Host "$Gpu | $tag | $($asset.name)"
if (!(Test-Path -LiteralPath $dest)) {
    [void][IO.Directory]::CreateDirectory($root)
    $stage=[IO.Directory]::CreateDirectory((Join-Path $root ('.setup-'+[guid]::NewGuid().ToString('N')))).FullName
    try {
        $zip=Join-Path $stage 'package.zip'
        Invoke-WebRequest -UseBasicParsing $asset.browser_download_url -OutFile $zip
        if ((Get-Item $zip).Length -ne $asset.size -or (Get-FileHash $zip -Algorithm SHA256).Hash -ne $checksum) { throw 'Download verification failed.' }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $unpack=Join-Path $stage 'package'
        $archive=[IO.Compression.ZipFile]::OpenRead($zip)
        try {
            if ($archive.Entries.Count -gt 50000 -or ($archive.Entries | Measure-Object Length -Sum).Sum -gt 4GB) { throw 'Unexpected package size.' }
            foreach ($entry in $archive.Entries) {
                $path=[IO.Path]::GetFullPath((Join-Path $unpack $entry.FullName))
                if (!$path.StartsWith($unpack+'\',[StringComparison]::OrdinalIgnoreCase) -or $entry.FullName.Contains(':')) { throw 'Unexpected archive path.' }
            }
        } finally { $archive.Dispose() }
        [IO.Compression.ZipFile]::ExtractToDirectory($zip,$unpack)
        $bins=@(Get-ChildItem -LiteralPath $unpack -Recurse -File -Filter larp.exe)
        if ($bins.Count -ne 1) { throw 'Expected one runtime executable.' }
        $bin=$bins[0].DirectoryName
        if (!(Test-Path -LiteralPath "$bin\D3D12\D3D12Core.dll") -or !@(Get-ChildItem -LiteralPath "$bin\shader-replace" -Filter *.dxil -File).Count) { throw 'Incomplete graphics runtime.' }
        [IO.Directory]::Move($bin,$dest)
    } finally {
        $checked=[IO.Path]::GetFullPath($stage)
        if ([IO.Path]::GetDirectoryName($checked) -eq [IO.Path]::GetFullPath($root) -and [IO.Path]::GetFileName($checked) -match '^\.setup-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $checked -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Installed runtime is incomplete. Move its version folder aside and retry.' }
Write-Host "Ready: $exe"
if ($Play) {
    $notice=Join-Path $dest 'first-launch-cache-notice.txt'
    if ($tag -match '^v1\.2\.4(?:-amd)?$' -and !(Test-Path -LiteralPath $notice)) {
        Write-Host 'LarpCity 1.2.4 rebuilds shaders on first use. This can take several minutes. The GUI also offers separate caches for each build.'
    }
    $info=New-Object Diagnostics.ProcessStartInfo
    $info.FileName=$exe
    $info.WorkingDirectory=$game.DirectoryName
    $info.UseShellExecute=$false
    $info.Arguments='run "'+$game.FullName+'" --execute'
    $info.EnvironmentVariables['LARP_GAME_DIR']=$game.DirectoryName
    $info.EnvironmentVariables['LARP_DATA_DIR']=Join-Path $PSScriptRoot 'profile\game-data'
    $info.EnvironmentVariables['LARP_CACHE_DIR']=Join-Path $PSScriptRoot 'profile\cache'
    [void][Diagnostics.Process]::Start($info)
    if ($tag -match '^v1\.2\.4(?:-amd)?$' -and !(Test-Path -LiteralPath $notice)) { Set-Content -LiteralPath $notice -Value shown }
}
