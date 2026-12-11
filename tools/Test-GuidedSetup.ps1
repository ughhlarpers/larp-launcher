param([Parameter(Mandatory=$true)][string]$Launcher, [string]$PreviewDirectory,[string]$VodkaFixture)
$ErrorActionPreference='Stop'
$binary=(Resolve-Path -LiteralPath $Launcher).Path
$tempParent=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')
$root=(New-Item -ItemType Directory -Path (Join-Path $tempParent ('larp-setup-qa-'+[guid]::NewGuid().ToString('N')))).FullName
$preview=$null
if($PreviewDirectory){$preview=(Get-Item -LiteralPath $PreviewDirectory -ErrorAction Stop).FullName}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source=Join-Path $PSScriptRoot 'GuidedSetupTests.cs'
$driver=Join-Path $root 'GuidedSetupTests.exe'
$marker=Join-Path $root 'guided-setup-qa.txt'
[IO.File]::WriteAllText($marker,'isolated guided setup fixture')
try {
    Copy-Item -LiteralPath $binary -Destination (Join-Path $root 'LarpLauncher.exe')
    if($VodkaFixture){
        Copy-Item -LiteralPath (Join-Path $VodkaFixture 'vodka.exe') -Destination (Join-Path $root 'fixture-vodka.exe')
        Copy-Item -LiteralPath (Join-Path $VodkaFixture 'bindings.ini') -Destination (Join-Path $root 'fixture-bindings.ini')
    }
    $references=@('/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
    & $compiler /nologo /codepage:65001 /target:exe "/out:$driver" @references $source
    if($LASTEXITCODE){throw 'Could not compile the UI test'}
    # The fake package installer and fake Inspector run only in this disposable profile.
    Copy-Item -LiteralPath $driver -Destination (Join-Path $root 'winget.exe')
    $graphicsDir=Join-Path $root 'sample game\data\ttdb\graphics'
    foreach($dir in $graphicsDir,(Join-Path $root 'incomplete game')) {
        $null=New-Item -ItemType Directory -Force -Path $dir
    }
    foreach($path in 'incomplete game\game_scarlett_master.exe','sample game\game_scarlett_master.exe') {
        [IO.File]::WriteAllText((Join-Path $root $path),'inert test file')
    }
    $graphics=[IO.File]::Create((Join-Path $graphicsDir 'ttdb_graphics.ttpf'))
    try{$graphics.SetLength(34411776)}finally{$graphics.Dispose()}
    $out=Join-Path $root 'stdout.txt'
    $err=Join-Path $root 'stderr.txt'
    $trial=Start-Process -FilePath $driver -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
    try{
        $null=$trial.Handle # Keep the exit code available on Windows PowerShell 5.1.
        if(!$trial.WaitForExit(65000)){$trial.Kill();Get-Content -LiteralPath $out,$err;throw 'The guided setup UI check timed out'}
        $trial.WaitForExit()
        Get-Content -LiteralPath $out
        if($trial.ExitCode -ne 0){throw (Get-Content -LiteralPath $err -Raw)}
    }finally{$trial.Dispose()}
    if($preview){
        foreach($name in 'guided-setup.png','nvidia-setup.png','controller-prompts.png'){
            $image=Join-Path $root $name
            if(Test-Path -LiteralPath $image){Copy-Item -LiteralPath $image -Destination (Join-Path $preview $name) -Force}
        }
    }
    Write-Output ("Tested executable SHA-256 "+(Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash)
}finally{
    $target=Get-Item -LiteralPath $root
    if($target.FullName -eq $root -and $target.Parent.FullName -eq $tempParent -and $target.Name -match '^larp-setup-qa-[0-9a-f]{32}$' -and !($target.Attributes -band [IO.FileAttributes]::ReparsePoint) -and (Test-Path -LiteralPath $marker -PathType Leaf)){
        Remove-Item -LiteralPath $target.FullName -Recurse -Force
    }
}
