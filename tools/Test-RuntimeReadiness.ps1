param([string]$Launcher,[string]$FixtureRoot)
$ErrorActionPreference='Stop';$a=[Reflection.Assembly]::LoadFrom($Launcher);$flags=[Reflection.BindingFlags]'Static,Instance,NonPublic,Public';$read=$a.GetType('RuntimeReadiness',$true);$catalog=$a.GetType('CuratedCatalog',$true)
function Method($t,$n){$t.GetMethod($n,$flags)}
function Field($o,$n){$o.GetType().GetField($n,$flags).GetValue($o)}
function Assert($ok,[string]$note){if(!$ok){throw $note};"PASS $note"}
$base=(New-Item -ItemType Directory -Path $FixtureRoot).FullName
$marker=Join-Path $base 'first-run.seen'
Assert ((Method $read 'FirstReviewDue').Invoke($null,@($marker.PSObject.BaseObject))) 'Fresh profile offers setup review'
[IO.File]::WriteAllText($marker,'')
Assert (!(Method $read 'FirstReviewDue').Invoke($null,@($marker.PSObject.BaseObject))) 'Review is not forced again after dismissal'
$match=Method $catalog 'InstalledBuild';$builds=$catalog.GetProperty('ReviewedBuilds',$flags).GetValue($null,$null);$srcPath=$env:LARP_INSTALLED_ROOT
if([string]::IsNullOrWhiteSpace($srcPath) -or !(Test-Path -LiteralPath $srcPath)){throw 'Set LARP_INSTALLED_ROOT to a launcher install that contains vodka-0.5.2 and vodka-0.5.4 before running this optional local fixture.'}
$vodkas=@('vodka-0.5.2','vodka-0.5.4')
foreach($id in $vodkas){
 $entry=Join-Path (Join-Path $base $id) 'vodka.exe';New-Item -ItemType Directory -Path (Split-Path $entry) | Out-Null
 Copy-Item -LiteralPath (Join-Path $srcPath "$id\vodka.exe") -Destination $entry
}
foreach($key in @('minixs','delusionfix')){
 $build=($builds | Where-Object{(Field (Field $_ 'Source') 'Id') -eq $key}).PSObject.BaseObject
 $release=$build.GetType().GetMethod('Release',$flags).Invoke($build,@())
 $id=$release.GetType().GetProperty("Folder",$flags).GetValue($release,$null); $bin=(New-Item -ItemType Directory -Path (Join-Path $base $id)).FullName
 $asset=@((Field $release "assets"))[0];$payload=Join-Path $base "$key-package.bin"
 curl.exe -fsSL --max-time 35 -o $payload $asset.browser_download_url
 if($LASTEXITCODE -or (Get-FileHash -LiteralPath $payload).Hash -ne (Field $build 'Sha')){throw "Publisher package did not match: $key"}
 if($key -eq 'minixs'){Copy-Item -LiteralPath $payload -Destination (Join-Path $bin 'MiniXS.exe')}
 else{
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $z=[IO.Compression.ZipFile]::OpenRead($payload)
  try{$entries=@($z.Entries|Where-Object Name -eq 'larp.exe');if($entries.Count -ne 1){throw 'Unexpected DelusionFix layout'};[IO.Compression.ZipFileExtensions]::ExtractToFile($entries[0],(Join-Path $bin 'larp.exe'))}finally{$z.Dispose()}
 }
}
$unknown=(New-Item -ItemType Directory -Path (Join-Path $base '1.2.1')).FullName
[IO.File]::WriteAllText((Join-Path $unknown 'larp.exe'),'unrecognized fixture engine')
$existing=Join-Path $base 'vodka-0.5.2\SDL3.dll';[IO.File]::WriteAllText($existing,'custom DLL marker')
$inspect=Method $read 'Inspect';$repair=Method $read 'Repair'
$before=$inspect.Invoke($null,@($base.PSObject.BaseObject))
foreach($p in $before){
 $id=Field $p 'Id';$s=Field $p 'Detail';"Before: $id | $s";if((Field $p 'Missing').Count -eq 0){continue}
 $repair.Invoke($null,@($base.PSObject.BaseObject,$id.PSObject.BaseObject)) | ForEach-Object {"Repair: $_"}
}
$after=$inspect.Invoke($null,@($base.PSObject.BaseObject))
foreach($p in $after){"After: "+$p.ToString();Assert ((Field $p 'Missing').Count -eq 0) ("No repairable missing file: "+(Field $p 'Id'))}
Assert ($after.Count -eq 5) 'All four pinned builds and one unknown build recognized'
Assert (([IO.File]::ReadAllText($existing)) -eq 'custom DLL marker') 'Different existing DLL preserved'
Assert (@(Get-ChildItem -LiteralPath $unknown -File).Count -eq 1) 'Unknown build untouched'
