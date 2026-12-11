@echo off
rem Takes the check pictures (CheckShots.cs: room, garden, bird, hologram, night, rain, designer) from a fresh build
rem of this folder and compares them with the ones you approved last. A game window opens for under a minute; leave
rem it be. It never touches your save or settings. If any picture changed, compare.html opens with the changed ones
rem side by side, and you can approve them as the new look. The pictures stay out of git (screenshots\check\).
rem   Check Shots.bat              every scene
rem   Check Shots.bat night,rain   only these scenes

cd /d "%~dp0"
set "CHECK=%~dp0screenshots\check"

dotnet build -c Release --nologo -v q
if errorlevel 1 (
    echo.
    echo Build failed. See the errors above.
    pause
    exit /b 1
)

if exist "%CHECK%\new" rmdir /s /q "%CHECK%\new"
set "SCENES="
if not "%~1"=="" set "SCENES=--scenes %~1"
pushd "bin\Release\net10.0"
start "" /wait BirbCube.exe --run shots --seed 1 --out "%CHECK%\new" %SCENES%
popd

rem The game's own report: any scene that failed, then its verdict.
if not exist "%CHECK%\new\last.txt" (
    echo The game wrote no report. Did it crash? See crash.txt in bin\Release\net10.0.
    pause
    exit /b 1
)
findstr /b "FAIL" "%CHECK%\new\last.txt"
for /f "usebackq delims=" %%L in ("%CHECK%\new\last.txt") do set "VERDICT=%%L"
echo %VERDICT%
echo.

node "..\claude\tools\shot-diff.js" "%CHECK%\new" "%CHECK%\approved"
if errorlevel 2 (
    pause
    exit /b 2
)
if errorlevel 1 (
    start "" "%CHECK%\new\compare.html"
    echo.
    choice /m "Approve these pictures as the new look"
    if not errorlevel 2 node "..\claude\tools\shot-diff.js" "%CHECK%\new" "%CHECK%\approved" --approve >nul && echo Approved.
)
pause
