@echo off
rem Lets the playtest bot (PlaytestBot.cs) play a fresh build of this folder for an hour of game time, then compares
rem its report with the last one. A game window opens for about 10 seconds; leave it be. It never touches your save
rem or settings. The game's own verdict is PLAYTEST PASS or PLAYTEST FAIL (a rule broke or an error was logged);
rem the last line says PLAYTEST OK or PLAYTEST WORSE (milestones later, longer walls, new failures or errors).
rem Every run is kept in bin\Release\net10.0\Reports\playtest\ (report, compare.txt).
rem   Playtest.bat        60 game minutes
rem   Playtest.bat 180    this many game minutes

cd /d "%~dp0"
set "PLAYTEST=%~dp0bin\Release\net10.0\Reports\playtest"

dotnet build -c Release --nologo -v q
if errorlevel 1 (
    echo.
    echo Build failed. See the errors above.
    pause
    exit /b 1
)

if exist "%PLAYTEST%\last.txt" del /q "%PLAYTEST%\last.txt"
set "MINUTES="
if not "%~1"=="" set "MINUTES=--minutes %~1"
pushd "bin\Release\net10.0"
start "" /wait BirbCube.exe --run playtest --seed 1 %MINUTES%
popd

rem The game's own report: any failed check, then its verdict.
if not exist "%PLAYTEST%\last.txt" (
    echo The game wrote no report. Did it crash? See crash.txt in bin\Release\net10.0.
    pause
    exit /b 1
)
findstr /b "FAIL" "%PLAYTEST%\last.txt"
for /f "usebackq delims=" %%L in ("%PLAYTEST%\last.txt") do set "VERDICT=%%L"
echo %VERDICT%
echo.

node "..\claude\tools\playtest-compare.js" "%PLAYTEST%"
pause
