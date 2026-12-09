@echo off
setlocal EnableExtensions
set "SCRIPT_DIR=%~dp0"
title World Apart Clear Screen - Uninstall

set "PLUGIN_NAME=WorldApartClearScreen"
set "DLL_NAME=WorldApartClearScreen.dll"
set "CFG_NAME=com.worldapart.clearscreen.cfg"
set "DEFAULT_GAME=D:\Program Files (x86)\Steam\steamapps\common\A1"

set "GAME_DIR="
set "ASSUME_YES=0"
set "DELETE_CONFIG=0"

:parse_args
if "%~1"=="" goto args_done
if /i "%~1"=="/y" (
    set "ASSUME_YES=1"
    shift
    goto parse_args
)
if /i "%~1"=="/delconfig" (
    set "DELETE_CONFIG=1"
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
echo.
set /p "GAME_DIR=Game folder: "
if not defined GAME_DIR goto :fail

:normalize_game
set "GAME_DIR=%GAME_DIR:"=%"
if "%GAME_DIR:~-1%"=="\" set "GAME_DIR=%GAME_DIR:~0,-1%"

if not exist "%GAME_DIR%\WorldApart.exe" goto :bad_game
if not exist "%GAME_DIR%\BepInEx\plugins" goto :bad_game

set "PLUGIN_DIR=%GAME_DIR%\BepInEx\plugins\%PLUGIN_NAME%"
set "CFG_DEST=%GAME_DIR%\BepInEx\config\%CFG_NAME%"

if exist "%PLUGIN_DIR%" goto :have_plugin
echo.
echo [INFO] Plugin folder was not found:
echo        %PLUGIN_DIR%
echo.
if "%DELETE_CONFIG%"=="1" goto :delete_config_only
echo [INFO] Nothing to remove.
echo.
if "%ASSUME_YES%"=="1" exit /b 0
pause
exit /b 0

:delete_config_only
if not exist "%CFG_DEST%" goto :no_plugin_done
for /f "delims=" %%I in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set "STAMP=%%I"
if not defined STAMP set "STAMP=backup"
copy /y "%CFG_DEST%" "%CFG_DEST%.bak_%STAMP%" >nul 2>&1
del /f /q "%CFG_DEST%" >nul 2>&1
echo [OK] Plugin was already gone. Config file deleted.
echo      Backup: %CFG_DEST%.bak_%STAMP%
:no_plugin_done
echo.
if "%ASSUME_YES%"=="1" exit /b 0
pause
exit /b 0

:have_plugin
if "%ASSUME_YES%"=="1" goto :do_uninstall

echo.
echo About to uninstall:
echo   %PLUGIN_DIR%
echo.
echo Only this plugin will be removed. BepInEx core and other mods are untouched.
echo.
set "CONFIRM="
set /p "CONFIRM=Continue? [y/N]: "
if /i not "%CONFIRM%"=="y" goto :cancel

set "DELCFG="
set /p "DELCFG=Delete config file too? [y/N]: "
if /i "%DELCFG%"=="y" set "DELETE_CONFIG=1"

:do_uninstall
for /f "delims=" %%I in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set "STAMP=%%I"
if not defined STAMP set "STAMP=backup"

if not exist "%CFG_DEST%" goto :no_cfg_backup
copy /y "%CFG_DEST%" "%CFG_DEST%.bak_%STAMP%" >nul 2>&1
echo [OK] Config backed up: %CFG_DEST%.bak_%STAMP%
:no_cfg_backup

rmdir /s /q "%PLUGIN_DIR%" >nul 2>&1
if exist "%PLUGIN_DIR%" goto :remove_failed

if "%DELETE_CONFIG%"=="1" goto :delete_config
echo [OK] Config file kept.
goto :done

:delete_config
if not exist "%CFG_DEST%" goto :done
del /f /q "%CFG_DEST%" >nul 2>&1
echo [OK] Config file deleted.

:done
echo.
echo [OK] Uninstalled. Restart the game to apply.
echo.
if "%ASSUME_YES%"=="1" exit /b 0
pause
exit /b 0

:bad_game
echo.
echo [ERROR] Not a World Apart game folder:
echo         %GAME_DIR%
echo.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1

:remove_failed
echo.
echo [ERROR] Remove failed. Close the game and run as administrator.
echo.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1

:cancel
echo.
echo Cancelled. Nothing was changed.
echo.
if "%ASSUME_YES%"=="1" exit /b 0
pause
exit /b 0

:fail
echo.
echo [ERROR] No game folder provided.
if "%ASSUME_YES%"=="1" exit /b 1
pause
exit /b 1
