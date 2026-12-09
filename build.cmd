@echo off
setlocal
cd /d "%~dp0"
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not defined LARP_BUILD_OUTPUT set "LARP_BUILD_OUTPUT=dist"
if not exist "%LARP_BUILD_OUTPUT%" mkdir "%LARP_BUILD_OUTPUT%"
"%compiler%" %LARP_BUILD_FLAGS% /nologo /codepage:65001 /target:winexe /win32icon:assets\larp.ico /resource:assets\larp.ico,larp.ico /out:"%LARP_BUILD_OUTPUT%\LarpLauncher.exe" /resource:AmdOptions.tsv,AmdOptions.tsv /resource:PlayerLabels.tsv,PlayerLabels.tsv /resource:Picture.tsv,Picture.tsv /resource:Options.tsv,Options.tsv /resource:assets\Lato-Regular.ttf,Lato-Regular.ttf /resource:assets\Lato-LICENSE.txt,Lato-LICENSE.txt /resource:assets\Material-LICENSE.txt,Material-LICENSE.txt /resource:assets\larp-badge.png,larp-badge.png /resource:assets\check.png,check.png /resource:assets\play_arrow.png,play_arrow.png /resource:assets\settings.png,settings.png /resource:assets\storage.png,storage.png /resource:assets\update.png,update.png /resource:docs\source-build-tools.html,source-build-tools.html /resource:optional\nvidia\cnf.nip,cnf.nip /resource:optional\nvidia\README.md,nvidia-guide.txt /resource:saves\LICENSE,save-license.txt /resource:saves\CREDITS.md,save-credits.md /resource:assets\menu-art.zip,menu-art.zip /resource:DebugSaves.tsv,DebugSaves.tsv /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll LarpLauncher.cs Players.cs PlayerLabels.cs GamePointer.cs Menyoo.cs StoryMod.cs ArtworkPanel.cs IceAmd.cs GuidedSetup.cs Presets.cs Stats.cs LauncherStyle.cs LauncherWindow.cs Imports.cs Support.cs Sessions.cs Warmup.cs Storage.cs CrashReport.cs InputBindings.cs SaveImport.cs DebugCheckpoint.cs PictureSettings.cs
if errorlevel 1 exit /b %errorlevel%
exit /b %errorlevel%
