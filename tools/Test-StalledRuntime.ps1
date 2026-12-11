param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
$binary=(Resolve-Path -LiteralPath $Launcher).Path
# Exercise the same .NET Framework Process/WMI implementation as the Windows launcher.
if ($PSVersionTable.PSEdition -eq 'Core') {
    & (Join-Path $env:windir 'System32\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -File $PSCommandPath -Launcher $binary
    exit $LASTEXITCODE
}
$commands='cl /nologo /LD /DSTALL_DLL StalledRuntime.c /link /out:stall.dll && cl /nologo StalledRuntime.c /link /out:vodka.exe'
$vcvars=$null
if (!(Get-Command cl.exe -ErrorAction SilentlyContinue)) {
    $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        $vcvars=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find 'VC\Auxiliary\Build\vcvars64.bat' | Select-Object -First 1
    }
    if (!$vcvars) {
        $patterns=@($env:ProgramFiles,${env:ProgramFiles(x86)}) | ForEach-Object { Join-Path $_ 'Microsoft Visual Studio\*\*\VC\Auxiliary\Build\vcvars64.bat' }
        $vcvars=Get-ChildItem -Path $patterns -File -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
    }
    if (!$vcvars) { throw 'Stalled runtime test requires Visual Studio C++ Build Tools (x64).' }
    $commands='call "%LARP_FIXTURE_VCVARS%" >nul && '+$commands
}
$tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$folder=New-Item -ItemType Directory -Path (Join-Path $tempRoot ('larp-stalled-runtime-'+[Guid]::NewGuid().ToString('N')))
$child=$null
try {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'StalledRuntime.c') -Destination $folder.FullName
    $compile=New-Object Diagnostics.ProcessStartInfo
    $compile.FileName=$env:ComSpec
    $compile.Arguments='/d /c '+$commands
    $compile.WorkingDirectory=$folder.FullName
    $compile.UseShellExecute=$false
    $compile.CreateNoWindow=$true
    if ($vcvars) { $compile.EnvironmentVariables['LARP_FIXTURE_VCVARS']=$vcvars }
    $compiler=[Diagnostics.Process]::Start($compile)
    try {
        $compiler.WaitForExit()
        if ($compiler.ExitCode -ne 0) { throw 'Could not compile the shutdown fixture.' }
    } finally { $compiler.Dispose() }

    $type=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($binary)).GetType('GameSession',$true)
    $lookup=$type.GetMethod('Find')
    $busy=$type.GetMethod('IsEngineRunning',[Reflection.BindingFlags]'Static, NonPublic')
    $title=Join-Path $folder.FullName 'title-fixture.exe'
    [IO.File]::WriteAllText($title,'Synthetic title for the shutdown test')
    $launch=New-Object Diagnostics.ProcessStartInfo
    $launch.FileName=Join-Path $folder.FullName 'vodka.exe'
    $launch.Arguments='run "'+$title+'" --execute'
    $launch.WorkingDirectory=$folder.FullName
    $launch.UseShellExecute=$false
    $launch.CreateNoWindow=$true
    $child=[Diagnostics.Process]::Start($launch)
    $clock=[Diagnostics.Stopwatch]::StartNew()
    while (!(Test-Path -LiteralPath (Join-Path $folder.FullName 'detaching.flag'))) {
        if ($clock.Elapsed.TotalSeconds -gt 5) { throw 'Synthetic engine never entered DLL shutdown.' }
        Start-Sleep -Milliseconds 25
    }
    if ($child.WaitForExit(0) -or !$child.HasExited) { throw 'Fixture did not reproduce an exit code with an unsignaled handle.' }
    $findArgs=@($title.PSObject.BaseObject,$null)
    $session=@($lookup.Invoke($null,$findArgs) | Where-Object Id -eq $child.Id)
    if ($session.Count -ne 1 -or $session[0].HasWindow) { throw 'Shutdown-stalled runtime was not discovered.' }
    if (!$busy.Invoke($null,@([int]$child.Id))) { throw 'File-operation guard missed the stalled runtime.' }
    if ($session[0].RequestClose(100)) { throw 'Graceful close reported success before shutdown finished.' }
    $session[0].Act($true)
    if (!$child.WaitForExit(5000)) { throw 'Forced shutdown did not signal the original process handle.' }
    if ($busy.Invoke($null,@([int]$child.Id))) { throw 'File-operation guard remained busy after exit.' }
    if ($lookup.Invoke($null,$findArgs) | Where-Object Id -eq $child.Id) { throw 'Terminated runtime still blocked launch.' }
    Write-Output 'PASS stalled DLL shutdown: exit code present, process still tracked, shared files guarded, graceful timeout, explicit force, exit verified and launch unblocked.'
} finally {
    if ($child) {
        [IO.File]::WriteAllText((Join-Path $folder.FullName 'release.flag'),'finish')
        try { $null=$child.WaitForExit(10000) } finally { $child.Dispose() }
    }
    if ($folder.Parent.FullName -eq $tempRoot -and $folder.Name -match '^larp-stalled-runtime-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $folder.FullName -Recurse -Force
    }
}
