param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
$binary=(Get-Item -LiteralPath $Launcher).FullName
$temp=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$root=(New-Item -ItemType Directory -Path (Join-Path $temp ('larp-chrome-qa-'+[guid]::NewGuid().ToString('N')))).FullName
$marker=Join-Path $root 'chrome-fixture.txt'
[IO.File]::WriteAllText($marker,'disposable window test')
try{
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $driver=Join-Path $root 'WindowChromeTests.exe'
    & $compiler /nologo /codepage:65001 /target:exe "/out:$driver" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'WindowChromeTests.cs')
    if($LASTEXITCODE){throw 'Could not compile WindowChromeTests'}
    Copy-Item -LiteralPath $binary -Destination (Join-Path $root 'LarpLauncher.exe')
    $stdout=Join-Path $root 'stdout.txt'
    $stderr=Join-Path $root 'stderr.txt'
    $proc=Start-Process -FilePath $driver -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    try{
        $null=$proc.Handle
        if(!$proc.WaitForExit(45000)){$proc.Kill();throw 'Window chrome fixture timed out'}
        $proc.WaitForExit()
        Get-Content -LiteralPath $stdout
        if($proc.ExitCode -ne 0){throw (Get-Content -Raw -LiteralPath $stderr)}
    }finally{$proc.Dispose()}
    Write-Output ("Tested executable SHA-256 "+(Get-FileHash -LiteralPath $binary).Hash)
} finally{
    $item=Get-Item -LiteralPath $root
    if($item.Parent.FullName -eq $temp -and $item.Name -match '^larp-chrome-qa-[0-9a-f]{32}$' -and
        !($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -and (Test-Path -LiteralPath $marker -PathType Leaf)){
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }
}
