param([Parameter(Mandatory=$true)][string]$Launcher,[switch]$CheckPublishers)
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -eq 'Core'){
    $arguments=@('-NoProfile','-File',$PSCommandPath,'-Launcher',$Launcher)
    if($CheckPublishers){$arguments+='-CheckPublishers'}
    & (Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe') @arguments
    exit $LASTEXITCODE
}
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
$type=$assembly.GetType('ModUpdate',$true)
$assetType=$assembly.GetType('Asset',$true)
$releaseType=$assembly.GetType('Release',$true)
function Package($repo,$tag,$name) {
    $asset=[Activator]::CreateInstance($assetType)
    $asset.name=$name
    $asset.digest='sha256:'+'c'*64
    $asset.size=128
    $asset.browser_download_url='https://github.com/'+$repo+'/releases/download/'+$tag+'/'+$name
    $release=[Activator]::CreateInstance($releaseType)
    $release.tag_name=$tag
    $release.assets=@($asset)
    return $release
}
function Inspect([string]$name,$release) {
    return $type.GetMethod('Inspect',$flags).Invoke($null,@($name,$release.PSObject.BaseObject))
}
function Field($object,[string]$name) {return $type.GetField($name,$flags).GetValue($object)}
function Expect($condition,$message) {if(!$condition){throw $message}}
$future=Package 'letilav0/VISE' 'v9.8.7' 'VISE-Runner-Bundle-9.8.7-windows-x64.zip'
$entry=Inspect 'VISE Menu' $future
Expect ((Field $entry Package).tag_name -eq 'v9.8.7' -and !(Field $entry Reviewed)) 'Unreviewed future VISE Windows bundle should require publisher opt-in.'
$future.assets[0].name='VISE-Developer-SDK-9.8.7-windows-x64.zip'
Expect ($null -eq (Field (Inspect 'VISE Menu' $future) Package)) 'Never offer an SDK instead of the runner.'
$future=Package 'someone-else/VISE' 'v9.8.7' 'VISE-Runner-Bundle-9.8.7-windows-x64.zip'
Expect ($null -eq (Field (Inspect 'VISE Menu' $future) Package)) 'Reject different owner.'
$story=$assembly.GetType('StoryMod',$true)
$menu=$story.GetField('ViseMenu',$flags).GetValue($null)
$pin=$story.GetMethod('Latest',$flags).Invoke($menu,@())
Expect (Field (Inspect 'VISE Menu' $pin) Reviewed) 'Reviewed VISE bytes should match the bundled receipt.'
$replaced=Package 'letilav0/VISE' $pin.tag_name $pin.assets[0].name
Expect ($null -eq (Field (Inspect 'VISE Menu' $replaced) Package)) 'Different bytes at a reviewed VISE tag must be blocked.'
$release=Package 'iamdopamine/Meritline' 'v1.1.0' 'Achievements.dll'
$release.prerelease=$true
Expect ((Field (Inspect 'Meritline' $release) Package).prerelease) 'Meritline explicitly supports publisher prereleases.'
$release=Package 'joeplenty/menyoo-dx12' 'v3.7.1' 'Menyoo-DX12-v3.7.1-Windows-x64.zip'
Expect ((Field (Inspect 'Menyoo' $release) Package).tag_name -eq 'v3.7.1') 'Menyoo Windows package must be selectable.'
$release.assets[0].digest=$null
Expect ($null -eq (Field (Inspect 'Menyoo' $release) Package)) 'Missing publisher digest must block installation.'
$newer=$type.GetMethod('Newer',$flags)
Expect (!$newer.Invoke($null,@('v0.5.0','v0.4.0'))) 'Preset downloads must not downgrade an already newer mod.'
Expect ($newer.Invoke($null,@('v0.9.0-alpha','v0.10.2-alpha'))) 'Numeric tag comparisons must work with prerelease suffixes.'
Write-Output 'PASS publisher opt-in version selection, runner matching, reviewed hash, owner, digest, prerelease and downgrade checks.'
if($CheckPublishers){
    foreach($name in @('Menyoo','kerosene','x3Vice','VISE Menu','x3GPS','Meritline','Modmee Character Editor','Account Name','Window Title','protagonist swap')){
        $update=$type.GetMethod('Check',$flags).Invoke($null,@($name))
        $release=Field $update Package
        Expect ($null -ne $release) "No supported package for $name."
        Write-Output "$name $($release.tag_name) ($($release.assets.Count) release assets)"
    }
}
