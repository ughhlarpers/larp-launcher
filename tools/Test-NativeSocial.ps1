$ErrorActionPreference = 'Stop'
$source = Split-Path $PSScriptRoot -Parent
$out = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('larp-social-test-' + [guid]::NewGuid().ToString('N')))
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testExe = Join-Path $out.FullName 'SocialTests.exe'
& $compiler /nologo /codepage:65001 /target:exe "/out:$testExe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Management.dll (Join-Path $source 'NativeSocial.cs') (Join-Path $PSScriptRoot 'NativeSocialTests.cs')
if ($LASTEXITCODE -ne 0) { throw "Could not compile social tests." }
& $testExe
if ($LASTEXITCODE -ne 0) { throw "Social tests failed." }
