# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project
Birb Cube: a cozy hologram-style 3D bird simulation for Windows 10/11 x64. C# / .NET 10, Raylib-cs (rendering), Dear ImGui via rlImGui-cs (panels), NAudio (radio). No test suite or linter. The repo is still named birb-box. I commit and push with GitHub Desktop; you never commit.

## Commands
- Run: `dotnet run`. Build: `dotnet build`. It is a `WinExe` (assembly `BirbCube`), so there is no console; crashes go to `crash.txt` next to the exe plus a message box (`Program.cs`).
- `Build Birb Cube.bat`: quick local play copy with shortcuts (needs the .NET runtime to play).
- `Make Release Zip.bat`: self-contained release zip; takes its name from the version.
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
- Ground things go through `Rock.PushOut` and `Pool.PushOut`. Anything per species reads the `Species` entry and must work for any number of species. Weather is read from `Weather.Instance`, never pushed. More patterns: `claude/next-session-plan.md` section 2.
- Persistence: `SaveGame` writes `birbcube-save.json`; each class has `ToSave`/`FromSave`; `Settings` is a separate file. Bump `FormatVersion` on breaking layout changes. `Assets.ProjectFolder` (`Helpers.cs`) finds the project folder when developing; the `Radio/` folder is gitignored.

## Before editing
- Never edit code or docs without my OK.
- For non-trivial changes, ask only questions that change what you will build.
- For trivial fixes (a typo, a value I named), one confirmation is enough.
- When you must ask me something, use clickable multiple choice, max 4 options per round, recommended option first and labeled "(Recommended)".
- If the answer is obvious or easy to change later, decide and tell me what you chose.
- If a task touches "Open decisions" or an [Undecided] item in claude/vision.md, or is not covered by it, ask instead of guessing.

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
- At session start, read claude/file-map.md, claude/session-log.md and claude/vision.md before searching the code, then the Jello board (`claude/board/`, local JSON files; the log says how to read it). The code wins if they disagree; flag the mismatch.
- Versions follow `claude/versioning.md` (`major.minor.patch`): a finished feature bumps minor (5.44.0 -> 5.45.0), a small tweak bumps patch (5.44.0 -> 5.44.1), major only when I say. The constant still reads `5.44`; at the next bump write it in the new form (`5.45.0` for a feature, `5.44.1` for a tweak). `Make Release Zip.bat` reads three-part numbers fine.
- `README.md` follows `claude/readme-format.md` (user-facing only, Drowse format); convert an old README the next time you work here.

## Wrap up
When I say "wrap up", do all of these:
1. Update claude/file-map.md if files changed.
2. Add a dated entry to claude/session-log.md (what was done, what is next) and add 1 to the session counter.
3. Propose claude/vision.md updates if a change made it wrong or finished a backlog item.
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
- `claude/vision.md` and the session log record why, not only what: the choice made, what was rejected, and what would make us revisit it.
