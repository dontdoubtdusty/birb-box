@echo off
rem Checks that the game's text can be read against what it sits on (ColorsRun.cs writes the pairs, the kit's
rem contrast-check.js checks them against WCAG: 4.5:1 for normal text, 3:1 for large). A game window opens for a
rem moment; it never touches your save or settings. The last line says CONTRAST OK or CONTRAST LOW (n), and the low
rem pairs are listed above it. Everything is kept in bin\Release\net10.0\Reports\colors\ (colors.txt, contrast.txt).
rem The colorblind and text-size pictures are in Check Shots.bat (scenes colorblind and text-size).

cd /d "%~dp0"
set "COLORS=%~dp0bin\Release\net10.0\Reports\colors"

dotnet build -c Release --nologo -v q
if errorlevel 1 (
    echo.
    echo Build failed. See the errors above.
    pause
    exit /b 1
)

if exist "%COLORS%\colors.txt" del /q "%COLORS%\colors.txt"
pushd "bin\Release\net10.0"
start "" /wait BirbCube.exe --run colors --seed 1
popd

if not exist "%COLORS%\colors.txt" (
    echo The game wrote no colors list. Did it crash? See crash.txt in bin\Release\net10.0.
    pause
    exit /b 1
)

node "..\claude\tools\contrast-check.js" "%COLORS%\colors.txt"
pause
