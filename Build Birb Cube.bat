@echo off
rem Makes a fast (Release) copy of Birb Cube in the "Birb Cube" folder next to this project,
rem then puts "Birb Cube" shortcuts on the Desktop and in the Start menu.
rem Run it again after changing the code. Close the game first, or the old copy can't be replaced.

cd /d "%~dp0"
set "GAME=%~dp0..\Birb Cube"
set "OLDGAME=%~dp0..\Birb Box"

dotnet publish -c Release -r win-x64 --self-contained false -o "%GAME%"
if errorlevel 1 (
    echo.
    echo Build failed. See the errors above.
    pause
    exit /b 1
)

rem The wiki as a web page next to the game, made from resources\wiki.txt (F1 in the game writes the same page).
start "" /wait "%GAME%\BirbCube.exe" --wiki-html "%GAME%\Birb Cube Wiki.html"
if exist "%GAME%\wiki-problems.txt" (
    echo.
    echo The wiki has problems:
    type "%GAME%\wiki-problems.txt"
)

rem Wording that reads as AI-written in the wiki, changelog, README and game text (warns only, never stops the build).
if exist "%~dp0..\claude\tools\wording-check.js" (
    echo.
    node "%~dp0..\claude\tools\wording-check.js" "%~dp0."
)

rem The same page on the website (dddsite, served at dontdoubtdusty.com/birbcube/); commit dddsite to put it live.
if exist "%~dp0..\dddsite\" if exist "%GAME%\Birb Cube Wiki.html" (
    if not exist "%~dp0..\dddsite\birbcube\" mkdir "%~dp0..\dddsite\birbcube"
    copy /y "%GAME%\Birb Cube Wiki.html" "%~dp0..\dddsite\birbcube\index.html" >nul
)

rem From when the game was called Birb Box: bring the radio's music over once (saves start fresh).
if exist "%OLDGAME%\Radio" if not exist "%GAME%\Radio" (
    echo Copying the radio's music from the old "Birb Box" folder...
    xcopy "%OLDGAME%\Radio" "%GAME%\Radio\" /E /I /Q /Y >nul
)

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$game = (Resolve-Path '%GAME%').Path;" ^
  "$exe = Join-Path $game 'BirbCube.exe';" ^
  "$shell = New-Object -ComObject WScript.Shell;" ^
  "foreach ($folder in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) {" ^
  "  Remove-Item -LiteralPath (Join-Path $folder 'Birb Box.lnk') -ErrorAction SilentlyContinue;" ^
  "  $link = $shell.CreateShortcut((Join-Path $folder 'Birb Cube.lnk'));" ^
  "  $link.TargetPath = $exe; $link.WorkingDirectory = $game; $link.IconLocation = $exe + ',0'; $link.Save() }"

rem Claude's file map (claude\file-map.md): fresh line counts, and NEW, GONE or CHECK marks for Claude to sort out.
if exist "%~dp0..\claude\tools\file-map.js" node "%~dp0..\claude\tools\file-map.js" "%~dp0."

echo.
echo Done. Start Birb Cube from the Desktop or the Start menu.
pause
