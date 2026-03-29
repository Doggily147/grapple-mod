@echo off
title Grapple Mod Installer
echo ===================================
echo   GRAPPLE MOD PACK INSTALLER
echo ===================================
echo.

set GAME=C:\Program Files (x86)\Steam\steamapps\common\Grapple
set MANAGED=%GAME%\Grapple_Data\Managed
set DATA=%GAME%\Grapple_Data

:: Check game exists
if not exist "%GAME%\Grapple.exe" (
    echo ERROR: Grapple not found at %GAME%
    echo Make sure Grapple is installed via Steam
    pause
    exit /b 1
)

echo [1/4] Backing up original files...
if not exist "%MANAGED%\Assembly-CSharp.dll.bak" (
    copy "%MANAGED%\Assembly-CSharp.dll" "%MANAGED%\Assembly-CSharp.dll.bak"
    echo   Backup created
) else (
    echo   Backup already exists
)

echo [2/4] Installing mod DLL...
copy /Y "%~dp0GrappleArena.dll" "%MANAGED%\GrappleArena.dll"
echo   GrappleArena.dll installed

echo [3/4] Adding to assembly manifest...
python "%~dp0patch_game.py"
if errorlevel 1 (
    echo ERROR: Patching failed. Make sure Python is installed.
    pause
    exit /b 1
)

echo [4/4] Registering assembly...
python -c "import json; p=r'%DATA%\ScriptingAssemblies.json'; d=json.load(open(p)); exec(\"if 'GrappleArena.dll' not in d['names']: d['names'].append('GrappleArena.dll'); d['types'].append(16); open(p,'w').write(json.dumps(d))\"); print('  Registered')"

echo.
echo ===================================
echo   INSTALLATION COMPLETE!
echo   Launch Grapple from Steam
echo   Press F2 in-game for mod menu
echo   City button on main menu
echo ===================================
pause
