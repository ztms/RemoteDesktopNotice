@echo off
chcp 65001 >nul
setlocal

set "OUTPUT_EXE=リモートデスクトップ接続中.exe"
set "ICON_FILE=assets\App.ico"
set "BANNER_FILE=assets\Banner.png"
set "MANIFEST_FILE=app.manifest"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo 64-bit C# compiler was not found:
    echo %CSC%
    echo.
    echo On a 32-bit Windows installation, try:
    echo %WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
    pause
    exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:anycpu ^
 /reference:System.dll ^
 /reference:System.Drawing.dll ^
 /reference:System.Windows.Forms.dll ^
 /win32icon:"%~dp0%ICON_FILE%" ^
 /win32manifest:"%~dp0%MANIFEST_FILE%" ^
 /resource:"%~dp0%BANNER_FILE%",Banner ^
 /out:"%~dp0%OUTPUT_EXE%" ^
 "%~dp0src\*.cs"

if errorlevel 1 (
    echo.
    echo Build failed.
    pause
    exit /b 1
)

echo.
echo Build succeeded: %OUTPUT_EXE%
echo.
echo Run %OUTPUT_EXE% to test.
pause
