@echo off
setlocal
cd /d "%~dp0"
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not defined LARP_BUILD_OUTPUT set "LARP_BUILD_OUTPUT=dist"
if not exist "%LARP_BUILD_OUTPUT%" mkdir "%LARP_BUILD_OUTPUT%"
if not defined LARP_DISCORD_ID_FILE set "LARP_DISCORD_ID_FILE=%~dp0discord-application-id.txt"
set "discordResource="
if exist "%LARP_DISCORD_ID_FILE%" set discordResource="/resource:%LARP_DISCORD_ID_FILE%,discord-application-id.txt"
"%compiler%" %LARP_BUILD_FLAGS% /nologo /codepage:65001 /target:winexe /win32icon:assets\larp.ico /resource:assets\larp.ico,larp.ico /out:"%LARP_BUILD_OUTPUT%\LarpLauncher.exe" %discordResource% /resource:TestedBuilds.tsv,TestedBuilds.tsv /resource:RuntimeTrials.tsv,RuntimeTrials.tsv /resource:RuntimeFiles.gz,RuntimeFiles.gz /resource:RuntimeLibraries.tsv,RuntimeLibraries.tsv /resource:SourceCatalog.tsv,SourceCatalog.tsv /resource:AmdOptions.tsv,AmdOptions.tsv /resource:PlayerLabels.tsv,PlayerLabels.tsv /resource:Picture.tsv,Picture.tsv /resource:Options.tsv,Options.tsv /resource:assets\Material-LICENSE.txt,Material-LICENSE.txt /resource:assets\larp-badge.png,larp-badge.png /resource:assets\check.png,check.png /resource:assets\play_arrow.png,play_arrow.png /resource:assets\settings.png,settings.png /resource:assets\storage.png,storage.png /resource:assets\update.png,update.png /resource:docs\source-build-tools.html,source-build-tools.html /resource:optional\nvidia\cnf.nip,cnf.nip /resource:optional\nvidia\README.md,nvidia-guide.txt /resource:saves\LICENSE,save-license.txt /resource:saves\CREDITS.md,save-credits.md /resource:assets\menu-art.zip,menu-art.zip /resource:DebugSaves.tsv,DebugSaves.tsv /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll RuntimeLayout.cs NativeHome.cs QuickTour.cs NativeSettings.cs HomeArtwork.cs LocalModPackage.cs NativeCatalog.cs RuntimeFeed.cs RuntimeFeedUi.cs LeonidaRuntime.cs HardwareProfile.cs NativeSocial.cs LarpLauncher.cs RuntimeSource.cs Players.cs PlayerLabels.cs GamePointer.cs Menyoo.cs StoryMod.cs ArtworkPanel.cs IceAmd.cs GuidedSetup.cs DriverSetup.cs NvidiaInspector.cs Presets.cs Stats.cs LauncherStyle.cs LauncherWindow.cs Imports.cs Support.cs Sessions.cs Warmup.cs Storage.cs CrashReport.cs InputBindings.cs SaveImport.cs DebugCheckpoint.cs PictureSettings.cs
if errorlevel 1 exit /b %errorlevel%
exit /b %errorlevel%
