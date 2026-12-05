@echo off
setlocal
cd /d "%~dp0"
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist dist mkdir dist
"%compiler%" /nologo /codepage:65001 /target:winexe /out:dist\LarpLauncher.exe /resource:Options.tsv,Options.tsv /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll LarpLauncher.cs Imports.cs Support.cs Sessions.cs
exit /b %errorlevel%
