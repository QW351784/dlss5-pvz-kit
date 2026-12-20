@echo off
chcp 65001 >nul
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-MultiFrame.ps1"
if errorlevel 1 (
  echo.
  echo [失败] 多帧生成安装未完成，请看上面的提示。
)
echo.
pause