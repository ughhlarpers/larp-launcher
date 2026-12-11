param([Parameter(Mandatory=$true)][string]$Launcher,[switch]$Baseline)
$ErrorActionPreference='Stop'
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'Run the fixture in Windows PowerShell with -STA.'}
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$asm=[Reflection.Assembly]::LoadFrom($Launcher)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$win=$asm.GetType('LauncherWindow',$true)
$choice=$asm.GetType('ArtworkChoice',$true)
$form=[Activator]::CreateInstance($win,$true)
try{
    $form.ClientSize=[Drawing.Size]::new(900,520)
    [void]$form.Handle
    $state=[Activator]::CreateInstance($choice,$true)
    $state.Scene=4
    $win.GetField('homeArt',$flags).SetValue($form,$state)
    $win.GetMethod('SelectArtwork',$flags).Invoke($form,@('home'))
    $field=$win.GetField('menuBackground',$flags)
    $previous=$field.GetValue($form)
    if($null -eq $previous){throw 'Initial artwork did not render.'}
    $renders=0
    foreach($n in 1..12){
        $form.ClientSize=[Drawing.Size]::new(900+($n*3),520+$n)
        $current=$field.GetValue($form)
        if(![Object]::ReferenceEquals($previous,$current)){$renders++;$previous=$current}
    }
    if($Baseline){
        if($renders -ne 12){throw "Baseline expected 12 synchronous rebuilds, saw $renders."}
    }else{
        if($renders -ne 0){throw "Resize burst rebuilt artwork synchronously $renders times."}
        $until=[DateTime]::UtcNow.AddSeconds(3)
        do {
            [Windows.Forms.Application]::DoEvents()
            $current=$field.GetValue($form)
            if(!$current -or $current.Size -ne $form.ClientSize){Start-Sleep -Milliseconds 15}
        }while((!$current -or $current.Size -ne $form.ClientSize) -and [DateTime]::UtcNow -lt $until)
        if($current.Size -ne $form.ClientSize){throw 'Artwork did not render at the final size.'}
    }
    "PASS: $renders synchronous background rebuilds for 12 placements, final size $($current.Size)."
}finally{$form.Dispose()}