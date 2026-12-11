param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
$binary=(Resolve-Path -LiteralPath $Launcher).Path
if ($PSVersionTable.PSEdition -eq 'Core') {
    & (Join-Path $env:windir 'System32\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -File $PSCommandPath -Launcher $binary
    exit $LASTEXITCODE
}
$assembly=[Reflection.Assembly]::LoadFrom($binary)
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic,Instance'
function Method($type,$name){$assembly.GetType($type,$true).GetMethod($name,$flags)}
function Field($obj,$name){$obj.GetType().GetField($name,$flags).GetValue($obj)}
function Check($ok,$message){if(!$ok){throw $message};Write-Output ('PASS '+$message)}
function Snapshot($folder){
    (Get-ChildItem -LiteralPath $folder -File -Recurse | Sort-Object FullName | ForEach-Object {
        $_.FullName.Substring($folder.Length)+' '+(Get-FileHash -LiteralPath $_.FullName).Hash
    }) -join [Environment]::NewLine
}
$builds=$assembly.GetType('CuratedCatalog',$true).GetProperty('ReviewedBuilds',$flags).GetValue($null,$null)
$previous=($builds | Where-Object {(Field (Field $_ 'Source') 'Id') -eq 'vodka' -and (Field $_ 'Tag') -eq 'v0.5.2'}).PSObject.BaseObject
$source=Field $previous 'Source'
$old=$previous.GetType().GetMethod('Release',$flags).Invoke($previous,@())
$hardware=(Method 'HardwareProfile' 'Detect').Invoke($null,@())
$null=(Method 'CuratedCatalog' 'ConfirmLibraryChoice').Invoke($null,@($old,$hardware))
$api=(New-Object Net.WebClient)
$api.Headers['User-Agent']='LARP-Launcher integration test'
try{$text=$api.DownloadString('https://api.github.com/repos/skuza-oss/vodka/releases/tags/v0.5.4')}finally{$api.Dispose()}
Add-Type -AssemblyName System.Web.Extensions
$release=(New-Object Web.Script.Serialization.JavaScriptSerializer).Deserialize($text,$assembly.GetType('Release',$true))
$asset=($release.assets | Where-Object name -eq 'vodka-win64.zip').PSObject.BaseObject
$tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$root=(New-Item -ItemType Directory -Path (Join-Path $tempRoot ('larp-vodka-publisher-'+[guid]::NewGuid().ToString('N')))).FullName
try{
    $oldRoot=Join-Path $root 'vodka-0.5.2'
    $null=(Method 'Packages' 'Install').Invoke($null,@($root.PSObject.BaseObject,$old))
    $profile=New-Item -ItemType Directory -Path (Join-Path $root 'profile')
    [IO.File]::WriteAllText((Join-Path $profile.FullName 'presets.json'),'[{"Name":"Keep","Build":"vodka-0.5.2","Mod":"no mod"}]')
    [IO.File]::WriteAllText((Join-Path $profile.FullName 'settings.json'),'{"unchanged":true}')
    $state=Snapshot $profile.FullName
    $baseline=Snapshot $oldRoot
    $argsForNew=@($root.PSObject.BaseObject,$previous,$release,$asset)
    $install=Method 'PublisherRuntimeInstall' 'Install'
    $id=$install.Invoke($null,$argsForNew)
    $new=Join-Path $root $id
    Check ($id -eq 'vodka-0.5.4') 'Unreviewed build installed in its own version folder'
    Check ((Snapshot $profile.FullName) -eq $state -and (Snapshot $oldRoot) -eq $baseline) 'Old runtime files, pinned preset and launcher settings preserved'
    $receipt=Get-Content -LiteralPath (Join-Path $new '.launcher-publisher.json') -Raw | ConvertFrom-Json
    Check ($receipt.ArchiveSha256 -eq '390db9da2c6b7a8dfd61b92788b3648462d8c8716c157499d5423fb32dea4381') 'Publisher ZIP SHA-256 recorded'
    $hashes=@{'vodka.exe'='a1cdb4bcc922100ee138f37417f5cfd5a1d8b52086bb39308131bcde8b663f77';'D3D12\D3D12Core.dll'='70a6d47d335b4a15180544c01a35b84474522a369dc582d85fe057313a3aeaa0';'D3D12\d3d12SDKLayers.dll'='3140822f550003d322b0a0681e0c40af7364c561296a1d7eeb96b3258c9cd32d';'SDL3.dll'='66844f10251cc1c10619ed5d8e4e3224f564900ee6d69ba87d63de782addae40';'sdl3-license.txt'='1c040b8271b37e5076359f8fd54240e371114112924d2df81ef87c7d6a1dfdfd'}
    foreach($name in $hashes.Keys){Check ((Get-FileHash -LiteralPath (Join-Path $new $name)).Hash -eq $hashes[$name]) ('Verified '+$name)}
    Check ((Get-ChildItem -LiteralPath (Join-Path $new 'shader-replace') -File -Filter '*.dxil').Count -gt 0) 'Replacement shaders installed'
    Check (!(Test-Path -LiteralPath (Join-Path $new 'vodka-launcher.exe')) -and !(Test-Path -LiteralPath (Join-Path $new 'scripts'))) 'Excluded bundled launcher and installer scripts'
    Check ((Method 'PublisherRuntimeInstall' 'MatchesInstalled').Invoke($null,$argsForNew)) 'Exact installed publisher receipt recognized'
    Check ((Method 'PublisherRuntimeInstall' 'InstalledVersion').Invoke($null,@($root.PSObject.BaseObject,$id,$previous)).ToString() -eq '0.5.4') 'Installed publisher version detected for future updates'
    Check ($install.Invoke($null,$argsForNew) -eq $id) 'Repeated install preserved the existing copy'
    $asset.digest='sha256:'+('0'*64)
    try{$null=$install.Invoke($null,$argsForNew);throw 'Replaced build accepted'}catch{if($_.Exception.GetBaseException() -isnot [IO.IOException]){throw}}
    Check ((Snapshot $oldRoot) -eq $baseline -and (Snapshot $profile.FullName) -eq $state) 'Same-version replacement refused without changes'
    $other=New-Item -ItemType Directory -Path (Join-Path $root 'failed')
    try{$null=$install.Invoke($null,@($other.FullName,$previous,$release,$asset));throw 'Checksum mismatch accepted'}catch{if($_.Exception.GetBaseException() -isnot [IO.IOException]){throw}}
    Check (@(Get-ChildItem -LiteralPath $other.FullName -Force).Count -eq 0) 'Failed digest leaves no partial install'
}finally{
    $actual=Get-Item -LiteralPath $root
    if($actual.Parent.FullName -eq $tempRoot -and $actual.Name -match '^larp-vodka-publisher-[0-9a-f]{32}$'){
        Remove-Item -LiteralPath $actual.FullName -Recurse -Force
    }
}
