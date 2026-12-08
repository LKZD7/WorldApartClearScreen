@echo off
setlocal EnableExtensions
set "SCRIPT_DIR=%~dp0"
title World Apart Clear Screen - Install

set "PLUGIN_NAME=WorldApartClearScreen"
set "DLL_NAME=WorldApartClearScreen.dll"
set "CFG_NAME=com.worldapart.clearscreen.cfg"
set "DEFAULT_GAME=D:\Program Files (x86)\Steam\steamapps\common\A1"

set "GAME_DIR="
set "SRC_DLL="
set "SRC_CFG="
set "ASSUME_YES=0"

:parse_args
if "%~1"=="" goto args_done
if /i "%~1"=="/y" (
    set "ASSUME_YES=1"
    shift
    goto parse_args
)
if not defined GAME_DIR set "GAME_DIR=%~1"
shift
goto parse_args

:args_done
if not defined GAME_DIR if exist "%SCRIPT_DIR%WorldApart.exe" set "GAME_DIR=%SCRIPT_DIR%"
if not defined GAME_DIR if exist "%SCRIPT_DIR%..\..\..\WorldApart.exe" set "GAME_DIR=%SCRIPT_DIR%..\..\.."
if not defined GAME_DIR if exist "%DEFAULT_GAME%\WorldApart.exe" set "GAME_DIR=%DEFAULT_GAME%"

if not defined GAME_DIR goto :ask_game
goto :normalize_game

:ask_game
echo.
echo Game folder was not found automatically.
echo Drag the game folder (the A1 folder containing WorldApart.exe) onto this .bat,
echo or type the full path below and press Enter.
echo Example: D:\Program Files (x86)\Steam\steamapps\common\A1
echo.
set /p "GAME_DIR=Game folder: "
if not defined GAME_DIR goto :fail

:normalize_game
set "GAME_DIR=%GAME_DIR:"=%"
if "%GAME_DIR:~-1%"=="\" set "GAME_DIR=%GAME_DIR:~0,-1%"

if not exist "%GAME_DIR%\WorldApart.exe" goto :bad_game
if not exist "%GAME_DIR%\BepInEx\plugins" goto :bad_game

echo.
echo Game folder: %GAME_DIR%
echo.

> "%GAME_DIR%\BepInEx\plugins\.wa_write_test" echo ok 2>nul
if errorlevel 1 goto :no_permission
del "%GAME_DIR%\BepInEx\plugins\.wa_write_test" >nul 2>&1

if exist "%SCRIPT_DIR%%DLL_NAME%" set "SRC_DLL=%SCRIPT_DIR%%DLL_NAME%"
if not defined SRC_DLL if exist "%SCRIPT_DIR%%PLUGIN_NAME%\%DLL_NAME%" set "SRC_DLL=%SCRIPT_DIR%%PLUGIN_NAME%\%DLL_NAME%"
if not defined SRC_DLL if exist "%SCRIPT_DIR%dist\package\%PLUGIN_NAME%\%DLL_NAME%" set "SRC_DLL=%SCRIPT_DIR%dist\package\%PLUGIN_NAME%\%DLL_NAME%"
if not defined SRC_DLL goto :no_source

if exist "%SCRIPT_DIR%%CFG_NAME%" set "SRC_CFG=%SCRIPT_DIR%%CFG_NAME%"
if not defined SRC_CFG if exist "%SCRIPT_DIR%%PLUGIN_NAME%\%CFG_NAME%" set "SRC_CFG=%SCRIPT_DIR%%PLUGIN_NAME%\%CFG_NAME%"

set "PLUGIN_DIR=%GAME_DIR%\BepInEx\plugins\%PLUGIN_NAME%"
set "CFG_DEST=%GAME_DIR%\BepInEx\config\%CFG_NAME%"
for /f "delims=" %%I in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set "STAMP=%%I"
if not defined STAMP set "STAMP=backup"
set "BACKUP_DIR=%GAME_DIR%\BepInEx\plugins\%PLUGIN_NAME%_backup\%STAMP%"

if not exist "%PLUGIN_DIR%" mkdir "%PLUGIN_DIR%"
if errorlevel 1 goto :copy_failed

if not exist "%PLUGIN_DIR%\%DLL_NAME%" goto :no_old_dll
mkdir "%BACKUP_DIR%" >nul 2>&1
copy /y "%PLUGIN_DIR%\%DLL_NAME%" "%BACKUP_DIR%\%DLL_NAME%" >nul 2>&1
:no_old_dll

if not exist "%CFG_DEST%" goto :no_old_cfg
mkdir "%BACKUP_DIR%" >nul 2>&1
copy /y "%CFG_DEST%" "%BACKUP_DIR%\%CFG_NAME%" >nul 2>&1
:no_old_cfg

copy /y "%SRC_DLL%" "%PLUGIN_DIR%\%DLL_NAME%" >nul
if errorlevel 1 goto :copy_failed

if not defined SRC_CFG goto :skip_cfg
if exist "%CFG_DEST%" goto :skip_cfg
copy /y "%SRC_CFG%" "%CFG_DEST%" >nul
:skip_cfg

if not exist "%PLUGIN_DIR%\%DLL_NAME%" goto :copy_failed

echo [OK] Installed:
echo      %PLUGIN_DIR%\%DLL_NAME%
if not exist "%CFG_DEST%" goto :no_cfg_echo
echo [OK] Config:
echo      %CFG_DEST%
:no_cfg_echo
if not exist "%BACKUP_DIR%" goto :no_backup_echo
echo [OK] Previous version backed up to:
echo      %BACKUP_DIR%
:no_backup_echo
echo.
echo Restart the game to apply. Default hotkey: Ctrl+H. Button is at bottom-left.
echo.
if "%ASSUME_YES%"=="1" exit /b 0
pause
exit /b 0

:bad_game
echo.
echo [ERROR] Not a World Apart game folder:
echo         %GAME_DIR%
echo         Expected WorldApart.exe and BepInEx\plugins.
echo.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1

:no_permission
echo.
echo [ERROR] No write permission.
echo         Right-click this .bat and choose "Run as administrator".
echo.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1

:no_source
echo.
echo [ERROR] WorldApartClearScreen.dll was not found.
echo         Keep this .bat in the same folder as the DLL,
echo         or use the full folder structure from the release zip.
echo.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1

:copy_failed
echo.
echo [ERROR] Copy failed. The file may be in use by the game, or access was denied.
echo         Close the game completely and run as administrator.
echo.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1

:fail
echo.
echo [ERROR] No game folder provided.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1
