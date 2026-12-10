param([Parameter(Mandatory=$true)][string]$Launcher, [string]$LocalRuntime,
      [ValidateSet('nvidia','amd')][string]$DownloadForGpu)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$catalog = $assembly.GetType('CuratedCatalog', $true)
$trialType = $assembly.GetType('BuildTrial', $true)
$pcType = $assembly.GetType('HardwareProfile', $true)
$gpuType = $assembly.GetType('AdapterInfo', $true)
$builds = $catalog.GetField('builds',$flags).GetValue($null)
$trials = $catalog.GetField('trials',$flags).GetValue($null)
$verify = $catalog.GetMethod('Verify',$flags)
$match = $catalog.GetMethod('Recommendation',$flags)
function Check($ok, $text) { if (!$ok) { throw $text }; Write-Output "PASS $text" }
function Put($obj,$name,$value) { $obj.GetType().GetField($name,$flags).SetValue($obj,$value) }
function ReadField($obj,$name) { return $obj.GetType().GetField($name,$flags).GetValue($obj) }
function ReleaseOf($candidate) { return $candidate.GetType().GetMethod('Release',$flags).Invoke($candidate,@()) }
function Rejected($candidate) {
    try { $null=$verify.Invoke($null,@($candidate));return $false }
    catch { if($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw };return $true }
}
function Trial($candidate,$label,$p99,$long) {
    $fields=[string[]]@((ReadField $candidate Sha),$label,'2026-01-01','Test GPU','12','fixture-driver',
        'fixture-os','Test CPU','32','1920x1080','fixture-route','3','3',"$p99","$long",'synthetic test')
    return $trialType.GetMethod('Parse',$flags).Invoke($null,(,[string[]]$fields))
}
# Change the private in-memory fixture for this PowerShell process only.
$trials.Clear()
$a=$builds | Where-Object { (ReadField $_ Gpu) -eq 'nvidia' } | Select-Object -First 1
$b=$builds | Where-Object { (ReadField $_ Gpu) -eq 'nvidia' } | Select-Object -Skip 1 -First 1
Check ($null -ne $a -and $null -ne $b) 'two pinned fixture packages available'
Check (Rejected (ReleaseOf $a)) 'package-only evidence cannot authorize a download'
$pc=[Activator]::CreateInstance($pcType,$true);$gpu=[Activator]::CreateInstance($gpuType,$true)
Put $pc WindowsX64 $true;Put $gpu Vendor 'nvidia';Put $gpu Name 'NVIDIA GeForce RTX 4070'
$pcType.GetField('Adapters',$flags).GetValue($pc).Add($gpu)
$manual=$catalog.GetMethod('InstallOnly',$flags).Invoke($null,@($pc,$gpu))
$expected=@($builds | Where-Object { (ReadField $_ Gpu).Split('+') -contains 'nvidia' })
Check (@($manual).Count -eq $expected.Count) 'manual opt-in shows all reviewed NVIDIA packages'
$sources=$catalog.GetProperty('Sources',$flags).GetValue($null,$null)
$vodka=($sources | Where-Object { (ReadField $_ Id) -eq 'vodka' }).PSObject.BaseObject
$library=$catalog.GetMethod('LibraryPackages',$flags)
Check ($library.Invoke($null,@($vodka,$false,$false,$pc)).Count -gt 0) 'GeForce RTX can choose VODKA'
Put $gpu Name 'NVIDIA GeForce GTX 1080'
Check ($library.Invoke($null,@($vodka,$false,$false,$pc)).Count -eq 0) 'GeForce GTX is outside the upstream VODKA requirements'
Put $gpu Name 'NVIDIA GeForce RTX 4070'
$dilih=$assembly.GetType('RuntimeSource',$true).GetMethod('ByAdapter',$flags).Invoke($null,@('dilih'))
Check ($sources -contains $dilih) 'Library includes DILIH in the publisher list'
$visible=$catalog.GetMethod('LibraryPackages',$flags).Invoke($null,@($dilih,$false,$false,$pc))
Check ($visible.Count -gt 0 -and $visible[0].ToString().EndsWith('install tested only')) 'Library lists DILIH with installation-only evidence'
Check (Rejected $visible[0]) 'browsing an install-only release does not authorize a download'
$catalog.GetMethod('ConfirmLibraryChoice',$flags).Invoke($null,@($visible[0],$pc))
Check ($null -ne $verify.Invoke($null,@($visible[0]))) 'explicit Library install authorizes the reviewed DILIH archive'
$auto=$catalog.GetMethod('Available',$flags).Invoke($null,@($dilih,$false,$false))
Check ($auto.Count -eq 0) 'manual Library installs do not promote automatic updates'
$r=ReleaseOf $a
Put $gpu Vendor 'amd'
try { $catalog.GetMethod('ConfirmInstallOnly',$flags).Invoke($null,@($r,$pc,$gpu)); throw 'wrong vendor admitted' }
catch { if($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw } }
Check (Rejected $r) 'a different GPU vendor cannot confirm the fallback'
Put $gpu Vendor 'nvidia'
$catalog.GetMethod('ConfirmInstallOnly',$flags).Invoke($null,@($r,$pc,$gpu))
Check ($null -ne $verify.Invoke($null,@($r))) 'explicit install-only confirmation authorizes the exact asset'
$asset=(ReadField $r assets)[0]
Put $asset browser_download_url 'https://example.com/changed.zip'
Check (Rejected $r) 'manual choice still rejects a changed host'
$trials.Add((Trial $a 'compared' 30 2))
$r=ReleaseOf $a
Check ($null -ne $verify.Invoke($null,@($r))) 'exact source, tag, asset, size and hash accepted'
$asset=(ReadField $r assets)[0]
Put $asset digest ('sha256:'+('0'*64))
Check (Rejected $r) 'changed content at the same tag rejected'
$r=ReleaseOf $a; $asset=(ReadField $r assets)[0]
Put $asset browser_download_url 'https://example.com/download.zip'
Check (Rejected $r) 'mismatched download host rejected'
$r=ReleaseOf $a; $asset=(ReadField $r assets)[0]; Put $asset size ([int64]123)
Check (Rejected $r) 'mismatched byte length rejected'
Put $pc WindowsX64 $true;Put $pc Cpu 'Test CPU';Put $pc Os 'fixture-os';Put $pc RamGiB 32
Put $gpu Name 'Test GPU';Put $gpu Vendor 'nvidia';Put $gpu MemoryBytes ([int64]12GB);Put $gpu Driver 'fixture-driver'
function Rank($resolution){$arguments=[object[]]@($pc,$gpu,$resolution,$null);$label=$match.Invoke($null,$arguments);return $label}
Check ((Rank '1920x1080') -like 'Tested on this setup*') 'single exact build is a tested match'
$trials.Add((Trial $b 'compared' 45 6))
Check ((Rank '1920x1080') -like 'Best tested match*') 'matched repeated runs rank frame pacing'
Check ((Rank '3840x2160') -like 'No gameplay comparison*') '1080p evidence is kept out of 4K comparisons'
Put $gpu Driver 'different'
Check ((Rank '1920x1080') -like 'No gameplay comparison*') 'different drivers have no winner'
Put $gpu Driver 'fixture-driver'; Put $pc WindowsX64 $false
Check ((Rank '1920x1080') -like '*Windows x64*') 'unsupported architecture has no winner'
$actual=$pcType.GetMethod('Detect',$flags).Invoke($null,@())
Write-Output ("Local detector enumerated " + (ReadField $actual Adapters).Count + " hardware adapter(s).")

if ($DownloadForGpu) {
    $trials.Clear()
    Put $pc WindowsX64 $true;Put $gpu Vendor $DownloadForGpu
    foreach ($package in $catalog.GetMethod('InstallOnly',$flags).Invoke($null,@($pc,$gpu))) {
        $catalog.GetMethod('ConfirmInstallOnly',$flags).Invoke($null,@($package,$pc,$gpu))
        $tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
        $testRoot=[IO.Directory]::CreateDirectory((Join-Path $tempBase ('larp-review-download-'+[guid]::NewGuid().ToString('N')))).FullName
        try {
            $installer=if (ReadField $package iceBuild) { 'IceAmd' } else { 'Packages' }
            $assembly.GetType($installer,$true).GetMethod('Install',$flags).Invoke($null,@($testRoot,$package))
            $same=$catalog.GetMethod('SameInstalledBinary',$flags).Invoke($null,@($testRoot,$package))
            Check $same ("published package installed and exact executable verified: "+(ReadField $package name))
        } finally {
            $absolute=[IO.Path]::GetFullPath($testRoot)
            if ([IO.Path]::GetDirectoryName($absolute).TrimEnd('\') -eq $tempBase.TrimEnd('\') -and [IO.Path]::GetFileName($absolute) -match '^larp-review-download-[0-9a-f]{32}$') {
                Remove-Item -LiteralPath $absolute -Recurse -Force
            }
        }
    }
}

if ($LocalRuntime) {
    $localType=$assembly.GetType('LocalRuntime',$true)
    $copy=$localType.GetMethod('CopyInto',$flags)
    $locate=$localType.GetMethod('Locate',$flags)
    $path=(Resolve-Path -LiteralPath $LocalRuntime).Path
    $sample=$locate.Invoke($null,@($path))
    $tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    $testRoot=[IO.Directory]::CreateDirectory((Join-Path $tempBase ('larp-copy-qa-'+[guid]::NewGuid().ToString('N')))).FullName
    try {
        $dest=$copy.Invoke($sample,@($testRoot))
        $unitRoot=Join-Path $testRoot $dest
        $exe=Get-ChildItem -LiteralPath $unitRoot -Filter larp.exe -Recurse | Select-Object -First 1
        Check ((Get-FileHash -LiteralPath $exe.FullName).Hash -eq (Get-FileHash -LiteralPath $path).Hash) 'existing runtime copied using the reviewed file manifest'
        try { $null=$copy.Invoke($sample,@($testRoot)); throw 'copied into existing build' }
        catch { if($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw } }
        Check (Test-Path -LiteralPath $exe.FullName) 'copy never replaces an installed version'
        $extra=Join-Path $exe.DirectoryName 'unlisted-diagnostic.txt'
        [IO.File]::WriteAllText($extra,'fixture')
        $ownCopy=$locate.Invoke($null,@($exe.FullName))
        $clean=[IO.Directory]::CreateDirectory((Join-Path $testRoot 'copy-again')).FullName
        $null=$copy.Invoke($ownCopy,@($clean))
        Check (@(Get-ChildItem -LiteralPath $clean -Filter 'unlisted-diagnostic.txt' -Recurse).Count -eq 0) 'unlisted files are ignored when copying a local runtime'
        $shader=Get-ChildItem -LiteralPath (Join-Path $exe.DirectoryName 'shader-replace') -Filter '*.dxil' | Select-Object -First 1
        [IO.File]::AppendAllText($shader.FullName,'fixture')
        $fail=[IO.Directory]::CreateDirectory((Join-Path $testRoot 'damaged')).FullName
        try { $null=$copy.Invoke($ownCopy,@($fail)); throw 'copied a modified shader' }
        catch { if($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw } }
        Check (@(Get-ChildItem -LiteralPath $fail -Force).Count -eq 0) 'modified sidecar fails and partial copy is cleaned'
    } finally {
        $absolute=[IO.Path]::GetFullPath($testRoot)
        if ([IO.Path]::GetDirectoryName($absolute).TrimEnd('\') -eq $tempBase.TrimEnd('\') -and [IO.Path]::GetFileName($absolute) -match '^larp-copy-qa-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $absolute -Recurse -Force
        }
    }
}
