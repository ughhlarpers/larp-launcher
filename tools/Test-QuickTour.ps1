param([Parameter(Mandatory=$true)][string]$Launcher, [string]$PreviewDirectory)
$ErrorActionPreference='Stop'
$binary=(Get-Item -LiteralPath $Launcher).FullName
$preview=$null
if($PreviewDirectory){$preview=(Get-Item -LiteralPath $PreviewDirectory -ErrorAction Stop).FullName}
$temp=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$root=(New-Item -ItemType Directory -Path (Join-Path $temp ('larp-tour-qa-'+[guid]::NewGuid().ToString('N')))).FullName
$marker=Join-Path $root 'test-root.txt'
[IO.File]::WriteAllText($marker,'disposable quick tour test')

function Run-Scenario([string]$dir,[string]$scenario){
    $stdout=Join-Path $dir 'stdout.txt'
    $stderr=Join-Path $dir 'stderr.txt'
    $proc=Start-Process -FilePath (Join-Path $dir 'QuickTourTests.exe') -ArgumentList $scenario -WorkingDirectory $dir -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    try{
        $null=$proc.Handle # Keep the exit code available on Windows PowerShell 5.1.
        if(!$proc.WaitForExit(45000)){$proc.Kill();throw "Quick tour timed out: $scenario"}
        $proc.WaitForExit()
        Get-Content -LiteralPath $stdout
        if($proc.ExitCode -ne 0){throw (Get-Content -Raw -LiteralPath $stderr)}
    }finally{$proc.Dispose()}
}

try{
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $driver=Join-Path $root 'QuickTourTests.exe'
    & $compiler /nologo /codepage:65001 /target:exe "/out:$driver" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'QuickTourTests.cs')
    if($LASTEXITCODE){throw 'Could not compile QuickTourTests'}
    foreach($kind in 'fresh','existing'){
        $dir=(New-Item -ItemType Directory -Path (Join-Path $root $kind)).FullName
        Copy-Item -LiteralPath $driver -Destination $dir
        Copy-Item -LiteralPath $binary -Destination (Join-Path $dir 'LarpLauncher.exe')
        [IO.File]::WriteAllText((Join-Path $dir 'quick-tour-fixture.txt'),'disposable fixture')
        if($kind -eq 'existing'){
            $profile=(New-Item -ItemType Directory -Path (Join-Path $dir 'profile')).FullName
            $runtime=Join-Path $dir '1.3.0'
            $gameFile=Join-Path $dir 'test-title.exe'
            $null=New-Item -ItemType Directory -Path (Join-Path $runtime 'D3D12'),(Join-Path $runtime 'shader-replace')
            foreach($fixture in $gameFile,(Join-Path $runtime 'larp.exe'),(Join-Path $runtime 'D3D12\D3D12Core.dll'),(Join-Path $runtime 'shader-replace\test.dxil')){
                [IO.File]::WriteAllText($fixture,'inert fixture')
            }
            $overrides=@{LARP_DATA_DIR=(Join-Path $dir 'data');LARP_CACHE_DIR=(Join-Path $dir 'cache')} | ConvertTo-Json -Compress
            $settings=@($gameFile,'1.3.0','Game setting','windowed','Automatic','Series X','Windows stable (NVIDIA)','',$overrides,'GitHub','False','[]','[]','False','','False','Ctrl + Alt + End','off')
            [IO.File]::WriteAllText((Join-Path $profile 'settings.json'),(ConvertTo-Json -InputObject $settings -Compress))
            [IO.File]::WriteAllText((Join-Path $profile 'presets.json'),'[{"Name":"Weekend drive","Build":"1.3.0","Mod":"no mod"},{},{}]')
            [IO.File]::WriteAllText((Join-Path $profile 'last-play.json'),'{"Build":"1.3.0","Preset":{"Name":"Weekend drive","Build":"1.3.0","Mod":"no mod","AddOns":[]}}')
            $original=@{}
            foreach($file in (Get-ChildItem -File -LiteralPath $profile)){
                $original[$file.FullName]=@((Get-FileHash -LiteralPath $file.FullName).Hash,$file.LastWriteTimeUtc.Ticks)
            }
        }
        Run-Scenario $dir $kind
        Run-Scenario $dir 'returning'
        if($kind -eq 'fresh' -and $preview){
            foreach($name in 'quick-tour-invite.png','quick-tour-home.png','quick-tour-library.png','quick-tour-settings.png','settings-compact.png'){
                Copy-Item -LiteralPath (Join-Path $dir $name) -Destination (Join-Path $preview $name) -Force
            }
        }
        if($kind -eq 'existing'){
            foreach($key in $original.Keys){
                if((Get-FileHash -LiteralPath $key).Hash -ne $original[$key][0] -or
                    (Get-Item -LiteralPath $key).LastWriteTimeUtc.Ticks -ne $original[$key][1]){
                    throw "The tour changed an existing profile file: $([IO.Path]::GetFileName($key))"
                }
            }
            Write-Output 'PASS original settings, presets and last-played file hashes and timestamps preserved'
        }
    }
    Write-Output ("Tested executable SHA-256 "+(Get-FileHash -LiteralPath $binary).Hash)
} finally{
    $item=Get-Item -LiteralPath $root
    if($item.Parent.FullName -eq $temp -and $item.Name -match '^larp-tour-qa-[0-9a-f]{32}$' -and
        !($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -and (Test-Path -LiteralPath $marker -PathType Leaf)){
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }
}
