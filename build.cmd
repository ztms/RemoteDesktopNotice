@echo off
chcp 65001 >nul
setlocal

set "OUTPUT_EXE=リモートデスクトップ接続中.exe"
set "BANNER_FILE=assets\Banner.png"
set "ICON_FILE=assets\Application.ico"
set "BUILD_TIMESTAMP_FILE=%TEMP%\RemoteDesktopNoticeBuildInfo_%RANDOM%_%RANDOM%.txt"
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

if not exist "%~dp0%BANNER_FILE%" (
    echo Banner image was not found:
    echo %~dp0%BANNER_FILE%
    pause
    exit /b 1
)

if not exist "%~dp0%ICON_FILE%" (
    echo Application icon was not found:
    echo %~dp0%ICON_FILE%
    pause
    exit /b 1
)

if exist "%BUILD_TIMESTAMP_FILE%" (
    echo Temporary build timestamp file already exists:
    echo %BUILD_TIMESTAMP_FILE%
    pause
    exit /b 1
)

powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference = 'Stop'; $stamp = [System.DateTime]::UtcNow.ToString('yyyy-MM-dd HH:mm:ss', [System.Globalization.CultureInfo]::InvariantCulture); [System.IO.File]::WriteAllText($env:BUILD_TIMESTAMP_FILE, $stamp, [System.Text.Encoding]::ASCII)"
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
 /resource:"%~dp0%BANNER_FILE%",RemoteDesktopNotice.BannerImage ^
 /resource:"%BUILD_TIMESTAMP_FILE%",RemoteDesktopNotice.BuildTimestamp ^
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
