param([Parameter(Mandatory=$true)][string]$Launcher,
      [Parameter(Mandatory=$true)][string]$TestFolder,
      [switch]$Download)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$flags=[Reflection.BindingFlags]'NonPublic,Public,Static,Instance'
$catalog=$assembly.GetType('CuratedCatalog',$true)
$source=$assembly.GetType('RuntimeSource',$true).GetMethod('ByAdapter',$flags).Invoke($null,@('leonida'))
$root=[IO.Directory]::CreateDirectory((Join-Path $TestFolder ('leonida-test-'+[Guid]::NewGuid().ToString('N')))).FullName
if(!$source.GetType().GetProperty('HasChannels',$flags).GetValue($source,$null)){throw 'Leonida needs separate NVIDIA and AMD update channels'}
$game=Join-Path $root 'game-test.exe'
[IO.File]::WriteAllText($game,'This test checks launch settings without starting a game.')
function Check($ok,$message){if(!$ok){throw $message};Write-Output "PASS $message"}
function Field($obj,$name){$obj.GetType().GetField($name,$flags).GetValue($obj)}
$origin=[Uri]'https://git.gtahub.st/LeonidaLarpCity/Leonida-Larp-City-Launcher/releases/download/v1.1/package.zip'
$cdn=[Uri]'https://lucia.best/git/LeonidaLarpCity/Leonida-Larp-City-Launcher/v1.1/3982/package.zip'
$redirect=$catalog.GetMethod('ForgeAssetRedirect',$flags)
Check ($redirect.Invoke($null,@($origin,$cdn))) 'Published Forgejo CDN path is accepted'
Check (!$redirect.Invoke($null,@($origin,[Uri]($cdn.AbsoluteUri.Replace('v1.1','v2.0'))))) 'Mismatched CDN tag is rejected'
foreach($gpu in 'nvidia','amd'){
    $adapter=[Activator]::CreateInstance($assembly.GetType('AdapterInfo'),$true)
    $adapter.GetType().GetField('Vendor',$flags).SetValue($adapter,$gpu)
    $pc=[Activator]::CreateInstance($assembly.GetType('HardwareProfile'),$true)
    $pc.GetType().GetField('WindowsX64',$flags).SetValue($pc,$true)
    $pc.GetType().GetField('Adapters',$flags).GetValue($pc).Add($adapter)
    $choices=$catalog.GetMethod('LibraryPackages',$flags).Invoke($null,@($source,($gpu -eq 'amd'),$false,$pc))
    Check ($choices.Count -eq 1 -and $choices[0].ToString().StartsWith('v1.3')) "$gpu package version shown correctly"
    $r=$choices[0]
    $folder=$r.GetType().GetProperty('Folder',$flags).GetValue($r,$null)
    Check ($folder -eq "leonida-$gpu-1.3" -and $r.tag_name -eq 'v1.1') "$gpu installation and upstream link selected"
    $catalog.GetMethod('ConfirmInstallOnly',$flags).Invoke($null,@($r,$pc,$adapter))
    $review=$catalog.GetMethod('Verify',$flags).Invoke($null,@($r))
    Check ((Field $review Gpu) -eq $gpu) "$gpu engine has its own reviewed receipt"
    if(!$Download){continue}
    $assembly.GetType('Packages').GetMethod('Install',$flags).Invoke($null,@($root,$r))
    $dir=Join-Path $root $folder
    $engine=if($gpu -eq 'nvidia'){'larp-nv.exe'}else{'larp.exe'}
    $files=@(Get-ChildItem -LiteralPath $dir -Recurse -File)
    $count=if($gpu -eq 'nvidia'){181}else{168}
    Check ($files.Count -eq $count -and @($files | Where-Object Extension -eq '.exe').Count -eq 1) "$gpu installation contains only its reviewed engine and dependencies"
    Check (!(Test-Path -LiteralPath (Join-Path $dir 'dxgi.dll'))) "$gpu installation excludes the bundled mod"
    $path=Join-Path $dir $engine
    Check ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq (Field $review BinSha)) "$gpu published engine bytes match"
    $local=$assembly.GetType('LocalRuntime').GetMethod('Locate',$flags).Invoke($null,@([string]$path))
    $copy=[IO.Directory]::CreateDirectory((Join-Path $root ("local-"+$gpu))).FullName
    $copied=$local.GetType().GetMethod('CopyInto',$flags).Invoke($local,@([string]$copy))
    Check ($copied -eq $folder -and (Get-ChildItem -LiteralPath (Join-Path $copy $folder) -Recurse -File).Count -eq $count) "$gpu offline import keeps the selected engine"
    $info=$assembly.GetType('Packages').GetMethod('LaunchInfo',$flags).Invoke($null,@([string]$root,[string]$folder,[string]$game,'1280x720','windowed','auto','series-s'))
    $assembly.GetType('LeonidaRuntime').GetMethod('Configure',$flags).Invoke($null,@($info,$root,$folder))
    $shader=if($gpu -eq 'nvidia'){'shader-replace-nv'}else{'shader-replace'}
    Check ($info.FileName -eq $path -and $info.EnvironmentVariables['LARP_SHADER_REPLACE'] -eq (Join-Path $dir $shader)) "$gpu launch resolves its original executable and shaders"
    if($gpu -eq 'nvidia'){Check ($info.EnvironmentVariables['LARP_NVPROFILE'] -eq '0') 'Automatic NVIDIA driver profile writes are off'}
    $info.Arguments='config'
    $info.CreateNoWindow=$true
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    $info.EnvironmentVariables['LARP_NVPROFILE']='0'
    foreach($kind in 'game','cache','data'){
        $isolated=[IO.Directory]::CreateDirectory((Join-Path $root ("config-"+$gpu+"-"+$kind))).FullName
        $info.EnvironmentVariables['LARP_'+$kind.ToUpperInvariant()+'_DIR']=$isolated
    }
    $process=[Diagnostics.Process]::Start($info)
    try{
        $stdout=$process.StandardOutput.ReadToEndAsync()
        $stderr=$process.StandardError.ReadToEndAsync()
        if(!$process.WaitForExit(15000)){$process.Kill();throw "$gpu config command timed out"}
        $text=$stdout.Result+$stderr.Result
        Check ($process.ExitCode -eq 0) "$gpu config command exited successfully"
        foreach($key in 'LARP_GAME_DIR','LARP_CACHE_DIR','LARP_DATA_DIR'){
            Check ($text.Contains($info.EnvironmentVariables[$key])) "$gpu confirmed the isolated $key path"
        }
    } finally {$process.Dispose()}
}
