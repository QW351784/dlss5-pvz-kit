@echo off
chcp 65001 >nul
title DLSSFG 6x 实验模块安装
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-MultiFrame6x.ps1"
echo.
pause
