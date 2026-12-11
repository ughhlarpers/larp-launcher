param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
$binary=(Resolve-Path -LiteralPath $Launcher).Path
$parent=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$root=(New-Item -ItemType Directory -Path (Join-Path $parent ('larp-game-badge-qa-'+[guid]::NewGuid().ToString('N')))).FullName
$marker=Join-Path $root 'isolated-badge-fixture.txt'
[IO.File]::WriteAllText($marker,'Synthetic game badge fixture')
try{
    Copy-Item -LiteralPath $binary -Destination (Join-Path $root 'LarpLauncher.exe')
    $driver=Join-Path $root 'GameBadgeTests.exe'
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /codepage:65001 "/out:$driver" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'GameBadgeTests.cs')
    if($LASTEXITCODE){throw 'Game badge test harness did not compile.'}
    $out=Join-Path $root 'stdout.txt'
    $err=Join-Path $root 'stderr.txt'
    $trial=Start-Process -FilePath $driver -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
    try{
        $null=$trial.Handle
        if(!$trial.WaitForExit(25000)){$trial.Kill();throw 'Game badge check timed out.'}
        $trial.WaitForExit()
        Get-Content -LiteralPath $out
        if($trial.ExitCode -ne 0){throw (Get-Content -LiteralPath $err -Raw)}
    }finally{$trial.Dispose()}
}finally{
    $target=Get-Item -LiteralPath $root
    if($target.FullName -eq $root -and $target.Parent.FullName -eq $parent -and $target.Name -match '^larp-game-badge-qa-[0-9a-f]{32}$' -and !($target.Attributes -band [IO.FileAttributes]::ReparsePoint) -and (Test-Path -LiteralPath $marker -PathType Leaf)){
        Remove-Item -LiteralPath $target.FullName -Recurse -Force
    }
}