@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe

if not exist "%CSC%" (
    echo ERROR: C# compiler not found at %CSC%
    exit /b 1
)

set ICON=%~dp0logo\lamball.ico
set ICON_ARG=
if exist "%ICON%" (
    set ICON_ARG=/win32icon:"%ICON%"
)

echo Compiling PalServerLauncher.exe...
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ %ICON_ARG% ^
    /out:"%~dp0PalServerLauncher.exe" ^
    /r:System.dll ^
    /r:System.Drawing.dll ^
    /r:System.Windows.Forms.dll ^
    "%~dp0src\Program.cs" ^
    "%~dp0src\ServerConfig.cs" ^
    "%~dp0src\ServerController.cs" ^
    "%~dp0src\SettingsSchema.cs" ^
    "%~dp0src\SettingsForm.cs" ^
    "%~dp0src\MainForm.cs"

if errorlevel 1 (
    echo Build FAILED.
    exit /b 1
)

echo Build SUCCEEDED: %~dp0PalServerLauncher.exe
