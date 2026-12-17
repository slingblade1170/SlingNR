@echo off
setlocal
cd /d "%~dp0"
set "DOTNET_BUNDLE_EXTRACT_BASE_DIR=%~dp0SlingData\Runtime"
if not exist "%DOTNET_BUNDLE_EXTRACT_BASE_DIR%" mkdir "%DOTNET_BUNDLE_EXTRACT_BASE_DIR%"
if not exist "%DOTNET_BUNDLE_EXTRACT_BASE_DIR%" (
 echo Extract this ZIP to a folder you can write to.
 pause
 exit /b 1
)
start "" "%~dp0SlingNR.exe"

