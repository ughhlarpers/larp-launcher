param([Parameter(Mandatory=$true)][string]$Launcher,[string]$ArchivedRoot)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$t=$assembly.GetType('PipelineCacheMigration',$true)
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$ret=$t.GetMethod('ForBuild',$flags)
$rule=$ret.Invoke($null,@('vodka-0.5.5'))
if(!$rule -or !$ret.Invoke($null,@('vodka-0.5.4')) -or !$ret.Invoke($null,@('minixs-2.1.2')) -or $ret.Invoke($null,@('vodka-0.5.3')) -or $ret.Invoke($null,@('1.3.1'))){throw 'Unexpected cache compatibility policy.'}
$seed=$t.GetMethod('Seed',$flags)
$prep=$t.GetMethod('Prepare',$flags)
$testPath=$t.GetMethod('EligiblePath',$flags)
$workspace=Join-Path ([IO.Path]::GetTempPath()) ('larp-pipeline-fixture-'+[Guid]::NewGuid().ToString('N'))
$free=[Func[long]]{64L*1024*1024*1024}
$low=[Func[long]]{1}
$idle=[Func[bool]]{ $false }
$active=[Func[bool]]{ $true }
$none=[System.Threading.CancellationToken]::None
$sourceTail='vodka-0.5.4\pipelines\blobs'
$targetTail='vodka-0.5.5\pipelines\blobs'
function Set-Blob([string]$Path,[byte[]]$Tag,[long]$DeclaredSize){
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $Path))
    $bytes=[byte[]]::new(64)
    [Array]::Copy($Tag,$bytes,8)
    [Array]::Copy([BitConverter]::GetBytes($DeclaredSize),0,$bytes,8,8)
    $bytes[63]=24
    [IO.File]::WriteAllBytes($Path,$bytes)
}
function Mode([string]$Name){
    return [IO.Directory]::CreateDirectory((Join-Path $workspace $Name)).FullName
}
function Assert-EmptyStage([string]$Root){
    if(@(Get-ChildItem -LiteralPath $Root -Force -Directory -Filter '.pipeline-seed-*').Count -ne 0){throw 'Abandoned active staging.'}
}
$tag=[Text.Encoding]::ASCII.GetBytes('VICBLOB1')
$key='00\1234567890abcdef1234567890abcd'
$cache=Mode 'copy'
try {
    $valid=Join-Path "$cache\$sourceTail" $key
    $reuse=Join-Path "$cache\$targetTail" $key
    Set-Blob $valid $tag 32
    Set-Blob "$cache\$sourceTail\10\1234567890abcdef1234567890abcd" $tag 31
    Set-Blob "$cache\$sourceTail\10\2234567890abcdef1234567890abcd" ([Text.Encoding]::ASCII.GetBytes('VICBLOB0')) 32
    Set-Blob "$cache\$sourceTail\00\unfinished.tmp" $tag 32
    Set-Blob "$cache\$sourceTail\warm-manifest-v1.bin" $tag 32
    Set-Blob "$cache\vodka-0.5.4\pipelines\created-pipelines.bin" $tag 32
    Set-Blob "$cache\vodka-0.5.4\shaders\translation.bin" $tag 32
    $result=$seed.Invoke($null,@($cache,$rule,$free,$idle,$none,$null))
    if($result.Copied -ne 1 -or $result.Skipped -ne 3 -or $result.Bytes -ne 64){throw "Wrong blob outcome. $($result.Message)"}
    if((Get-FileHash -LiteralPath $valid).Hash -ne (Get-FileHash -LiteralPath $reuse).Hash){throw 'Copied blob differs from source.'}
    if(@(Get-ChildItem -LiteralPath "$cache\vodka-0.5.5" -File -Recurse).Count -ne 1){throw 'Manifest, translation or partial file was copied.'}
    $before=(Get-FileHash -LiteralPath $reuse).Hash
    [IO.File]::WriteAllText($valid,'Changed for conflict fixture.')
    if($seed.Invoke($null,@($cache,$rule,$free,$idle,$none,$null)).Copied -or (Get-FileHash -LiteralPath $reuse).Hash -ne $before){throw 'Warmed target was changed.'}
    Assert-EmptyStage $cache

    $cache=Mode 'linked'
    $external=Mode 'cannot-copy-through-link'
    Set-Blob (Join-Path $external ([IO.Path]::GetFileName($key))) $tag 32
    [void][IO.Directory]::CreateDirectory("$cache\$sourceTail")
    $junction="$cache\$sourceTail\00"
    [void](New-Item -ItemType Junction -Path $junction -Target $external)
    try{
        if($seed.Invoke($null,@($cache,$rule,$free,$idle,$none,$null)).Copied -or (Test-Path "$cache\$targetTail")){
            throw 'Linked source bucket was copied.'
        }
    }finally{[IO.Directory]::Delete($junction,$false)}
    $cache=Mode 'guard'
    Set-Blob (Join-Path "$cache\$sourceTail" $key) $tag 32
    if($seed.Invoke($null,@($cache,$rule,$low,$idle,$none,$null)).Copied -or (Test-Path "$cache\$targetTail")){throw 'Disk-space gate failed.'}
    if($seed.Invoke($null,@($cache,$rule,$free,$active,$none,$null)).Copied -or (Test-Path "$cache\$targetTail")){throw 'Runtime-in-use gate failed.'}
    $gate=[System.Collections.Generic.Queue[bool]]::new()
    $gate.Enqueue($false);$gate.Enqueue($false);$gate.Enqueue($true)
    $startedDuringCopy=[Func[bool]]{ $gate.Dequeue() }
    if($seed.Invoke($null,@($cache,$rule,$free,$startedDuringCopy,$none,$null)).Copied -or (Test-Path "$cache\$targetTail")){throw 'Runtime started during copy but the stage was published.'}
    Assert-EmptyStage $cache
    $cancel=[Threading.CancellationTokenSource]::new()
    try {
        $gate=[System.Collections.Generic.Queue[bool]]::new()
        $gate.Enqueue($false);$gate.Enqueue($false)
        $cancelDuringCopy=[Func[bool]]{ $out=$gate.Dequeue();if($gate.Count -eq 0){$cancel.Cancel()};return $out }
        try { [void]$seed.Invoke($null,@($cache,$rule,$free,$cancelDuringCopy,$cancel.Token,$null)); throw 'Cancellation was ignored.' }
        catch [Management.Automation.MethodInvocationException] {if($_.Exception.InnerException -isnot [System.OperationCanceledException]){throw}}
        if(Test-Path "$cache\$targetTail"){throw 'Partial cache was published after cancellation.'}
        Assert-EmptyStage $cache
    }finally{$cancel.Dispose()}

    $mini=$ret.Invoke($null,@('minixs-2.1.2'))
    $cache=Mode 'mini-scopes'
    $scope='blobs-windows-v1-'+('a'*64)+'-0123456789abcdef-plain'
    foreach($name in @($scope, $scope.Replace('-plain','-pix'), 'blobs-deadbeefdeadbeef','blobs')){
        Set-Blob (Join-Path "$cache\minixs-2.1.1\pipelines\$name" $key) $tag 32
    }
    $miniResult=$seed.Invoke($null,@($cache,$mini,$free,$idle,$none,$null))
    if($miniResult.Copied -ne 1 -or !(Test-Path "$cache\minixs-2.1.2\pipelines\$scope\$key") -or
        @(Get-ChildItem -LiteralPath "$cache\minixs-2.1.2\pipelines" -Directory).Count -ne 1){
        throw 'MiniXS native adapter/driver namespace preserved incorrectly or incompatible scopes were copied.'
    }
    $root=Mode 'entry-point'
    $effective="$root\profile\build-caches\vodka-0.5.5"
    if(!$testPath.Invoke($null,@($root,$rule,$effective,"$root\profile\cache",$null)) -or
        $testPath.Invoke($null,@($root,$rule,$effective,"$workspace\custom-cache",$null)) -or
        $testPath.Invoke($null,@($root,$rule,"$workspace\custom-cache",$null,$null)) -or
        $testPath.Invoke($null,@($root,$rule,$effective,$null,"$workspace\external-cache"))){
        throw 'Default versus explicit cache routing failed.'
    }
    if($ArchivedRoot){
        foreach($id in 'vodka-0.5.4','vodka-0.5.5'){
            $dest="$root\$id"
            [void][IO.Directory]::CreateDirectory($dest)
            [IO.File]::Copy("$ArchivedRoot\$id\vodka.exe","$dest\vodka.exe")
        }
        $old="$ArchivedRoot\profile\build-caches\$sourceTail"
        $subset=@(Get-ChildItem -LiteralPath (Join-Path $old '00') -File | Where-Object Name -match '^[0-9a-f]{30}$' | Select-Object -First 4)
        if($subset.Count -ne 4){throw 'Archived subset not found.'}
        $originHash=@{}
        foreach($file in $subset){
            $seedPath="$root\profile\build-caches\$sourceTail\00"
            [void][IO.Directory]::CreateDirectory($seedPath)
            [IO.File]::Copy($file.FullName,(Join-Path $seedPath $file.Name))
            $originHash[$file.Name]=(Get-FileHash -LiteralPath $file.FullName).Hash
        }
        $wrong="$root\vodka.exe"
        [IO.File]::WriteAllText($wrong,'Invalid engine.')
        if($prep.Invoke($null,@($root,$rule,$wrong,$effective,"$root\profile\cache",$null,$idle,$none,$null)).Copied -or (Test-Path $effective)){throw 'Changed final engine passed verification.'}
        $res=$prep.Invoke($null,@($root,$rule,"$root\vodka-0.5.5\vodka.exe",$effective,"$root\profile\cache",$null,$idle,$none,$null))
        if($res.Copied -ne 4){throw "Exact archived subset was not reused: $($res.Message)"}
        foreach($file in $subset){
            if((Get-FileHash -LiteralPath "$effective\pipelines\blobs\00\$($file.Name)").Hash -ne $originHash[$file.Name] -or
                (Get-FileHash -LiteralPath $file.FullName).Hash -ne $originHash[$file.Name]){throw 'Copied or original archived bytes differ.'}
        }
        $t.GetMethod('RememberSourceBeforeCleanup',$flags).Invoke($null,@($root,'vodka-0.5.4'))
        $pin="$root\profile\build-caches\vodka-0.5.4\.launcher-pipeline-source-v1"
        if(!(Test-Path -LiteralPath $pin)){throw 'Old verified engine was not recorded before cleanup.'}
        $apart=Mode 'recycled-fixture'
        [IO.Directory]::Move("$root\vodka-0.5.4","$apart\old-runtime")
        [IO.Directory]::Move($effective,"$apart\seeded-cache")
        $kept=$prep.Invoke($null,@($root,$rule,"$root\vodka-0.5.5\vodka.exe",$effective,"$root\profile\cache",$null,$idle,$none,$null))
        if($kept.Copied -ne 4){throw "Retained pipelines could not seed after build-only cleanup: $($kept.Message)"}
        [IO.Directory]::Move($effective,"$apart\seeded-cache-after-cleanup")
        [IO.File]::WriteAllText($pin,('0'*64))
        if($prep.Invoke($null,@($root,$rule,"$root\vodka-0.5.5\vodka.exe",$effective,"$root\profile\cache",$null,$idle,$none,$null)).Copied -or (Test-Path $effective)){
            throw 'A mismatched retained source receipt was accepted.'
        }
        'PASS verified-engine entry point reused four real archived blobs before and after build-only cleanup; mismatched receipt blocked.'
    }
    'PASS exact policy, bounded staging, runtime/disk/cancel guards, fresh target commit, and exclusions.'
} finally {
    if([IO.Directory]::Exists($workspace)){
        $resolved=(Resolve-Path -LiteralPath $workspace).Path
        if($resolved -eq $workspace -and ([IO.Path]::GetFileName($resolved) -match '^larp-pipeline-fixture-[a-f0-9]{32}$') -and
           ([IO.Path]::GetDirectoryName($resolved).TrimEnd('\') -eq [IO.Path]::GetTempPath().TrimEnd('\'))){
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
