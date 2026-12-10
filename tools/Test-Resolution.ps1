param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
$binary=(Get-Item -LiteralPath $Launcher).FullName
$tempParent=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$root=(New-Item -ItemType Directory -Path (Join-Path $tempParent ('larp-resolution-'+[guid]::NewGuid().ToString('N')))).FullName
$marker=Join-Path $root 'resolution-qa.marker'
[IO.File]::WriteAllText($marker,'isolated resolution test')
try {
    $profile=Join-Path $root 'profile'
    $runtime=Join-Path $root '1.3.0'
    $null=New-Item -ItemType Directory -Path $profile,(Join-Path $runtime 'D3D12'),(Join-Path $runtime 'shader-replace')
    $game=Join-Path $root 'test-title.exe'
    foreach($file in $game,(Join-Path $runtime 'D3D12\D3D12Core.dll'),(Join-Path $runtime 'shader-replace\test.dxil')){
        [IO.File]::WriteAllText($file,'synthetic fixture')
    }
    $options=@{LARP_DATA_DIR=(Join-Path $root 'data');LARP_CACHE_DIR=(Join-Path $root 'cache');larp_resolution='2560x1440';larp_native_output='3840x2160'} | ConvertTo-Json -Compress
    $settings=@($game,'1.3.0','Game setting','windowed','Automatic','Series X','Windows stable (NVIDIA)','',$options,'GitHub','False','[]','[]','False','','False','Ctrl + Alt + End','off')
    [IO.File]::WriteAllText((Join-Path $profile 'settings.json'),(ConvertTo-Json -InputObject $settings -Compress))
    Copy-Item -LiteralPath $binary -Destination (Join-Path $root 'LarpLauncher.exe')

    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $testExe=Join-Path $root 'ResolutionTests.exe'
    & $compiler /nologo /codepage:65001 "/out:$testExe" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'ResolutionTests.cs')
    if($LASTEXITCODE){throw 'Could not compile resolution fixture'}
    Copy-Item -LiteralPath $testExe -Destination (Join-Path $runtime 'larp.exe')
    foreach($scenario in 'game-setting','defaults','preset','replay','recommended'){
        & $testExe $scenario
        if($LASTEXITCODE){throw "Resolution check failed for $scenario"}
    }
} finally {
    $target=Get-Item -LiteralPath $root
    if($target.Parent.FullName -eq $tempParent -and $target.Name -match '^larp-resolution-[0-9a-f]{32}$' -and !($target.Attributes -band [IO.FileAttributes]::ReparsePoint) -and (Test-Path -LiteralPath $marker -PathType Leaf)){
        Remove-Item -LiteralPath $target.FullName -Recurse -Force
    }
}
