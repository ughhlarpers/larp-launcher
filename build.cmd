@echo off
setlocal
cd /d "%~dp0"
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist dist mkdir dist
"%compiler%" /nologo /codepage:65001 /target:winexe /out:dist\LarpLauncher.exe /resource:AmdOptions.tsv,AmdOptions.tsv /resource:Picture.tsv,Picture.tsv /resource:Options.tsv,Options.tsv /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll LarpLauncher.cs Menyoo.cs IceAmd.cs GuidedSetup.cs Presets.cs Stats.cs LauncherStyle.cs LauncherWindow.cs Imports.cs Support.cs Sessions.cs Warmup.cs Storage.cs CrashReport.cs InputBindings.cs SaveImport.cs PictureSettings.cs
if errorlevel 1 exit /b %errorlevel%
xcopy /Y /I /Q "assets" "dist\assets" >nul
exit /b %errorlevel%
