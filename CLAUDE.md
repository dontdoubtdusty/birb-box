# CLAUDE.md

The shared rules in `D:\My Documents\rpret\GitHub\CLAUDE.md` also apply; this file wins where they disagree. Everything below stands on its own for sessions that have only this repo.

## Project
Birb Cube: a cozy hologram-style 3D bird simulation for Windows 10/11 x64. C# / .NET 10, Raylib-cs (rendering), Dear ImGui via rlImGui-cs (panels), NAudio (radio). No test suite or linter. The repo is still named birb-box. I commit and push with GitHub Desktop; you never commit.

## Commands
- Run: `dotnet run`. Build: `dotnet build`. It is a `WinExe` (assembly `BirbCube`), so there is no console; crashes go to `crash.txt` next to the exe plus a message box (`Program.cs`).
- `Build Birb Cube.bat`: quick local play copy with shortcuts (needs the .NET runtime to play). Standing permission: run it after every change.
- `Make Release Zip.bat`: self-contained release zip; takes its name from the version.
- Tool runs (Raykit `Harness`, format in `../claude/kit/tools/README.md`): `BirbCube.exe --run smoke --seed 1` runs a fresh world for 5 sim minutes in about 3 s and writes `Reports\smoke\last.txt` beside the exe, ending in `SMOKE PASS` or `SMOKE FAIL` (exit code 0/1). Same seed and same species, same report apart from line 2. Run it after gameplay changes. `--run shots --seed 1 [--scenes room,night]` saves the check pictures (`CheckShots.cs`: room, garden, bird, hologram, night, rain, designer) into `--out`; `Check Shots.bat` builds, runs them into `screenshots\check\new\` and compares them with `approved\` (`../claude/tools/shot-diff.js`, opens `compare.html` if any changed). `--run wiki-shots --out <folder>` is the wiki's pictures. `--run record --seed 1 [--seconds 30]` lets a person play a throwaway world and saves every frame's input to `Reports\record\last-input.txt`; `--run replay [--in <file>]` plays it back and ends in `REPLAY PASS` when the world ends exactly as it did. Game code reads input and frame time through Raykit `Input`, never Raylib (`claude/code-rules.md`).
- Version: the single `Version` constant in `GameEngine.cs` (`"Birb Cube <n> Alpha"`). It also shows on the pedestal bezel and in the zip name.
- Compile check: `dotnet build`. Headless screenshots: `tools/ShotDriver` (separate program, excluded from the game build, `tools/ShotDriver/README.md`) needs a Linux workspace with xvfb; WSL isn't installed on this PC, so it can't run here. Do not write a new full-game driver. Exception: part and recipe previews (`PartKit`, recipes) CAN be rendered on this PC with `tools/BirbCheck` (small raylib program, hidden window; compiles only `PartKit.cs`, `BirbShape.cs`, `MotionStyle.cs`, `Enums.cs`, `BirbRecipe.cs`, `ShapeMesh.cs`, `LatheMesh.cs`, `StarterBirbs.cs` plus stubs; `dotnet run -- slots markings fly recipes one starter` from that folder (`starter` draws a built-in birb with the Blender parts from `resources/parts/`; those parts come from `tools/blender/make_finch_parts.py`, run with `blender -b`) writes PNG sheets to its gitignored `out/`; `BIRB_KEY` and `BIRB_ZOOM` for the `one` sheet). If PartKit starts needing another file, add it to its csproj and stubs.
- Smoke test after every change: `claude/qa-plan.md` section 3.
- Real screenshots on this PC: `tools/make-wiki-images.ps1` runs the game with `--wiki-shots` (`WikiShots.cs`: fixed scenes in a throwaway world, never saved) and writes `resources/wiki-images/*.jpg`. A new picture means a new scene there. The game window shows while it runs.

## Wiki (kept up to date)
- `resources/wiki.txt` is the player's wiki (F1 or Esc > Wiki opens `Birb Cube Wiki.html`; `Build Birb Cube.bat` writes it and copies it to `../dddsite/birbcube/index.html`). **Whenever a feature changes something a player can see or do, update its page in the same change**, or add a page and link it from a related one. Plain words; numbers only where the game shows them (rule at the top of the file). Give new pages an infobox, categories and See also like the others. The bat reports broken links and missing pictures. Rerun `tools/make-wiki-images.ps1` when the game's look changes.
- The wiki code is shared: `Raykit.Wiki` in `../raykit` (ProjectReference, sibling folder; it also brings Raylib-cs, ImGui.NET and rlImgui-cs). `Wiki.cs` here holds only the Birb parts (colors, `{{traits}}`). Format changes and new wiki features go in Raykit; the kit for new wikis is `../claude/kit/wiki/`.

## Architecture
Flat project: all `.cs` files in the repo root, no namespaces. `resources/**` is copied to the output automatically. `claude/file-map.md` has one entry per file and a "Where to find things" tuning index; use it before searching.
- `GameEngine` (singleton) owns every system and runs the frame in phases (`UpdateSystems`). `World` / `Entity`: adds and removes are queued until `FlushChanges()`; ground is Y=0, X/Z run -HalfSize to +HalfSize. `Update(dt)` simulates only; drawing is separate.
- Tunable sim numbers go in `SimTuning` (Tab tools panel, persisted in the settings file).
- Rendering (`HologramRenderer`, header explains the four passes): world into an off-screen texture via `HoloCamera` + `hologram.fs`; room with `room.fs`; `post.fs` glow/scanlines; then `Hands`. The pool shape is written twice, in `Pool.DistanceAt` and `waterDistance` in `hologram.fs`; change both together.
- Ground things go through `Rock.PushOut` and `Pool.PushOut`. Anything per species reads the `Species` entry and must work for any number of species. Weather is read from `Weather.Instance`, never pushed. More patterns, including seeded gameplay randomness and the save rules: `claude/code-rules.md`; read the ones your change touches.
- Persistence: `SaveGame` writes `birbcube-save.json`; each class has `ToSave`/`FromSave`; `Settings` is a separate file. Bump `FormatVersion` on breaking layout changes. `Assets.ProjectFolder` (`Helpers.cs`) finds the project folder when developing; the `Radio/` folder is gitignored.

## Before editing
- Never edit code or docs without my OK.
- For non-trivial changes, ask only questions that change what you will build.
- For trivial fixes (a typo, a value I named), one confirmation is enough.
- When you must ask me something, use clickable multiple choice, max 4 options per round, recommended option first and labeled "(Recommended)".
- If the answer is obvious or easy to change later, decide and tell me what you chose.
- If a task touches "Open decisions" or an [Undecided] item in claude/vision.md, or is not covered by it, ask instead of guessing.
- Before suggesting a feature or design change, check `claude/decisions.md`; never re-propose a rejected idea unless its "revisit if" has happened.

## Scope
- Change only what was asked. Do not fix unrelated things in passing; list them instead.
- Ideas I didn't ask for go on the board's `ideas` column, not into the code.
- If something outside your change breaks, stop and tell me; it may be guarding a decision you don't know about.

## Proof, not "done"
- Find the cause before changing anything; do not patch the first plausible one. If a bug does not reproduce, say so instead of guessing.
- Visible changes: check them in the real game with `--run shots` and show before and after: `../claude/tools/before-after.ps1 -Repo . -Build 'dotnet build -c Release --nologo -v q' -Exe bin\Release\net10.0\BirbCube.exe -RunArgs '--run shots --seed 1 --out "{out}"' -Link raykit` (PowerShell) builds HEAD and the working tree and lists only the changed pictures (`screenshots\check\new\compare.html`; look at them). If no scene shows the change, add one to `CheckShots.cs`. Say "checked with --run shots <scenes>"; only if that was impossible, say "not seen in game" plainly.
- Performance claims come with numbers before and after (`slowframes.txt`, the Tab panel's draw ms), worst frames included.
- Every summary says what ran (build, BirbCheck, shots, smoke test) and what you could not check.

## Style
- No emojis anywhere: messages, code, comments, docs, UI text, placeholders.
- If something needs an icon, use inline SVG.
- Challenge my ideas. Do not sugarcoat problems. Tell me when a plan is bad.

## Building
- I know C# well. I burn out building piece by piece, so you do the building. Build features all the way through; do not hand me pieces to write.
- Comment in plain language: one comment per method or block saying what it does, not how. Keep file header comments (for example `HologramRenderer.cs`, `Pool.cs`) accurate.
- Keep state and logic separate from rendering.
- If you cannot run or compile the code, re-read your changes for errors before handing them over.

## After each change
- Summarize in a few lines: what changed, why, and which files you touched.
- If you used a language, library or framework pattern I may not have seen, name it and explain it in one or two sentences, once. Comparisons to C# are welcome.

## Bookkeeping
- At session start, read: `claude/session-log.md` (short by design), the file map's "Where to find things" index (`claude/file-map.md`, last section) plus only the sections your task touches, `claude/vision.md` "Core pass" and "Open decisions" plus the sections your task touches, `claude/lessons.md` sections your task touches, then the task board (`claude/board.md`). The code wins if they disagree; flag the mismatch.
- I commit with GitHub Desktop. Never commit, push, stage or `git stash` here unless I ask.
- Versions follow `claude/versioning.md` (`major.minor.patch`): a finished feature bumps minor (5.44.0 -> 5.45.0), a small tweak bumps patch (5.44.0 -> 5.44.1), major only when I say. The constant still reads `5.44`; at the next bump write it in the new form (`5.45.0` for a feature, `5.44.1` for a tweak). `Make Release Zip.bat` reads three-part numbers fine.
- `README.md` follows `claude/readme-format.md` (user-facing only, Drowse format); convert an old README the next time you work here.

## Wrap up
When I say "wrap up", do all of these:
1. Update claude/file-map.md if files changed.
2. Add a dated row to claude/session-log.md (one or two lines: what was done, what is next), add 1 to the session counter, update its Open reminders, and move rows past the last 15 to `claude/archive/session-log-archive.md`.
3. Propose claude/vision.md updates if a change made it wrong or finished a backlog item. Add new decisions and rejections to `claude/decisions.md` and any fix that took more than one round to `claude/lessons.md`.
4. Bump the version per `claude/versioning.md` if it was not bumped already (minor for a finished feature, patch for tweaks).
5. Optionally suggest 1-2 small "try it yourself" tasks. Never block on them.
6. Give me a short summary.

## Instructions
When I write "Instructions:", read `claude/instructions-for-claude.md` first and act on it together with the rest of my message.

## Review and reuse
- Before writing a helper, search for an existing one (`Helpers.cs`, `claude/file-map.md`, grep). In every change summary, say "reused X" or "no existing equivalent, added Y".
- Keep changes small enough to read as one diff in a few minutes. If a change will be bigger, say so and propose a split first.
- After each feature, say in one line which files a reader should open to check it.

## File health
- At wrap up, flag any file that grew past about 800 lines or any class that now has a second job, and note stale line counts in `claude/file-map.md`.
- Every 5 features (or when I ask), do a duplication and dead-code pass. Report only; I decide what to merge. Cleanup goes in its own change, never mixed into a feature.

## Decisions
- `claude/decisions.md` records why, not only what: the choice made, what was rejected, and what would make us revisit it. `claude/vision.md` describes the game as decided and points there.
