@echo off
chcp 65001 >nul
setlocal
set "MP=%LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental\Magpie.exe"
if not exist "%MP%" (
  echo 还没安装多帧生成：请先双击 安装多帧生成-DLSS5-MFG.bat
  echo.
  pause
  exit /b 1
)
start "" "%MP%"
exit /b 0