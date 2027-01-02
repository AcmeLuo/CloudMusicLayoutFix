@echo off
chcp 65001 >nul
powershell -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
if errorlevel 1 (
    echo BUILD FAILED
    pause
    exit /b 1
)
exit /b 0
