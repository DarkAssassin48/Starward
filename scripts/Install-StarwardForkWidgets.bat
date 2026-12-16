@echo off
setlocal EnableExtensions DisableDelayedExpansion

set "STARWARD_WIDGET_REG=%~dp0Register-StarwardForkWidgets.ps1"
set "STARWARD_WIDGET_PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "STARWARD_WIDGET_PS=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"

if not exist "%STARWARD_WIDGET_REG%" goto wrong_folder
if not exist "%~dp0version.ini" goto wrong_folder
if not exist "%STARWARD_WIDGET_PS%" goto no_powershell
if /i "%~1"=="--check" goto check

echo Installing the Starward Fork widget for Windows 11.
echo Windows will ask for administrator permission.
echo Only the certificate that signed this widget package will be trusted, if needed.

"%STARWARD_WIDGET_PS%" -NoLogo -NoProfile -Command ^
    "$ErrorActionPreference = 'Stop';" ^
    "try { if ([Environment]::OSVersion.Version.Build -lt 22000) { throw 'Windows 11 is required for the Starward Fork widgets.' };" ^
    "$quote = [char]34; $scriptPath = $env:STARWARD_WIDGET_REG;" ^
    "$arguments = '-NoLogo -NoProfile -NoExit -File ' + $quote + $scriptPath + $quote + ' -TrustCertificate';" ^
    "Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -Verb RunAs -ArgumentList $arguments }" ^
    "catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }"
if errorlevel 1 goto failed
exit /b 0

:check
"%STARWARD_WIDGET_PS%" -NoLogo -NoProfile -File "%STARWARD_WIDGET_REG%" -TrustCertificate -WhatIf
exit /b %ERRORLEVEL%

:wrong_folder
echo Put this BAT next to Starward.exe, version.ini and Register-StarwardForkWidgets.ps1 in the extracted Starward Fork folder.
goto failed

:no_powershell
echo Windows PowerShell is not available on this computer.
goto failed

:failed
if /i not "%~1"=="--check" pause
exit /b 1
