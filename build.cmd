@echo off
setlocal
cd /d "%~dp0"
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist dist mkdir dist
"%compiler%" /nologo /codepage:65001 /target:winexe /out:dist\LarpLauncher.exe /resource:Picture.tsv,Picture.tsv /resource:Options.tsv,Options.tsv /resource:NvidiaSetup.ps1,NvidiaSetup.ps1 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll LarpLauncher.cs Imports.cs Support.cs Sessions.cs Warmup.cs Storage.cs Nvidia.cs CrashReport.cs InputBindings.cs SaveImport.cs PictureSettings.cs BuildTools.cs
if errorlevel 1 exit /b %errorlevel%
"%compiler%" /nologo /codepage:65001 /target:winexe /out:dist\LarpSessionMonitor.exe /r:System.Windows.Forms.dll /r:System.Management.dll /r:System.Web.Extensions.dll MonitorEntry.cs Warmup.cs Sessions.cs
exit /b %errorlevel%
