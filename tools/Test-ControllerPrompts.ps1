param([Parameter(Mandatory=$true)][string]$Launcher,[Parameter(Mandatory=$true)][string]$RuntimeBin,[Parameter(Mandatory=$true)][string]$Game)
$ErrorActionPreference='Stop'
$bin=(Resolve-Path -LiteralPath $RuntimeBin).Path
$launcherPath=(Resolve-Path -LiteralPath $Launcher).Path
$gamePath=(Resolve-Path -LiteralPath $Game).Path
$root=[IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ('larp-prompts-qa-'+[Guid]::NewGuid().ToString('N')))).FullName
try{
$source=Join-Path $root 'vodka-0.5.5'
Copy-Item -LiteralPath $bin -Destination $source -Recurse
$assembly=[Reflection.Assembly]::LoadFrom($launcherPath)
$t=$assembly.GetType('ControllerPrompts',$true)
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$apply=$t.GetMethod('Stage',$flags)
$read=$t.GetMethod('Read',$flags)
$save=$t.GetMethod('Save',$flags)
$engine=Join-Path $source 'vodka.exe'
$before=(Get-FileHash -LiteralPath $engine).Hash
$idle=[Func[bool]]{ $false }
$active=[Func[bool]]{ $true }
if($read.Invoke($null,[object[]]@([string]$root)) -ne 'original'){throw 'Fresh profile is not off'}
$save.Invoke($null,[object[]]@([string]$root,[string]'ps-classic'))
if($read.Invoke($null,[object[]]@([string]$root)) -ne 'ps-classic'){throw 'style did not persist'}
function Invoke-Stage([string]$title,[string]$style,[Func[bool]]$busy){
    $apply.Invoke($null,[object[]]@([string]$root,[string]$engine,[string]$title,[string]$style,$busy))
}
function Block([scriptblock]$attempt,[string]$word){
    try{[void](& $attempt);throw ('missing guard '+$word)}
    catch [System.Management.Automation.MethodInvocationException]{if($_.Exception.InnerException.Message -notlike ('*'+$word+'*')){throw}}
}
Block {Invoke-Stage $gamePath 'ps-classic' $active} 'Close the game'
$wrong=Join-Path $root 'wrong-title.exe'
[IO.File]::WriteAllText($wrong,'not the supported game')
Block {Invoke-Stage $wrong 'ps-classic' $idle} 'exact supported game build'
$one=Invoke-Stage $gamePath 'ps-classic' $idle
$two=Invoke-Stage $gamePath 'switch-solid' $idle
$onePath=Split-Path -Parent $one
$twoPath=Split-Path -Parent $two
if($one -eq $two -or (Split-Path -Leaf $onePath) -ne 'vodka-0.5.5'){throw 'Test copy not isolated or build identity changed'}
if((Get-FileHash -LiteralPath $one).Hash -ne $before -or (Get-FileHash -LiteralPath $engine).Hash -ne $before -or (Test-Path -LiteralPath (Join-Path $source 'dxgi.dll'))){throw 'Source was changed'}
if((Get-Content -LiteralPath (Join-Path $onePath 'larp-button-icons.ini') -Raw) -notmatch 'pack=ps-classic' -or
    (Get-Content -LiteralPath (Join-Path $twoPath 'larp-button-icons.ini') -Raw) -notmatch 'pack=switch-solid'){throw 'wrong pack config'}
if((Get-FileHash -LiteralPath (Join-Path $onePath 'larp-button-icons.art')).Hash -eq (Get-FileHash -LiteralPath (Join-Path $twoPath 'larp-button-icons.art')).Hash){throw 'Art did not change'}
if(@(Get-ChildItem -LiteralPath (Join-Path $root 'profile\controller-prompts') -File -Filter '*.zip').Count -ne 1){throw 'Expected exactly one cached release'}
$save.Invoke($null,[object[]]@([string]$root,[string]'original'))
if($read.Invoke($null,[object[]]@([string]$root)) -ne 'original'){throw 'restore selection not persisted'}
$conflict=Join-Path $source 'dxgi.dll'
[IO.File]::WriteAllText($conflict,'unmanaged fixture')
Block {Invoke-Stage $gamePath 'ps-classic' $idle} 'already uses a DXGI mod'
if([IO.File]::ReadAllText($conflict) -ne 'unmanaged fixture'){throw 'conflicting file was modified'}
"PASS actual verified ZIP download and reuse; real VODKA + title check; two isolated styles; Original; wrong title, running game, existing proxy blocked. No game or DLL executed."
"Extracted DLL for Defender: $(Join-Path $onePath 'dxgi.dll')"

# Use the actual configured runtime and the actual bindings file, not uniform synthetic defaults.
$actualEngine=Join-Path $bin 'vodka.exe'
$applyKeyboard=$t.GetMethod('ApplyKeyboard',$flags)
$psi=[Diagnostics.ProcessStartInfo]::new()
$psi.FileName=$actualEngine
$psi.WorkingDirectory=$bin
[void]$psi.EnvironmentVariables.Remove('LARP_MNK_BINDINGS')
[void]$psi.EnvironmentVariables.Remove('LARP_MNK')
$psi.EnvironmentVariables['LARP_CONTROLS']='pad'
$psi.EnvironmentVariables['LARP_CACHE_DIR']='fixture-cache-unchanged'
$psi.EnvironmentVariables['LARP_DLSS_G']='fixture-fg-unchanged'
$real=$t.GetMethod('FindNativeBindings',$flags).Invoke($null,[object[]]@([string]$root,$psi,[string]$gamePath))
if(!$real){throw 'No real VODKA bindings.ini was available for the real-file check.'}
$realHash=(Get-FileHash -LiteralPath $real).Hash
$used=$applyKeyboard.Invoke($null,[object[]]@([string]$root,$psi,[string]$gamePath))
$copy=$psi.EnvironmentVariables['LARP_MNK_BINDINGS']
if($used -ne $real -or $copy -eq $real -or
    $psi.EnvironmentVariables['LARP_PROMPTS'] -ne 'keys' -or
    $psi.EnvironmentVariables['LARP_CONTROLS'] -ne 'pad' -or
    $psi.EnvironmentVariables['LARP_CACHE_DIR'] -ne 'fixture-cache-unchanged' -or
    $psi.EnvironmentVariables['LARP_DLSS_G'] -ne 'fixture-fg-unchanged' -or
    $psi.FileName -ne $actualEngine -or
    (Get-FileHash -LiteralPath $copy).Hash -ne $realHash -or
    (Get-FileHash -LiteralPath $real).Hash -ne $realHash){throw 'Keyboard prompts changed settings, runtime, or bindings bytes.'}
$disabled=Join-Path $root 'disabled.ini'
[IO.File]::WriteAllText($disabled,"Enabled = off # intentional fixture")
$psi.EnvironmentVariables['LARP_MNK_BINDINGS']=$disabled
Block {$applyKeyboard.Invoke($null,[object[]]@([string]$root,$psi,[string]$gamePath))} 'disabled in your bindings.ini'
$psi.EnvironmentVariables['LARP_MNK_BINDINGS']=Join-Path $root 'missing.ini'
Block {$applyKeyboard.Invoke($null,[object[]]@([string]$root,$psi,[string]$gamePath))} 'bindings file is missing'
"PASS real game/runtime hash and real bindings ($((Get-Item -LiteralPath $real).Length) bytes), identical snapshot, native keycaps, unchanged engine/input/cache/FG and original hash."
$editor=$assembly.GetType('VodkaBindingEditor',$true)
$bindFile=$editor.GetMethod('PathFor',$flags).Invoke($null,[object[]]@([string]$root))
$orig=[IO.File]::ReadAllBytes($real)
$change=$editor.GetMethod('Change',$flags)
$value=$editor.GetMethod('Value',$flags)
$write=$editor.GetMethod('Save',$flags)
$rebind=[byte[]]$change.Invoke($null,[object[]]@($orig,[string]'DpadRight',[string]'K',$false))
$rebind=[byte[]]$change.Invoke($null,[object[]]@($rebind,[string]'DpadRight',[string]'Mouse4',$true))
if($value.Invoke($null,[object[]]@($rebind,[string]'DpadRight')) -ne 'K, Mouse4'){throw 'Editor replace or add failed'}
$beforeText=[Text.Encoding]::UTF8.GetString($orig)
$afterText=[Text.Encoding]::UTF8.GetString($rebind)
if(($beforeText -replace '(?im)^DpadRight\s*=.*','same') -ne ($afterText -replace '(?im)^DpadRight\s*=.*','same')){throw 'Editing an action changed other lines'}
$write.Invoke($null,[object[]]@([string]$root,$rebind,$null))
$psi.EnvironmentVariables['LARP_MNK_BINDINGS']=$real
$chosen=$applyKeyboard.Invoke($null,[object[]]@([string]$root,$psi,[string]$gamePath))
if($chosen -ne $bindFile -or (Get-FileHash -LiteralPath $real).Hash -ne $realHash -or
   (Get-FileHash -LiteralPath $psi.EnvironmentVariables['LARP_MNK_BINDINGS']).Hash -ne (Get-FileHash -LiteralPath $bindFile).Hash){
    throw 'Launcher-owned edit was not used or original changed.'
}
Block {$write.Invoke($null,[object[]]@([string]$root,$rebind,$null))} 'changed'
"PASS rebinding plus mouse alternate on a copy of actual controls; other lines and original hash unchanged; next-launch snapshot uses edited copy."
} finally {
    if(Test-Path -LiteralPath $root){ Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue }
}