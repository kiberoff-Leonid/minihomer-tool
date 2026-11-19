@echo off
setlocal EnableExtensions
chcp 65001 >nul
cd /d "%~dp0"

set "REL="
for /f "tokens=3" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" /v Release 2^>nul ^| findstr /i "Release"') do set "REL=%%A"
set "RELNUM=0"
if defined REL set /a RELNUM=%REL% >nul 2>&1

if %RELNUM% GEQ 528040 goto setup

set "NETEXE="
if exist "Prereq\NDP48-x86-x64-AllOS-ENU.exe" set "NETEXE=Prereq\NDP48-x86-x64-AllOS-ENU.exe"
if not defined NETEXE if exist "NDP48-x86-x64-AllOS-ENU.exe" set "NETEXE=NDP48-x86-x64-AllOS-ENU.exe"

if not defined NETEXE (
  echo.
  echo [Ошибка] Не найден установщик .NET 4.8 ^(NDP48-x86-x64-AllOS-ENU.exe^).
  echo Распакуйте дистрибутив целиком, а не только Setup.exe.
  pause
  exit /b 1
)

echo.
echo Устанавливаю .NET Framework 4.8. Это может занять несколько минут...
echo.
"%NETEXE%" /q /norestart
set "CODE=%ERRORLEVEL%"
if "%CODE%"=="3010" goto reboot
if not "%CODE%"=="0" (
  echo.
  echo Установка .NET завершилась с кодом %CODE%.
  pause
  exit /b %CODE%
)

:setup
start /wait "" "miniHomer-Tool-1.0.1-Single-Setup.exe"
exit /b 0

:reboot
echo.
echo .NET 4.8 установлен, но нужна перезагрузка.
echo Перезагрузите компьютер и снова запустите установку.
pause
exit /b 3010
