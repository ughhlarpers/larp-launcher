param(
    [Parameter(Mandatory=$true)][string]$Launcher,
    [Parameter(Mandatory=$true)][string]$PublisherZip,
    [Parameter(Mandatory=$true)][string]$KnownVodka054,
    [Parameter(Mandatory=$true)][string]$Fixture
)
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -eq 'Core'){
    & (Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -File $PSCommandPath -Launcher $Launcher -PublisherZip $PublisherZip -KnownVodka054 $KnownVodka054 -Fixture $Fixture
    exit $LASTEXITCODE
}
function Assert($value,[string]$message){if(!$value){throw $message}}
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$vodka=$assembly.GetType('VodkaSetup',$true)
$catalog=$assembly.GetType('CuratedCatalog',$true)
$publisher=$assembly.GetType('PublisherRuntimeInstall',$true)
$modUpdate=$assembly.GetType('ModUpdate',$true)
$app=$assembly.GetType('Launcher',$true)
$base=Join-Path $Fixture 'vodka-0.5.4'
$new=Join-Path $Fixture 'vodka-0.5.5'
Assert (!(Test-Path -LiteralPath $Fixture)) 'Supply a new fixture folder'
Assert ((Get-FileHash -LiteralPath $PublisherZip).Hash -eq 'A7D809FF99F24631CB1C5FC1FB583A1CD3E889EC0C46D1B867D0F00262E7E1F8') 'Wrong 0.5.5 archive'
Assert ((Get-FileHash -LiteralPath (Join-Path $KnownVodka054 'vodka.exe')).Hash -eq 'A1CDB4BCC922100EE138F37417F5CFD5A1D8B52086BB39308131BCDE8B663F77') 'Wrong 0.5.4 engine'
New-Item -ItemType Directory -Path $Fixture,$base,$new | Out-Null
foreach($name in @('vodka.exe','D3D12','SDL3.dll','sdl3-license.txt','dlss','streamline')){
    Copy-Item -LiteralPath (Join-Path $KnownVodka054 $name) -Destination $base -Recurse
}
$release=$vodka.GetMethod('PinnedPublisherUpgrade',$flags).Invoke($null,@())
Assert ($release.assets[0].size -eq (Get-Item -LiteralPath $PublisherZip).Length) 'Wrong pinned archive length'
$family=$catalog.GetMethod('InstalledBuild',$flags).Invoke($null,@('vodka-0.5.2'))
Assert ($publisher.GetMethod('Folder',$flags).Invoke($null,@($family,$release,$release.assets[0])) -eq 'vodka-0.5.5') 'Invalid update receipt'
$sourceHash=(Get-FileHash -LiteralPath (Join-Path $base 'D3D12\D3D12Core.dll')).Hash
$reuse=$vodka.GetMethod('ReusableBins',$flags).Invoke($null,@($Fixture,'vodka-0.5.5'))
Assert ($reuse.Count -eq 1 -and $reuse[0] -eq $base) 'Verified sibling not recognized'
# Execute the publisher installer extraction and library path with the authentic ZIP;
# no network or game is involved; the same staging method is called by Install().
$stage=Join-Path $Fixture 'unpack-test'
$args6=[object[]]@($PublisherZip,$stage.PSObject.BaseObject,$new.PSObject.BaseObject,'vodka-0.5.5',$family.PSObject.BaseObject,$reuse.PSObject.BaseObject)
New-Item -ItemType Directory -Path $args6[1] | Out-Null
[void]$publisher.GetMethod('CopyPackage',$flags).Invoke($null,$args6)
Assert ((Get-FileHash -LiteralPath (Join-Path $new 'D3D12\D3D12Core.dll')).Hash -eq $sourceHash) 'Core file not reused'
Assert ((Get-FileHash -LiteralPath (Join-Path $base 'D3D12\D3D12Core.dll')).Hash -eq $sourceHash) 'Sibling install was changed'
Assert (!(Test-Path -LiteralPath (Join-Path $new 'streamline'))) 'Optional graphics unexpectedly moved'
$mod=Join-Path $Fixture 'simulated-mod\bin'
New-Item -ItemType Directory -Path $mod | Out-Null
Copy-Item -LiteralPath (Join-Path $new 'vodka.exe'),(Join-Path $new 'shader-replace') -Destination $mod -Recurse
$engine=Join-Path $mod 'vodka.exe'
$i=[Diagnostics.ProcessStartInfo]::new($engine)
$i.WorkingDirectory=$Fixture
foreach($key in @($i.EnvironmentVariables.Keys)){if($key -like 'LARP_*' -or $key -eq 'RUST_LOG'){$i.EnvironmentVariables.Remove($key)}}
$i.EnvironmentVariables['LARP_FRAME_GENERATION']='2x'
$i.EnvironmentVariables['LARP_FRAME_GENERATOR']='dlss'
$oldEngine=Join-Path $base 'vodka.exe'
$newEngine=Join-Path $new 'vodka.exe'
$finalize=$vodka.GetMethod('FinalizePlayWithReuse',$flags)
Assert ($finalize.Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.5',$newEngine.PSObject.BaseObject,$oldEngine.PSObject.BaseObject))) 'Could not route exact mod engine'
Assert ($i.EnvironmentVariables['LARP_STREAMLINE_DIR'] -eq (Join-Path $base 'streamline')) 'Mod launch did not reuse verified optional graphics'
Assert ($i.EnvironmentVariables['LARP_SHADER_REPLACE'] -eq (Join-Path $mod 'shader-replace')) 'Mod shader routing was lost'
Assert ($null -eq $vodka.GetMethod('MissingFrameGen',$flags).Invoke($null,@($i.PSObject.BaseObject,$null))) 'Repeat setup prompt for unchanged runtimes'
$oldPreset=[Activator]::CreateInstance($assembly.GetType('LaunchPreset',$true))
$oldPreset.Build='vodka-0.5.4';$oldPreset.Name='Test Setup';$oldPreset.Resolution='1920x1080';$oldPreset.AddOns=[string[]]@('x3GPS')
$candidate=$app.GetMethod('UpgradePreset',$flags).Invoke($null,@($oldPreset.PSObject.BaseObject,'VISE Menu'))
Assert ($candidate.Build -eq 'vodka-0.5.5' -and $candidate.Mod -eq 'VISE Menu' -and $candidate.Resolution -eq $oldPreset.Resolution -and $candidate.AddOns[0] -eq 'x3GPS') 'Upgrade did not preserve the selected setup'
Assert ($oldPreset.Build -eq 'vodka-0.5.4' -and $null -eq $oldPreset.Mod) 'Upgrade changed the old preset'
$candidate.AddOns[0]='Account Name'
Assert ($oldPreset.AddOns[0] -eq 'x3GPS') 'Preset reused a mutable array'
$cacheRoot=Join-Path $Fixture 'profile\package-cache\mods'
New-Item -ItemType Directory -Path $cacheRoot | Out-Null
$payload=Join-Path $Fixture 'synthetic-mod.txt';[IO.File]::WriteAllText($payload,'Payload fixture; not executable')
$sha=(Get-FileHash -LiteralPath $payload).Hash.ToLowerInvariant()
Copy-Item -LiteralPath $payload -Destination (Join-Path $cacheRoot ($sha+'.payload'))
$asset=[Activator]::CreateInstance($assembly.GetType('Asset',$true))
$asset.name='synthetic-mod.txt';$asset.size=(Get-Item -LiteralPath $payload).Length;$asset.digest='sha256:'+$sha
$asset.browser_download_url='https://invalid.invalid/deliberately-unreachable'
$modRelease=[Activator]::CreateInstance($assembly.GetType('Release',$true))
$modRelease.GetType().GetField('communityAsset',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($modRelease.PSObject.BaseObject,$asset.PSObject.BaseObject)
$copy=$modUpdate.GetMethod('CopyVerifiedPayload',$flags)
foreach($name in @('preset-first.payload','preset-second.payload')){
    $target=Join-Path $Fixture $name
    [void]$copy.Invoke($null,@($Fixture,$modRelease.PSObject.BaseObject,$target.PSObject.BaseObject,$null))
    Assert ((Get-FileHash -LiteralPath $target).Hash -eq $sha) 'Cached mod payload was not independently verified'
}
[IO.File]::WriteAllText((Join-Path $cacheRoot ($sha+'.payload')),'changed')
Assert (!$modUpdate.GetMethod('InCache',$flags).Invoke($null,@($Fixture,$modRelease.PSObject.BaseObject))) 'Tampered cache file was accepted'
'PASS: exact 0.5.4 to 0.5.5 installer core reuse, modded launch optional graphics reuse, preset preservation and two verified mod payload copies. No game, vendor DLL or downloaded program executed.'