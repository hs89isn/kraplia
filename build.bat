@echo off
rem Builds Kraplia with the C# compiler that ships with Windows (.NET Framework 4.x).
rem Nothing else needs to be installed.
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
set WM=%WINDIR%\System32\WinMetadata
if not exist bin mkdir bin

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /utf8output ^
  /out:bin\Kraplia.exe /win32icon:assets\kraplia.ico ^
  /r:"%FW%\System.Runtime.dll" /r:"%WM%\Windows.Foundation.winmd" /r:"%WM%\Windows.Media.winmd" /r:"%WM%\Windows.Storage.winmd" /r:"%WM%\Windows.Devices.winmd" /r:"%WM%\Windows.Graphics.winmd" /r:"%WM%\Windows.Globalization.winmd" ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll ^
  /res:translator\index.html,tr.index.html /res:translator\app.js,tr.app.js /res:translator\worker.js,tr.worker.js /res:translator\models.json,tr.models.json ^
  src\*.cs

if errorlevel 1 (
  echo.
  echo Build FAILED.
  exit /b 1
)
echo.
echo Done: bin\Kraplia.exe
