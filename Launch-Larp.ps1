# LARP Launcher 0.5.3 | Windows PowerShell 5.1 or PowerShell 7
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
$rows=Invoke-RestMethod 'https://api.github.com/repos/larpcity/larp/releases?per_page=100' -Headers @{'User-Agent'='LarpLauncherScript/0.5.3'}
foreach ($release in $rows) {
    if ($release.draft -or [bool]$release.prerelease -ne [bool]$AmdTest) { continue }
    $pattern=if ($Gpu -eq 'amd') { '^v\d+\.\d+\.\d+(?:-amd(?:-test\.\d+)?)?$' } else { '^v\d+\.\d+\.\d+$' }
    if ($release.tag_name -notmatch $pattern -or ($AmdTest -and $release.tag_name -notmatch '-amd')) { continue }
    $tag=$release.tag_name
    if ($Version -and $tag.Split('-')[0].TrimStart('v') -ne $Version.TrimStart('v')) { continue }
    $names=if ($Gpu -eq 'amd') { @("larp-$tag-windows-amd-FULL.zip","larp-$($tag.Split('-')[0])-windows-amd-FULL.zip") } else { @("larp-$tag-windows-FULL.zip","larp-$tag-windows-nvidia-FULL.zip") }
    $asset=$release.assets | Where-Object { $names -ccontains $_.name -and $_.digest -match '^sha256:[a-f0-9]{64}$' -and $_.browser_download_url -ceq "https://github.com/larpcity/larp/releases/download/$tag/$($_.name)" } | Select-Object -First 1
    if ($asset) { break }
}
if (!$asset) { throw 'No matching verified Windows full package in the latest 100 release records.' }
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
        if ((Get-Item $zip).Length -ne $asset.size -or ('sha256:'+(Get-FileHash $zip -Algorithm SHA256).Hash) -ne $asset.digest) { throw 'Download verification failed.' }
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
