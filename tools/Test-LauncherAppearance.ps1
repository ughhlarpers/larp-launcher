param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
$binary=(Get-Item -LiteralPath $Launcher).FullName
$temp=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$root=(New-Item -ItemType Directory -Path (Join-Path $temp ('larp-accent-qa-'+[guid]::NewGuid().ToString('N')))).FullName
$marker=Join-Path $root 'appearance-fixture.txt'
[IO.File]::WriteAllText($marker,'disposable appearance test')
try{
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $driver=Join-Path $root 'LauncherAppearanceTests.exe'
    & $compiler /nologo /codepage:65001 /target:exe "/out:$driver" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'LauncherAppearanceTests.cs')
    if($LASTEXITCODE){throw 'Could not compile LauncherAppearanceTests'}
    Copy-Item -LiteralPath $binary -Destination (Join-Path $root 'LarpLauncher.exe')
    $stdout=Join-Path $root 'stdout.txt'
    $stderr=Join-Path $root 'stderr.txt'
    foreach($scenario in 'choose','restart','disabled'){
        $proc=Start-Process -FilePath $driver -ArgumentList $scenario -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
        try{
            $null=$proc.Handle
            if(!$proc.WaitForExit(45000)){$proc.Kill();throw 'Launcher appearance fixture timed out'}
            $proc.WaitForExit()
            Get-Content -LiteralPath $stdout
            if($proc.ExitCode -ne 0){throw (Get-Content -Raw -LiteralPath $stderr)}
        }finally{$proc.Dispose()}
    }
    Write-Output ("Tested executable SHA-256 "+(Get-FileHash -LiteralPath $binary).Hash)
} finally{
    $item=Get-Item -LiteralPath $root
    if($item.Parent.FullName -eq $temp -and $item.Name -match '^larp-accent-qa-[0-9a-f]{32}$' -and
        !($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -and (Test-Path -LiteralPath $marker -PathType Leaf)){
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }
}
