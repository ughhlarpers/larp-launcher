param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
$binary=(Resolve-Path -LiteralPath $Launcher).Path
$tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$root=(New-Item -ItemType Directory -Path (Join-Path $tempRoot ('larp-home-close-'+[guid]::NewGuid().ToString('N')))).FullName
$profile=Join-Path $root 'profile'
$runtime=Join-Path $root '1.3.0'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$gameFile=Join-Path $root 'test-title.exe'
$null=New-Item -ItemType Directory -Path $profile,(Join-Path $runtime 'D3D12'),(Join-Path $runtime 'shader-replace')
foreach($file in $gameFile,(Join-Path $root 'qa-fixture.txt'),(Join-Path $runtime 'D3D12\D3D12Core.dll'),(Join-Path $runtime 'shader-replace\test.dxil')){
    [IO.File]::WriteAllText($file,'synthetic QA file')
}
$paths=@{LARP_DATA_DIR=(Join-Path $root 'data');LARP_CACHE_DIR=(Join-Path $root 'cache')} | ConvertTo-Json -Compress
$settings=@($gameFile,'1.3.0','Game setting','windowed','Automatic','Series X','Windows stable (NVIDIA)','',$paths,'GitHub','False','[]','[]','False','','False','Ctrl + Alt + End','off')
[IO.File]::WriteAllText((Join-Path $profile 'settings.json'),(ConvertTo-Json -InputObject $settings -Compress))
[IO.File]::WriteAllText((Join-Path $profile 'last-play.json'),'{"Build":"1.3.0","Preset":{"Name":"Story","Build":"1.3.0","Mod":"no mod","AddOns":[]}}')
Copy-Item -LiteralPath $binary -Destination (Join-Path $root 'LarpLauncher.exe')
$source=Join-Path $PSScriptRoot 'HomeCloseTests.cs'
$driver=Join-Path $root 'HomeCloseTests.exe'
& $compiler /nologo /codepage:65001 /target:winexe "/out:$(Join-Path $runtime 'larp.exe')" /r:System.Drawing.dll /r:System.Windows.Forms.dll $source
if($LASTEXITCODE){throw 'Could not build the fake runtime.'}
$vodkaFixture=New-Item -ItemType Directory -Path (Join-Path $root 'vodka-0.5.2')
Copy-Item -LiteralPath (Join-Path $runtime 'larp.exe') -Destination (Join-Path $vodkaFixture.FullName 'vodka.exe')
& $compiler /nologo /codepage:65001 /target:exe "/out:$driver" /r:System.Drawing.dll /r:System.Windows.Forms.dll $source
if($LASTEXITCODE){throw 'Could not build the Home test.'}
$vodkaSetupFixture=New-Item -ItemType Directory -Path (Join-Path $root 'vodka-0.5.4')
Copy-Item -LiteralPath (Join-Path $runtime 'larp.exe') -Destination (Join-Path $vodkaSetupFixture.FullName 'vodka.exe')
$out=Join-Path $root 'stdout.txt'
$err=Join-Path $root 'stderr.txt'
$trial=Start-Process -FilePath $driver -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
try{
    $null=$trial.Handle # Keep the exit code available on Windows PowerShell 5.1.
    if(!$trial.WaitForExit(90000)){$trial.Kill();throw "Home test timed out. Diagnostics: $root"}
    $trial.WaitForExit()
    Get-Content -LiteralPath $out
    if($trial.ExitCode -ne 0){throw ((Get-Content -LiteralPath $err -Raw)+" Diagnostics: $root")}
    Write-Output "Tested executable SHA-256 $((Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash)"
}finally{$trial.Dispose()}
