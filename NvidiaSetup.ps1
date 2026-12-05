# Invoked with a validated game executable basename in $gameName.
$ErrorActionPreference = 'Stop'
try {
    if ($gameName -notmatch '^[\w .()-]+\.exe$') { throw 'Invalid game executable name.' }
    $base = [Environment]::GetFolderPath('ProgramFilesX86')
    $dir = Join-Path $base 'nvidiaProfileInspector'
    if (Test-Path -LiteralPath $dir) {
        if ((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected installation directory link.' }
    }
    [void][IO.Directory]::CreateDirectory($dir)
    $temp = [IO.Directory]::CreateDirectory((Join-Path $dir ([guid]::NewGuid().ToString('N')))).FullName
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $archive = Join-Path $temp 'inspector.zip'
        Invoke-WebRequest -UseBasicParsing 'https://github.com/Orbmu2k/nvidiaProfileInspector/releases/download/v3.0.2.1/nvidiaProfileInspector.zip' -OutFile $archive
        if ((Get-FileHash -LiteralPath $archive).Hash -ne '88DCF3514111E8DE630688467C03C36D8C2A8AD9EBC8073F27C069F82B75BB40') { throw 'Inspector checksum mismatch.' }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($archive)
        try {
            foreach ($name in 'nvidiaProfileInspector.exe','nvidiaProfileInspector.exe.config','Reference.xml','nvidiaProfileInspector.pdb') {
                $dst = Join-Path $dir $name
                $src = Join-Path $temp $name
                [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($name),$src)
                if (Test-Path -LiteralPath $dst) {
                    if (((Get-Item -LiteralPath $dst).Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Get-FileHash -LiteralPath $dst).Hash -ne (Get-FileHash -LiteralPath $src).Hash) { throw "Existing $name differs from the verified release." }
                } else { [IO.File]::Move($src,$dst) }
            }
        } finally { $zip.Dispose() }
        $nip = Join-Path $temp 'cnf.nip'
        $xml = '<ArrayOfProfile><Profile><ProfileName>cnf</ProfileName><Executeables><string>larp.exe</string><string>'+[Security.SecurityElement]::Escape($gameName)+'</string></Executeables><Settings><ProfileSetting><SettingID>'+([uint32]0x001ABC0F).ToString()+'</SettingID><SettingValue>2147483648</SettingValue><ValueType>Dword</ValueType></ProfileSetting></Settings></Profile></ArrayOfProfile>'
        [IO.File]::WriteAllText($nip,$xml,[Text.Encoding]::Unicode)
        $proc = Start-Process -FilePath (Join-Path $dir 'nvidiaProfileInspector.exe') -ArgumentList ('-silentImport -mergeImport "'+$nip+'"') -WorkingDirectory $dir -PassThru -Wait
        if ($proc.ExitCode -ne 0) { throw "Inspector returned $($proc.ExitCode)." }
    } finally {
        foreach ($item in [IO.Directory]::EnumerateFiles($temp)) { [IO.File]::Delete($item) }
        [IO.Directory]::Delete($temp)
    }
    exit 0
} catch { Add-Type -AssemblyName System.Windows.Forms; [void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'NVIDIA setup'); exit 1 }
