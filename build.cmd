@echo off
chcp 65001 >nul
setlocal

set "OUTPUT_EXE=リモートデスクトップ接続中.exe"
set "BANNER=assets\Banner.png"
set "ICON_FILE=assets\App.ico"
set "MANIFEST_FILE=app.manifest"
set "BUILD_TIMESTAMP_FILE="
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

if not exist "%~dp0%BANNER%" (
    echo Banner image was not found:
    echo %~dp0%BANNER%
    pause
    exit /b 1
)

if not exist "%~dp0%ICON_FILE%" (
    echo Application icon was not found:
    echo %~dp0%ICON_FILE%
    pause
    exit /b 1
)

if not exist "%~dp0%MANIFEST_FILE%" (
    echo Application manifest was not found:
    echo %~dp0%MANIFEST_FILE%
    pause
    exit /b 1
)

for /f "usebackq delims=" %%I in (`powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference = 'Stop'; $stampFile = [System.IO.Path]::GetTempFileName(); $stamp = [System.DateTime]::UtcNow.ToString('yyyy-MM-dd HH:mm:ss', [System.Globalization.CultureInfo]::InvariantCulture); [System.IO.File]::WriteAllText($stampFile, $stamp, [System.Text.Encoding]::ASCII); [System.Console]::Out.Write($stampFile)"`) do set "BUILD_TIMESTAMP_FILE=%%I"
if errorlevel 1 (
    echo Failed to create build timestamp.
    if exist "%BUILD_TIMESTAMP_FILE%" del /q "%BUILD_TIMESTAMP_FILE%" >nul 2>&1
    pause
    exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:anycpu ^
 /reference:System.dll ^
 /reference:System.Drawing.dll ^
 /reference:System.Windows.Forms.dll ^
 /win32icon:"%~dp0%ICON_FILE%" ^
 /win32manifest:"%~dp0%MANIFEST_FILE%" ^
 /resource:"%~dp0%BANNER%",Banner ^
 /resource:"%BUILD_TIMESTAMP_FILE%",BuildTimestamp ^
 /out:"%~dp0%OUTPUT_EXE%" ^
 "%~dp0src\*.cs"

if errorlevel 1 (
    echo.
    echo Build failed.
    del /q "%BUILD_TIMESTAMP_FILE%" >nul 2>&1
    pause
    exit /b 1
)

del /q "%BUILD_TIMESTAMP_FILE%" >nul 2>&1

echo.
echo Build succeeded: %OUTPUT_EXE%
echo.
echo Run %OUTPUT_EXE% to test.
pause
