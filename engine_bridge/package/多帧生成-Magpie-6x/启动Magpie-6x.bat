@echo off
chcp 65001 >nul
set "MAGPIE6X=%LOCALAPPDATA%\DLSS5PvZKit\MagpieExperimental6x"
if not exist "%MAGPIE6X%\Magpie.exe" (
  echo 还没安装 DLSSFG 6x 模块，请先双击“安装DLSSFG-6x补丁.bat”。
  pause
  exit /b 1
)
start "" /D "%MAGPIE6X%" "%MAGPIE6X%\Magpie.exe"
