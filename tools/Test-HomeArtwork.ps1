param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$type=$assembly.GetType('HomeArtwork',$true)
$choice=$assembly.GetType('ArtworkChoice',$true)
$sample=[IO.Path]::Combine([IO.Path]::GetTempPath(),'larp-art-test-'+[Guid]::NewGuid().ToString('N'))
$photo=[IO.Path]::Combine($sample,'sample.jpg')
$profile=[IO.Path]::Combine($sample,'profile')
$stored=[IO.Path]::Combine($profile,'home-art.json')
[void][IO.Directory]::CreateDirectory($sample)
$library=Join-Path $profile 'artwork-library'
try {
    $blank=$type.GetMethod('Load',$flags).Invoke($null,@($sample))
    if($blank.Scene -ne 0 -or $choice.GetMethod('Image',$flags).Invoke($blank,@())){throw 'Fresh profiles must have no artwork.'}
    $nullImage=$type.GetMethod('Banner',$flags).Invoke($null,@([Drawing.Size]::new(50,50),0,$null,$blank))
    try {if($nullImage.GetPixel(25,25).R -ne 9){throw 'Blank artwork should render as an untextured canvas.'}}
    finally{$nullImage.Dispose()}
    $bitmap=New-Object Drawing.Bitmap 2100,1050
    try {
        $draw=[Drawing.Graphics]::FromImage($bitmap)
        try {$draw.Clear([Drawing.Color]::Goldenrod)} finally {$draw.Dispose()}
        $bitmap.Save($photo,[Drawing.Imaging.ImageFormat]::Jpeg)
    } finally {$bitmap.Dispose()}
    $art=[Activator]::CreateInstance($choice,$true)
    $art.Photo=$type.GetMethod('ReadPhoto',$flags).Invoke($null,@($photo))
    $art.X=.36; $art.Y=.68; $art.Zoom=1.25
    $type.GetMethod('Save',$flags).Invoke($null,@($sample,$art))
    $restored=$type.GetMethod('Load',$flags).Invoke($null,@($sample))
    if($restored.Zoom -ne 1.25 -or $restored.X -ne .36 -or $restored.Y -ne .68){throw 'Crop did not survive reopening.'}
    $image=$choice.GetMethod('Image',$flags).Invoke($restored,@())
    try {
        if($image.Width -ne 1920 -or $image.Height -ne 960){throw 'Downscaled image dimensions differ.'}
        $size=[Drawing.Size]::new(1080,583)
        $render=$type.GetMethod('Banner',$flags).Invoke($null,@($size,63,$image,$restored))
        try {
            if($render.Width -ne 1080 -or $render.Height -ne 583 -or $render.GetPixel(0,0).R -ne 9){throw 'Banner bounds differ.'}
        } finally {$render.Dispose()}
    } finally {$image.Dispose()}
    $art.Photo=$null
    $type.GetMethod('Save',$flags).Invoke($null,@($sample,$art))
    if($type.GetMethod('Load',$flags).Invoke($null,@($sample)).Photo){throw 'Previous photo persisted after resetting artwork.'}
    'PASS imported screenshot, downscaling, saved crop, native render and reversible replacement.'
    $menu=$assembly.GetType('MenuArtwork',$true)
    $ids=@($menu.GetProperty('HomeScenes',$flags).GetValue($null))
    if($ids.Count -ne 37 -or $ids[0] -ne 1 -or $ids[36] -ne 37){throw 'The built-in gallery is incomplete.'}
    foreach($id in $ids){
        $image=$menu.GetMethod('Load',$flags).Invoke($null,@([int]$id))
        try{if($image.Width -le 0 -or $image.Height -le 0){throw "Built-in image $id is empty."}}
        finally{$image.Dispose()}
    }
    $art.Scene=37;$art.Photo=$null
    $type.GetMethod('Save',$flags).Invoke($null,@($sample,$art))
    if($type.GetMethod('Load',$flags).Invoke($null,@($sample)).Scene -ne 37){throw 'Additional built-in choice did not survive reopening.'}
    $notPhoto=[IO.Path]::Combine($sample,'notes.txt')
    [IO.File]::WriteAllText($notPhoto,'Ignore notes.')
    $pictures=@($type.GetMethod('FolderPhotos',$flags).Invoke($null,@($sample)))
    if($pictures.Count -ne 1 -or [IO.Path]::GetFileName($pictures[0]) -ne 'sample.jpg'){throw 'Folder import picked files other than direct PNG/JPEG images.'}
    try{
        [void]$type.GetMethod('ReadPhoto',$flags).Invoke($null,@($notPhoto))
        throw 'Non-image unexpectedly decoded.'
    }catch [System.Management.Automation.MethodInvocationException] {
        if($null -eq $_.Exception.InnerException){throw}
    }
    $font=[Drawing.Font]::new('Segoe UI',10)
    $sheet=$type.GetMethod('Editor',$flags).Invoke($null,@($sample,$font,[Drawing.Size]::new(1080,520)))
    try {
        $sheet.TopLevel=$false
        $sheet.FormBorderStyle=[Windows.Forms.FormBorderStyle]::None
        foreach($width in @(560,1020)){
            $sheet.ClientSize=[Drawing.Size]::new($width,400)
            $sheet.PerformLayout()
            $box=$sheet.Controls.Find('homeArtChoices',$true)[0]
            $slider=$sheet.Controls.Find('homeArtZoom',$true)[0]
            if($box.GetType().Name -ne 'LauncherDropdown' -or $box.BackColor.R -gt 40 -or $box.Items.Count -ne 38){throw "Artwork dropdown mismatch: type $($box.GetType().Name), red $($box.BackColor.R), count $($box.Items.Count)."}
            if(@($box.Items | Where-Object { $_.ToString() -in @('At the plaza','On the water','Night out') }).Count -ne 3){throw 'Existing scene names were changed.'}
            if($box.SelectedItem.ToString() -ne 'Retro Cocktail'){throw 'Saved built-in artwork not selected in editor.'}
            foreach($name in 'homeArtChoose','homeArtFolder','homeArtApply','homeArtCancel'){
                $b=$sheet.Controls.Find($name,$true)[0]
                $b.Parent.PerformLayout()
                $label=[Windows.Forms.TextRenderer]::MeasureText($b.Text,$b.Font)
                if($b.Width -lt $label.Width+12 -or $b.Right -gt $b.Parent.ClientSize.Width){
                    throw "Button $name is clipped at editor width $width (bounds $($b.Bounds), parent width $($b.Parent.ClientSize.Width))."
                }
            }
            if($slider.AccessibilityObject.Role -ne [Windows.Forms.AccessibleRole]::Slider){throw 'Zoom is not exposed as a slider.'}
        }
        if($slider.AccessibilityObject.Value -ne '125%'){throw 'Accessible zoom does not report the crop value.'}
        $slider.GetType().GetMethod('OnKeyDown',$flags).Invoke($slider,@([Windows.Forms.KeyEventArgs]::new([Windows.Forms.Keys]::End)))
        if($slider.AccessibilityObject.Value -ne '300%'){throw 'Zoom End key did not set maximum.'}
        $slider.GetType().GetMethod('OnKeyDown',$flags).Invoke($slider,@([Windows.Forms.KeyEventArgs]::new([Windows.Forms.Keys]::Home)))
        if($slider.AccessibilityObject.Value -ne '100%'){throw 'Zoom Home key did not reset.'}
        $box.SelectedIndex=0
        if($type.GetMethod('Load',$flags).Invoke($null,@($sample)).Scene -ne 37){throw 'Preview selection unexpectedly modified the saved artwork.'}
    } finally {$sheet.Dispose();$font.Dispose()}
    'PASS 37 named bundled scenes, retained labels, dark and sized layout, keyboard zoom, and local image-folder filtering.'
    $exact=Join-Path $sample 'bundled-copy.jpg'
    Add-Type -AssemblyName System.IO.Compression
    $resource=$assembly.GetManifestResourceStream('menu-art.zip')
    $archive=[IO.Compression.ZipArchive]::new($resource,[IO.Compression.ZipArchiveMode]::Read)
    try{
        $embedded=$archive.GetEntry('01.jpg').Open()
        try{$file=[IO.File]::Create($exact);try{$embedded.CopyTo($file)}finally{$file.Dispose()}}
        finally{$embedded.Dispose()}
    }finally{$archive.Dispose();$resource.Dispose()}
    $copy=Join-Path $sample 'second-name.jpg'
    [IO.File]::Copy($photo,$copy)
    $withTrailer=Join-Path $sample 'same-pixels-new-bytes.jpg'
    [IO.File]::Copy($photo,$withTrailer)
    [IO.File]::AppendAllText($withTrailer,'JPEG decoders ignore this trailing data.')
    if((Get-FileHash -LiteralPath $withTrailer).Hash -eq (Get-FileHash -LiteralPath $photo).Hash){throw 'Decoded-duplicate fixture bytes unexpectedly match.'}
    $import=$type.GetMethod('ImportPhotos',$flags)
    $result=$import.Invoke($null,@($sample,[string[]]@($exact,$photo,$copy,$withTrailer)))
    if($result.Added -ne 1 -or $result.Duplicate -ne 3 -or $result.Skipped){throw 'Aliases or an exact bundled copy were not deduplicated.'}
    [IO.File]::Delete($photo)
    [IO.File]::Delete($copy)
    [IO.File]::Delete($withTrailer)
    $managed=@(Get-ChildItem -LiteralPath $library -Filter '*.jpg')
    if($managed.Count -ne 1){throw 'Imported image was not retained as a single local library file.'}
    $font=[Drawing.Font]::new('Segoe UI',10)
    $sheet=$type.GetMethod('Editor',$flags).Invoke($null,@($sample,$font,[Drawing.Size]::new(1080,520)))
    try{
        $box=$sheet.Controls.Find('homeArtChoices',$true)[0]
        if(@($box.Items | Where-Object { $_.ToString() -eq 'sample' }).Count -ne 1){throw 'Managed image was not selectable on reopen.'}
        $box.SelectedIndex=0
        if($box.SelectedItem.ToString() -ne 'No artwork'){throw 'No artwork is not the first option.'}
        $type.GetMethod('Save',$flags).Invoke($null,@($sample,$blank))
        if($type.GetMethod('Load',$flags).Invoke($null,@($sample)).Scene -ne 0){throw 'No artwork reset did not persist.'}
    }finally{$sheet.Dispose();$font.Dispose()}
    'PASS blank first run, reset persistence, local library reuse after source removal, deduplication against bundled and local images.'
} finally {
    foreach($file in @($photo,$stored,(Join-Path $sample 'notes.txt'),(Join-Path $sample 'bundled-copy.jpg'),(Join-Path $sample 'second-name.jpg'),(Join-Path $sample 'same-pixels-new-bytes.jpg'))){if([IO.File]::Exists($file)){[IO.File]::Delete($file)}}
    if([IO.Directory]::Exists($library)){Get-ChildItem -LiteralPath $library -File | ForEach-Object {[IO.File]::Delete($_.FullName)}; [IO.Directory]::Delete($library)}
    if([IO.Directory]::Exists($profile)){[IO.Directory]::Delete($profile)}
    [IO.Directory]::Delete($sample)
}
