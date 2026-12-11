param([Parameter(Mandatory=$true)][string]$Launcher,[Parameter(Mandatory=$true)][string]$InstalledLauncherRoot)
$ErrorActionPreference='Stop'
function Assert($condition,[string]$message){if(!$condition){throw $message}}
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$f=[Reflection.BindingFlags]'Static,Public,NonPublic'
$run=$a.GetType('VodkaSetup').GetMethod('FinalizePlay',$f)
$base=(Get-Item -LiteralPath (Join-Path $InstalledLauncherRoot 'vodka-0.5.4\vodka.exe')).FullName
$mod=Get-ChildItem -LiteralPath (Join-Path $InstalledLauncherRoot 'profile\mod-sets') -Recurse -Filter vodka.exe |
    Where-Object {(Get-FileHash -LiteralPath $_.FullName).Hash -eq 'A1CDB4BCC922100EE138F37417F5CFD5A1D8B52086BB39308131BCDE8B663F77'} | Select-Object -First 1
Assert ($null -ne $mod) 'A pinned VODKA mod copy is required for this fixture.'
$game=Join-Path $PSScriptRoot '..'
$i=[Diagnostics.ProcessStartInfo]::new($mod.FullName)
foreach($key in @('LARP_DLSS_PATH','LARP_STREAMLINE_DIR','LARP_MFG_UNLOCKER','LARP_LOG','RUST_LOG','LARP_SHADER_REPLACE')){$i.EnvironmentVariables.Remove($key)}
$i.WorkingDirectory=$game
$i.EnvironmentVariables['LARP_GAME_DIR']=$game
$i.EnvironmentVariables['LARP_DATA_DIR']='test-data'
$i.EnvironmentVariables['LARP_UPSCALER']='off'
Assert ($run.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.4',$base))) 'Pinned mod copy was not configured'
Assert ($i.WorkingDirectory -eq $mod.Directory.FullName) 'Play was not rooted at the final executable'
Assert ($i.EnvironmentVariables['LARP_SHADER_REPLACE'] -eq (Join-Path $mod.Directory.FullName 'shader-replace')) 'Wrong shader directory'
Assert ($i.EnvironmentVariables['LARP_DLSS_PATH'] -eq (Join-Path (Split-Path $base) 'dlss')) 'Expected reusable base DLSS directory'
Assert ($i.EnvironmentVariables['LARP_STREAMLINE_DIR'] -eq (Join-Path (Split-Path $base) 'streamline')) 'Wrong Streamline directory'
Assert ($i.EnvironmentVariables['LARP_DATA_DIR'] -eq [IO.Path]::GetFullPath((Join-Path $game 'test-data'))) 'Relative save selection changed'
Assert ($i.EnvironmentVariables['LARP_UPSCALER'] -eq 'off' -and $i.EnvironmentVariables['LARP_LOG'] -eq 'info') 'Opt-in graphics or startup output changed unexpectedly'
Assert (!$run.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.2',$base))) 'Unmatched build was configured'
'PASS exact VODKA mod copy, per-engine paths, old-build isolation, and user graphics settings'
