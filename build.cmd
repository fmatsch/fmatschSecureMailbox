@echo off
rem Baut fmatschSecureMailbox.exe mit dem in Windows enthaltenen C#-Compiler (.NET Framework 4.x)
setlocal
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

if not exist app.ico powershell -NoProfile -ExecutionPolicy Bypass -File make_icon.ps1

if not exist bin mkdir bin

"%CSC%" /nologo /target:winexe /optimize+ ^
  /out:bin\fmatschSecureMailbox.exe ^
  /win32icon:app.ico ^
  /win32manifest:app.manifest ^
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  src\*.cs

if errorlevel 1 (
  echo BUILD FEHLGESCHLAGEN.
  exit /b 1
)
echo Build erfolgreich: bin\fmatschSecureMailbox.exe
