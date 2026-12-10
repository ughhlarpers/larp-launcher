param([Parameter(Mandatory=$true)][string]$Launcher,[string]$DiscordIdFile=$env:LARP_DISCORD_ID_FILE)
$ErrorActionPreference='Stop'
$launcherPath=(Resolve-Path -LiteralPath $Launcher).Path
$folder=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('larp-integrated-test-'+[guid]::NewGuid().ToString('N')))
$testExe=Join-Path $folder.FullName 'IntegrationTests.exe'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /codepage:65001 "/out:$testExe" /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll (Join-Path $PSScriptRoot 'NativeIntegrationTests.cs') (Join-Path $PSScriptRoot 'ModRoutingTests.cs')
if($LASTEXITCODE -ne 0){throw 'Could not compile the integration test.'}
if([string]::IsNullOrWhiteSpace($DiscordIdFile)){ $DiscordIdFile=Join-Path (Split-Path $PSScriptRoot -Parent) 'discord-application-id.txt' }
$expected='none'
if(Test-Path -LiteralPath $DiscordIdFile -PathType Leaf){ $expected=(Get-Content -Raw -LiteralPath $DiscordIdFile).Trim() }
& $testExe $launcherPath $expected
if($LASTEXITCODE -ne 0){throw 'Native integration test failed.'}
