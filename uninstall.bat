@echo off
title Grapple Mod Uninstaller
echo ===================================
echo   GRAPPLE MOD UNINSTALLER
echo ===================================
echo.

set GAME=C:\Program Files (x86)\Steam\steamapps\common\Grapple
set MANAGED=%GAME%\Grapple_Data\Managed
set DATA=%GAME%\Grapple_Data

if not exist "%MANAGED%\Assembly-CSharp.dll.bak" (
    echo ERROR: No backup found. Cannot restore.
    pause
    exit /b 1
)

echo Restoring original game files...
copy /Y "%MANAGED%\Assembly-CSharp.dll.bak" "%MANAGED%\Assembly-CSharp.dll"
del /F "%MANAGED%\GrappleArena.dll" 2>nul

echo Removing from manifest...
python -c "import json; p=r'%DATA%\ScriptingAssemblies.json'; d=json.load(open(p)); exec(\"if 'GrappleArena.dll' in d['names']: i=d['names'].index('GrappleArena.dll'); d['names'].pop(i); d['types'].pop(i); open(p,'w').write(json.dumps(d))\"); print('Done')"

echo.
echo ===================================
echo   UNINSTALL COMPLETE
echo   Game restored to vanilla
echo ===================================
pause
