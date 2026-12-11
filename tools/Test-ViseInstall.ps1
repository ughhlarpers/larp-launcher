param([Parameter(Mandatory=$true)][string]$Launcher,
      [Parameter(Mandatory=$true)][string]$TestFolder)
$ErrorActionPreference='Stop'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
$type=$assembly.GetType('StoryMod',$true)
$root=[IO.Directory]::CreateDirectory((Join-Path $TestFolder ('vise-qa-'+[guid]::NewGuid().ToString('N')))).FullName
$build='1.3.0'
$baseline=[IO.Directory]::CreateDirectory((Join-Path $root $build)).FullName
$baseExe=Join-Path $baseline 'larp.exe'
[IO.File]::WriteAllText($baseExe,'inert fixture; never executable')
$baseHash=(Get-FileHash -LiteralPath $baseExe).Hash
$stopped=[Func[bool]]{return $false}
function Check($condition,$message){if(!$condition){throw $message};Write-Output "PASS $message"}
function Field($obj,$name){$obj.GetType().GetField($name,$flags).GetValue($obj)}
function ReleaseFixture([string]$repo,[string]$version,[string]$name,[long]$size,[string]$digest){
    # Captured GitHub release metadata. The real installer still fetches the original bytes over HTTPS.
    $asset=[Activator]::CreateInstance($assembly.GetType('Asset',$true))
    $asset.name=$name
    $asset.size=$size
    $asset.digest='sha256:'+$digest
    $asset.browser_download_url="https://github.com/$repo/releases/download/$version/$name"
    $r=[Activator]::CreateInstance($assembly.GetType('Release',$true))
    $r.tag_name=$version
    $r.GetType().GetField('communityAsset',$flags).SetValue($r,$asset)
    return $r
}

$mod=$type.GetMethod('Find',$flags).Invoke($null,@('Window Title'))
$release=ReleaseFixture 'zro-zro-zro-zro/Window-Title' 'v1.2.0' 'window-title.asi' 178688 '03623884fd3ee46651e79168bdb78d6c05ae46c431a4e1be62c3d6e482079cf3'
$menu=$type.GetMethod('Find',$flags).Invoke($null,@('VISE Menu'))
Check ($null -ne $menu -and $type.GetField('Menus',$flags).GetValue($null) -contains 'VISE Menu') 'VISE Menu is in the Library and preset menu choices'
$dep=$type.GetMethod('Latest',$flags).Invoke($menu,@())
$asset=Field $dep 'communityAsset'
[string]$archive=Join-Path $root $asset.name
Write-Output "Fixture: $root"
$type.GetMethod('Download',$flags).Invoke($null,@($dep,$archive))
Check ((Get-FileHash -LiteralPath $archive).Hash -eq $asset.digest.Substring(7)) "VISE $($dep.tag_name) matches $($asset.digest)"
$type.GetMethod('Install',$flags).Invoke($mod,@($root,$build,$release.PSObject.BaseObject,$stopped,$null))
$tag=$type.GetMethod('Installed',$flags).Invoke($mod,@($root,$build))
Check ($tag -eq $release.tag_name) "Window Title $tag installed"
$info=[Diagnostics.ProcessStartInfo]::new()
$info.FileName=$baseExe
$type.GetMethod('Combine',$flags).Invoke($null,@($root,$build,$info,'no mod',[string[]]@('Window Title')))
$bin=Split-Path -Parent $info.FileName
Check ($info.FileName -ne $baseExe -and (Test-Path -LiteralPath $info.FileName)) 'The preset selects its separate modded runtime'
Check (!(Test-Path -LiteralPath (Join-Path $bin 'plugins/vise-menu.asi'))) 'An add-on alone does not install the trainer menu'
$plugin=Field $release 'communityAsset'
Check ((Get-FileHash -LiteralPath (Join-Path $bin 'plugins/window-title.asi')).Hash -eq $plugin.digest.Substring(7)) "Window Title matches $($plugin.digest)"
$zip=[IO.Compression.ZipFile]::OpenRead($archive)
$count=0
try{
    $prefix=[IO.Path]::GetFileNameWithoutExtension($asset.name)+'/'
    foreach($entry in $zip.Entries){
        if(!$entry.FullName.StartsWith($prefix) -or !$entry.Name){continue}
        $relative=$entry.FullName.Substring($prefix.Length)
        if($relative -notmatch '^(xinput1_4\.dll|vise_core\.dll|vise\.ini|profiles/.+|licenses/.+)$'){continue}
        $dest=Join-Path $bin $relative
        $stream=$entry.Open()
        try{$expected=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
        Check ((Get-FileHash -LiteralPath $dest).Hash -eq $expected) "VISE component matches upstream: $relative"
        $count++
    }
}finally{$zip.Dispose()}
Check ($count -ge 5) 'Verified VISE runtime, configuration, profiles and licenses'

# Use the public v0.9.2-alpha release to exercise its distinct XInput proxy.
$old=$type.GetField('Kerosene',$flags).GetValue($null)
$oldRelease=ReleaseFixture 'ACDevkit/Kerosene' 'v0.9.2-alpha' 'Kerosene-0.9.2-alpha-larp.zip' 1992223 '35d5cd041bb3907b96e83989be2d07f9dcdceede6ab087bb013fa14ecf42ffc5'
$type.GetMethod('Install',$flags).Invoke($old,@($root,$build,$oldRelease.PSObject.BaseObject,$stopped,$null))
$info.FileName=$baseExe
$type.GetMethod('Apply',$flags).Invoke($old,@($root,$build,$info))
$oldProxy=Join-Path (Split-Path -Parent $info.FileName) 'xinput1_4.dll'
$oldHash=(Get-FileHash -LiteralPath $oldProxy).Hash
Check ($oldHash -ne (Get-FileHash -LiteralPath (Join-Path $bin 'xinput1_4.dll')).Hash) 'The selected Kerosene and VISE proxies are different'
$failure=''
try{$type.GetMethod('Combine',$flags).Invoke($null,@($root,$build,$info,'kerosene',[string[]]@('Window Title')))}
catch{$failure=$_.Exception.GetBaseException().Message}
Check ($failure -match 'separate preset' -and $failure -match 'xinput1_4\.dll') "Incompatible preset rejected: $failure"
Check ($oldHash -eq (Get-FileHash -LiteralPath $oldProxy).Hash) 'The Kerosene proxy was preserved'
$combined=Join-Path $root 'profile/mod-sets'
Check (!(Test-Path -LiteralPath $combined) -or @(Get-ChildItem -LiteralPath $combined -Force).Count -eq 0) 'No incomplete combined runtime remains'

$priorVise=$type.GetMethod('ReviewedViseBundles',$flags).Invoke($null,@()) | Where-Object tag_name -eq 'v0.3.2'
$type.GetMethod('Install',$flags).Invoke($menu,@($root,$build,$priorVise.PSObject.BaseObject,$stopped,$null))
$info.FileName=$baseExe
$type.GetMethod('Apply',$flags).Invoke($menu,@($root,$build,$info))
$priorBin=Split-Path -Parent $info.FileName
$priorConfig=Join-Path $priorBin 'vise.ini'
[IO.File]::AppendAllText($priorConfig,"`n; user setting from previous install`n")
$priorConfigHash=(Get-FileHash -LiteralPath $priorConfig).Hash
$priorCoreHash=(Get-FileHash -LiteralPath (Join-Path $priorBin 'vise_core.dll')).Hash
# Model an existing 0.3.2 dependency copy retained by the upgrade.
foreach($file in 'xinput1_4.dll','vise_core.dll'){
    [IO.File]::Copy((Join-Path $priorBin $file),(Join-Path $bin $file),$true)
}
$type.GetMethod('Install',$flags).Invoke($menu,@($root,$build,$dep,$stopped,$null))
$launcherType=$assembly.GetType('Launcher',$true)
$info.FileName=$baseExe
Check ($launcherType.GetMethod('BuildMod',$flags).Invoke($null,@($root,$build)) -eq 'no mod') 'Installing the trainer keeps the build default at no mod'
$launcherType.GetMethod('ApplyLaunchMod',$flags).Invoke($null,@($root,$build,$info,'no mod'))
Check ($info.FileName -eq $baseExe) 'The no-mod preset still selects the base executable'
$launcherType.GetMethod('ApplyLaunchMod',$flags).Invoke($null,@($root,$build,$info,'VISE Menu'))
$menuBin=Split-Path -Parent $info.FileName
$menuHash='405ce1ce451bbd50b9ec2de5378eddfc712e54437049d0900c7030324715bf26'
Check ((Get-FileHash -LiteralPath (Join-Path $menuBin 'vise.ini')).Hash -eq $priorConfigHash) 'The 0.4.0 upgrade retains user changes to VISE settings'
Check ((Get-FileHash -LiteralPath (Join-Path $priorBin 'vise_core.dll')).Hash -eq $priorCoreHash) 'The previous 0.3.2 menu runtime remains intact'
Check ((Get-FileHash -LiteralPath (Join-Path $menuBin 'plugins/vise-menu.asi')).Hash -eq $menuHash) 'The trainer preset selects the published VISE Menu plugin'
Check (!(Test-Path -LiteralPath (Join-Path $menuBin 'plugins/window-title.asi'))) 'Trainer-only preset has no Window Title plugin'
$type.GetMethod('Combine',$flags).Invoke($null,@($root,$build,$info,'VISE Menu',[string[]]@('Window Title')))
$setBin=Split-Path -Parent $info.FileName
Check ($setBin -ne $menuBin -and $setBin -ne $bin) 'The combined preset uses its own runtime'
Check ((Get-FileHash -LiteralPath (Join-Path $setBin 'vise_core.dll')).Hash -eq (Get-FileHash -LiteralPath (Join-Path $menuBin 'vise_core.dll')).Hash) 'An existing 0.3.2 add-on uses the 0.4.0 trainer host in the combined preset'
Check ((Get-FileHash -LiteralPath (Join-Path $setBin 'plugins/window-title.asi')).Hash -eq $plugin.digest.Substring(7) -and
    (Get-FileHash -LiteralPath (Join-Path $setBin 'plugins/vise-menu.asi')).Hash -eq $menuHash) 'The shared preset contains both original plugin files'

# Make only ZIP timestamp metadata differ, keeping the archive valid and exactly the same size.
[string]$tampered=Join-Path $root 'changed-timestamp.zip'
[IO.File]::Copy($archive,$tampered)
$stream=[IO.File]::Open($tampered,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite)
try{$stream.Position=10;$original=$stream.ReadByte();$stream.Position=10;$stream.WriteByte($original -bxor 1)}finally{$stream.Dispose()}
Check ((Get-Item -LiteralPath $tampered).Length -eq (Get-Item -LiteralPath $archive).Length) 'Tampered control has the original archive size'

$packageType=$assembly.GetType('LocalModPackage',$true)
$previousProxy=[Net.WebRequest]::DefaultWebProxy
try{
    # Any attempt by the review or install to fetch additional files must fail here.
    [Net.WebRequest]::DefaultWebProxy=[Net.WebProxy]::new('http://127.0.0.1:1')
    $package=$packageType.GetMethod('Review',$flags).Invoke($null,@($archive,'VISE Menu'))
    $importBuild='1.3.1'
    $importBase=[IO.Directory]::CreateDirectory((Join-Path $root $importBuild)).FullName
    [IO.File]::Copy($baseExe,(Join-Path $importBase 'larp.exe'))
    $localRelease=$packageType.GetField('Release',$flags).GetValue($package)
    $type.GetMethod('Install',$flags).Invoke($menu,@($root,$importBuild,$localRelease,$stopped,$package))
    $launcherType.GetMethod('ApplyLaunchMod',$flags).Invoke($null,@($root,$importBuild,$info,'VISE Menu'))
    $fromZip=Join-Path (Split-Path -Parent $info.FileName) 'plugins/vise-menu.asi'
    Check ((Get-FileHash -LiteralPath $fromZip).Hash -eq $menuHash) 'The original ZIP reviews and installs offline with the same trainer'
    $failure=''
    try{$null=$packageType.GetMethod('Review',$flags).Invoke($null,@($tampered,'VISE Menu'))}
    catch{$failure=$_.Exception.GetBaseException().Message}
    Check ($failure -match '(?i)match|checksum|sha.?256') "Offline review rejects an altered same-size ZIP: $failure"
}finally{[Net.WebRequest]::DefaultWebProxy=$previousProxy}
Check ((Get-FileHash -LiteralPath $baseExe).Hash -eq $baseHash -and @(Get-ChildItem -LiteralPath $baseline -Force).Count -eq 1) 'The base runtime is unchanged'

# Simulate later publisher metadata and an identical (or incompatible) player layout.
# Only the names differ from the already verified 0.4.0 components; nothing is run.
$sourceType=$assembly.GetType('RuntimeSource',$true)
$catalog=$sourceType.GetProperty('Catalog',$flags)
if($null -eq $catalog){$sources=$sourceType.GetField('Catalog',$flags).GetValue($null)}
else{$sources=$catalog.GetValue($null,$null)}
$argsForParse=[object[]]@('https://github.com/letilav0/VISE','')
$publisher=$sourceType.GetMethod('Parse',$flags).Invoke($null,$argsForParse)
foreach($testTag in 'v9.0.1','v9.0.2'){
    $stem='VISE-Runner-Bundle-'+$testTag.Substring(1)+'-windows-x64'
    [string]$fixturePath=Join-Path $root ($stem+'.zip')
    $new=[IO.Compression.ZipFile]::Open($fixturePath,[IO.Compression.ZipArchiveMode]::Create)
    $source=[IO.Compression.ZipFile]::OpenRead($archive)
    try{
        foreach($entry in $source.Entries){
            if(!$entry.Name){continue}
            $member=$entry.FullName.Substring($entry.FullName.IndexOf('/')+1)
            if($member -notmatch '^(xinput1_4\.dll|vise_core\.dll|vise\.ini|profiles/|licenses/|plugins/vise-menu\.asi)'){continue}
            if($testTag -eq 'v9.0.2' -and $member -eq 'vise_core.dll'){continue}
            $out=$new.CreateEntry($stem+'/'+$member).Open()
            $inStream=$entry.Open()
            try{$inStream.CopyTo($out)}finally{$inStream.Dispose();$out.Dispose()}
        }
    }finally{$source.Dispose();$new.Dispose()}
    $fixture=ReleaseFixture 'letilav0/VISE' $testTag ($stem+'.zip') (Get-Item -LiteralPath $fixturePath).Length (Get-FileHash -LiteralPath $fixturePath).Hash
    $fixture.assets=@((Field $fixture 'communityAsset'))
    $releaseList=[Array]::CreateInstance($assembly.GetType('Release'),1)
    $releaseList.SetValue($fixture.PSObject.BaseObject,0)
    $local=$packageType.GetMethod('Match',$flags).Invoke($null,@($fixturePath,$menu,$publisher,$releaseList))
    $errorText=''
    try{$type.GetMethod('Install',$flags).Invoke($menu,@($root,$build,$fixture.PSObject.BaseObject,$stopped,$local))}catch{$errorText=$_.Exception.GetBaseException().Message}
    if($testTag -eq 'v9.0.1'){
        Check (!$errorText -and $type.GetMethod('Installed',$flags).Invoke($menu,@($root,$build)) -eq $testTag) "A future matching publisher layout uses its own verified bundle: $errorText"
    }else{
        Check ($errorText -match 'vise_core.dll' -and $type.GetMethod('Installed',$flags).Invoke($menu,@($root,$build)) -eq 'v9.0.1') "An incompatible publisher layout preserves the prior selected install: $errorText"
    }
}
