@echo off
cd /d "%~dp0"
chcp 65001 >nul
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /out:готовая.exe Notebook.cs Database.cs
if errorlevel 1 (
    pause
    exit /b 1
)

