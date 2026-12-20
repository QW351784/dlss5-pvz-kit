@echo off
chcp 65001 >nul
title 卸载 DLSSFG 6x 实验模块
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Uninstall-MultiFrame6x.ps1"
echo.
pause
