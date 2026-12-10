param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Launcher).Path)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$type=$assembly.GetType('HomeArtwork',$true)
$choice=$assembly.GetType('ArtworkChoice',$true)
$sample=[IO.Path]::Combine([IO.Path]::GetTempPath(),'larp-art-test-'+[Guid]::NewGuid().ToString('N'))
$photo=[IO.Path]::Combine($sample,'sample.jpg')
$profile=[IO.Path]::Combine($sample,'profile')
$stored=[IO.Path]::Combine($profile,'home-art.json')
[void][IO.Directory]::CreateDirectory($sample)
try {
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
} finally {
    foreach($file in @($photo,$stored)){if([IO.File]::Exists($file)){[IO.File]::Delete($file)}}
    if([IO.Directory]::Exists($profile)){[IO.Directory]::Delete($profile)}
    [IO.Directory]::Delete($sample)
}
