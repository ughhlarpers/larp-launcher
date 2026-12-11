param([Parameter(Mandatory=$true)][string]$Launcher,[Parameter(Mandatory=$true)][string]$PublisherZip,[switch]$Live)
$ErrorActionPreference='Stop'
$flags=[Reflection.BindingFlags]'Static,NonPublic,Public'
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$t=$a.GetType('VodkaSetup',$true)
$m=$t.GetMethod('ReadManifest',$flags);$rows=$m.Invoke($null,@())
$by=@{};foreach($row in $rows){if(!$by.ContainsKey($row[0])){$by[$row[0]]=[Collections.Generic.List[string[]]]::new()};$by[$row[0]].Add($row)}
if($by.Count -ne 9 -or $rows.Length -ne 36){throw 'Unexpected runtime manifest coverage'}
$root=Join-Path ([IO.Path]::GetTempPath()) ('larp-vodka-verify-'+[guid]::NewGuid().ToString('N'))
$bin=Join-Path $root 'vodka-0.5.4'; New-Item -ItemType Directory -Path $bin | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
try{
 if((Get-FileHash -LiteralPath $PublisherZip).Hash -ne '390DB9DA2C6B7A8DFD61B92788B3648462D8C8716C157499D5423FB32DEA4381'){throw 'Not the known publisher ZIP'}
 $z=[IO.Compression.ZipFile]::OpenRead($PublisherZip)
 try{[IO.Compression.ZipFileExtensions]::ExtractToFile($z.GetEntry('vodka.exe'),(Join-Path $bin 'vodka.exe'))}finally{$z.Dispose()}
 $stat=$t.GetMethod('Status',$flags);$install=$t.GetMethod('InstallComponent',$flags)
 $dlss=$by['DLSS'].ToArray()
 if($stat.Invoke($null,@($bin.PSObject.BaseObject,$dlss.PSObject.BaseObject)) -ne 'Missing'){throw 'Fresh component not missing'}
 $bad=Join-Path $bin 'dlss\nvngx_dlss.dll'; New-Item -ItemType Directory -Path (Split-Path $bad) | Out-Null
 [IO.File]::WriteAllText($bad,'preserve me')
 try{$install.Invoke($null,@($bin.PSObject.BaseObject,$dlss.PSObject.BaseObject));throw 'Changed library was accepted'}catch{if($_.Exception.GetBaseException().Message -notmatch 'nothing was overwritten'){throw}}
 if([IO.File]::ReadAllText($bad) -ne 'preserve me'){throw 'Existing bytes modified'}
 Remove-Item -LiteralPath $bad
 'PASS all nine component definitions; missing detection; conflicting file preserved'
 if($Live){
  $failCount=0
  foreach($id in @('DLSS','DLSSRR','FSR','Streamline','XeSS','D3D12','SDL3','MFG','DLSSINT8')){
   $spec=$by[$id].ToArray()
   try{$install.Invoke($null,@($bin.PSObject.BaseObject,$spec.PSObject.BaseObject)); if($stat.Invoke($null,@($bin.PSObject.BaseObject,$spec.PSObject.BaseObject)) -ne 'Verified'){throw 'Post-install check failed'}; "PASS actual publisher files: $id ($($spec.Length))"}catch{$failCount++; "FAIL $id $($_.Exception.GetBaseException().Message)"}
  }
  $i=[Diagnostics.ProcessStartInfo]::new((Join-Path $bin 'vodka.exe'));$i.EnvironmentVariables.Remove('LARP_DLSS_PATH')
  $t.GetMethod('SetEnvironment',$flags).Invoke($null,@($i.PSObject.BaseObject,'vodka-0.5.4'))
  if($stat.Invoke($null,@($bin.PSObject.BaseObject,$dlss.PSObject.BaseObject)) -eq 'Verified' -and $i.EnvironmentVariables['LARP_DLSS_PATH'] -ne (Join-Path $bin 'dlss')){throw 'DLSS launch wiring failed'}
  if((Get-ChildItem -LiteralPath $bin -Directory -Filter '.vodka-setup-*').Count){throw 'Install staging remained unexpectedly'}
  'PASS launch environment check and staging cleanup'; if($failCount){throw '$failCount components failed to verify'}
 }
}finally{
 $actual=Get-Item -LiteralPath $root
 if($actual.Parent.FullName -eq ([IO.Path]::GetTempPath().TrimEnd('\')) -and $actual.Name -match '^larp-vodka-verify-[a-f0-9]{32}$'){Remove-Item -LiteralPath $actual.FullName -Recurse -Force}
}
