@echo off
chcp 65001 >nul
setlocal
if "%~1"=="" (
  echo 请把融合版 4.2 的文件夹或 PlantsVsZombiesRH.exe 拖到本 bat 上。
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-FusionEngineBridge.ps1" -GameDir "%~1" -Uninstall
pause
