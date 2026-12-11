@echo off
rem Chaos mode (ChaosRun.cs): random keys, clicks, drags and typing hammer a fresh build of this folder for a few
rem game minutes, with a new seed each time. A game window opens for about a minute; leave it be. It never touches
rem your save, settings or Designer files (everything goes to a sandbox folder). The last line says CHAOS PASS, or
rem CHAOS FAIL when an error was thrown or a rule broke; each new problem is saved as a recording you can replay.
rem Every run is kept in bin\Release\net10.0\Reports\chaos\ (reports; recordings of problems in found\).
rem   Chaos.bat              5 game minutes, a new seed
rem   Chaos.bat 20           this many game minutes
rem   Chaos.bat plant        5 game minutes with a planted crash on the K key (to check that finds replay)
rem   Chaos.bat replay       plays every recording the newest run saved in found\ and says whether each problem
rem                          happens again

cd /d "%~dp0"
set "CHAOS=%~dp0bin\Release\net10.0\Reports\chaos"
set "REPLAY=%~dp0bin\Release\net10.0\Reports\replay"

dotnet build -c Release --nologo -v q
if errorlevel 1 (
    echo.
    echo Build failed. See the errors above.
    pause
    exit /b 1
)

if /i "%~1"=="replay" goto replay

set "EXTRA="
if /i "%~1"=="plant" set "EXTRA=--plant"
if not "%~1"=="" if /i not "%~1"=="plant" set "EXTRA=--minutes %~1"
if exist "%CHAOS%\last.txt" del /q "%CHAOS%\last.txt"
pushd "bin\Release\net10.0"
start "" /wait BirbCube.exe --run chaos %EXTRA%
popd

if not exist "%CHAOS%\last.txt" (
    echo The game wrote no report. Did it crash? See crash.txt in bin\Release\net10.0.
    pause
    exit /b 1
)
rem The seed (the first line, printed by findstr since it holds | characters), any failed check, the finds, the verdict.
findstr /b /c:"Birb Cube" "%CHAOS%\last.txt"
findstr /b "FAIL" "%CHAOS%\last.txt"
findstr /c:": error at frame" /c:": rule at frame" "%CHAOS%\last.txt"
for /f "usebackq delims=" %%L in ("%CHAOS%\last.txt") do set "VERDICT=%%L"
echo.
if /i "%VERDICT%"=="CHAOS FAIL" echo To play this run's finds back: Chaos.bat replay
echo %VERDICT%
pause
exit /b 0

rem Finds the newest chaos run (find names start with its date, time and seed: 2026-12-11_171358_seed335479982_1.txt)
rem and plays every find of that run back, one after another.
:replay
set "NEWEST="
for /f "delims=" %%F in ('dir /b /o-n "%CHAOS%\found\*.txt" 2^>nul') do (
    set "NEWEST=%%F"
    goto gotnewest
)
:gotnewest
if "%NEWEST%"=="" (
    echo No recordings in %CHAOS%\found\ yet. Run Chaos.bat first.
    pause
    exit /b 1
)
for /f "tokens=1-3 delims=_" %%a in ("%NEWEST%") do set "RUN=%%a_%%b_%%c"
for %%F in ("%CHAOS%\found\%RUN%_*.txt") do call :replayone "%%~nxF"
pause
exit /b 0

rem Plays one find back and prints its checks and verdict.
:replayone
echo.
echo Replaying %~1
if exist "%REPLAY%\last.txt" del /q "%REPLAY%\last.txt"
pushd "bin\Release\net10.0"
start "" /wait BirbCube.exe --run replay --in "%CHAOS%\found\%~1"
popd
if not exist "%REPLAY%\last.txt" (
    echo The game wrote no report. Did it crash? See crash.txt in bin\Release\net10.0.
    exit /b 1
)
findstr /b "PASS FAIL" "%REPLAY%\last.txt"
findstr /c:"REPRODUCED" "%REPLAY%\last.txt" >nul && echo REPRODUCED: the problem happened again at the same frame.
for /f "usebackq delims=" %%L in ("%REPLAY%\last.txt") do set "VERDICT=%%L"
echo %VERDICT%
exit /b 0
