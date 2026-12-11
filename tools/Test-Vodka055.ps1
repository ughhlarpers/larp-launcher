param([Parameter(Mandatory=$true)][string]$Launcher,[Parameter(Mandatory=$true)][string]$PublisherZip,[Parameter(Mandatory=$true)][string]$KnownGraphics,[Parameter(Mandatory=$true)][string]$Fixture)
$ErrorActionPreference='Stop'
function Assert($value,[string]$message){if(!$value){throw $message}}
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$f=[Reflection.BindingFlags]'Static,Public,NonPublic'
$t=$a.GetType('VodkaSetup')
$init=$t.GetMethod('FinalizePlay',$f)
$need=$t.GetMethod('MissingFrameGen',$f)
Assert ((Get-FileHash -LiteralPath $PublisherZip).Hash -eq 'A7D809FF99F24631CB1C5FC1FB583A1CD3E889EC0C46D1B867D0F00262E7E1F8') 'VODKA 0.5.5 ZIP mismatch'
$base=Join-Path $Fixture 'vodka-0.5.5'
$mod=Join-Path $Fixture 'profile\mod-sets\example\vodka-0.5.5'
Assert (!(Test-Path -LiteralPath $Fixture)) 'Supply a new isolated fixture folder'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($PublisherZip,$base)
New-Item -ItemType Directory -Path $mod,(Join-Path $mod 'mods') | Out-Null
Copy-Item -LiteralPath (Join-Path $base 'vodka.exe'),(Join-Path $base 'shader-replace') -Destination $mod -Recurse
$modMarker=Join-Path $mod 'mods\test-fixture.txt'
[IO.File]::WriteAllText($modMarker,'Unchanged')
$exe=Join-Path $mod 'vodka.exe'
$official=Join-Path $base 'vodka.exe'
function New-Launch($path){
 $i=[Diagnostics.ProcessStartInfo]::new($path)
 $i.WorkingDirectory=$Fixture
 foreach($k in @($i.EnvironmentVariables.Keys)){if($k -like 'LARP_*' -or $k -eq 'RUST_LOG'){$i.EnvironmentVariables.Remove($k)}}
 $i.EnvironmentVariables['LARP_DATA_DIR']='my data'
 $i.EnvironmentVariables['LARP_FRAME_GENERATION']='2x'
 $i.EnvironmentVariables['LARP_FRAME_GENERATOR']='dlss'
 return $i
}
$i=New-Launch $exe
Assert ($init.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.5',$official.PSObject.BaseObject))) 'Unmodified 0.5.5 mod copy did not qualify'
Assert (($need.Invoke($null,@($i.PSObject.BaseObject,$null))) -like '*Streamline*') 'Missing graphics DLLs not reported'
$i.EnvironmentVariables['LARP_FRAME_GENERATION']='off'
Assert ($null -eq $need.Invoke($null,@($i.PSObject.BaseObject,$null))) 'Frame generation off should not prompt'
foreach($dir in @('streamline','dlss','fsr','xess','mfg','dlss-int8','D3D12','licenses')){
 $from=Join-Path $KnownGraphics $dir
 if(Test-Path -LiteralPath $from){if($dir -ne 'licenses'){Copy-Item -LiteralPath $from -Destination $base -Recurse}}
}
foreach($name in @('SDL3.dll','sdl3-license.txt')){
 $from=Join-Path $KnownGraphics $name
 if(Test-Path -LiteralPath $from){Copy-Item -LiteralPath $from -Destination $base}
}
$i=New-Launch $exe
Assert ($init.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.5',$official.PSObject.BaseObject))) 'Configured mod copy did not qualify'
Assert ($i.FileName -eq $exe -and $i.WorkingDirectory -eq $mod) 'Mod executable or working directory changed'
Assert ($i.EnvironmentVariables['LARP_SHADER_REPLACE'] -eq (Join-Path $mod 'shader-replace')) 'Mod shader path not used'
Assert ($i.EnvironmentVariables['LARP_STREAMLINE_DIR'] -eq (Join-Path $base 'streamline')) 'Exact base Streamline files not routed to the mod executable'
Assert ($i.EnvironmentVariables['LARP_MFG_UNLOCKER'] -eq (Join-Path $base 'mfg\MFGUnlocker.dll')) 'Verified configured FG component not routed'
Assert ($i.EnvironmentVariables['LARP_LOG'] -eq 'info') 'Startup log settings not applied'
Assert ($i.EnvironmentVariables['LARP_DATA_DIR'] -eq (Join-Path $Fixture 'my data')) 'Relative data path changed'
Assert ($i.EnvironmentVariables['LARP_FRAME_GENERATION'] -eq '2x') 'User frame generation setting changed'
Assert ($null -eq $need.Invoke($null,@($i.PSObject.BaseObject,$null))) 'Verified DLSS FG components still reported missing'
$i.EnvironmentVariables['LARP_FRAME_GENERATOR']='fsr'
Assert ($null -eq $need.Invoke($null,@($i.PSObject.BaseObject,$null))) 'Verified FSR FG components still reported missing'
$i.EnvironmentVariables['LARP_FRAME_GENERATOR']='xess'
Assert ($null -eq $need.Invoke($null,@($i.PSObject.BaseObject,$null))) 'Verified XeSS FG components still reported missing'
$i=New-Launch $exe
$i.EnvironmentVariables['LARP_STREAMLINE_DIR']='chosen streamline'
Assert ($init.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.5',$official.PSObject.BaseObject))) 'Explicit path fixture rejected'
Assert ($i.EnvironmentVariables['LARP_STREAMLINE_DIR'] -eq (Join-Path $Fixture 'chosen streamline')) 'Explicit path replaced or rebased'
$changed=Join-Path $base 'streamline\nvngx_dlssg.dll'
[IO.File]::WriteAllText($changed,'deliberate test mutation')
$i=New-Launch $exe
Assert ($init.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.5',$official.PSObject.BaseObject))) 'Changed optional file should not prevent base setup'
Assert (![bool]$i.EnvironmentVariables['LARP_STREAMLINE_DIR']) 'A modified package was configured automatically'
Assert ([IO.File]::ReadAllText($changed) -eq 'deliberate test mutation') 'Existing changed file was overwritten'
Assert (!$init.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.4',$official.PSObject.BaseObject))) 'Wrong version pin was accepted'
Assert ([IO.File]::ReadAllText($modMarker) -eq 'Unchanged') 'Mod fixture was changed'
'PASS: pinned VODKA 0.5.5 mod launch environment; missing/installed DLSS, FSR and XeSS; explicit paths; different files left alone; 0.5.4 pin isolation. No engine executed.'