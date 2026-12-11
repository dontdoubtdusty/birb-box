@echo off
rem Times the game (BenchRun.cs: garden, rain, hologram, store) on a fresh build of this folder and compares it with
rem the last bench. A game window opens for about 20 seconds; leave it be and keep other heavy programs closed, or
rem the times say little. It never touches your save or settings. The last line says BENCH OK or BENCH SLOWER.
rem Every run is kept in bin\Release\net10.0\Reports\bench\ (report, frame-time CSV, compare.txt).
rem   Bench.bat              every scene
rem   Bench.bat garden,rain  only these scenes

cd /d "%~dp0"
set "BENCH=%~dp0bin\Release\net10.0\Reports\bench"

dotnet build -c Release --nologo -v q
if errorlevel 1 (
    echo.
    echo Build failed. See the errors above.
    pause
    exit /b 1
)

if exist "%BENCH%\last.txt" del /q "%BENCH%\last.txt"
set "SCENES="
if not "%~1"=="" set "SCENES=--scenes %~1"
pushd "bin\Release\net10.0"
start "" /wait BirbCube.exe --run bench --seed 1 %SCENES%
popd

rem The game's own report: any scene that failed, then its verdict.
if not exist "%BENCH%\last.txt" (
    echo The game wrote no report. Did it crash? See crash.txt in bin\Release\net10.0.
    pause
    exit /b 1
)
findstr /b "FAIL" "%BENCH%\last.txt"
for /f "usebackq delims=" %%L in ("%BENCH%\last.txt") do set "VERDICT=%%L"
echo %VERDICT%
echo.

node "..\claude\tools\bench-compare.js" "%BENCH%"
pause
