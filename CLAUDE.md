# CLAUDE.md

The shared rules in `D:\My Documents\rpret\GitHub\CLAUDE.md` also apply; this file wins where they disagree. Everything below stands on its own for sessions that have only this repo.

## Project
Birb Cube: a cozy hologram-style 3D bird simulation for Windows 10/11 x64. C# / .NET 10, Raylib-cs (rendering), Dear ImGui via rlImGui-cs (panels), NAudio (radio). No test suite or linter. The repo is still named birb-box. I commit and push with GitHub Desktop; you never commit.

## Commands
- Run: `dotnet run`. Build: `dotnet build`. It is a `WinExe` (assembly `BirbCube`), so there is no console; crashes go to `crash.txt` next to the exe plus a message box (`Program.cs`).
- `Build Birb Cube.bat`: quick local play copy with shortcuts (needs the .NET runtime to play). Standing permission: run it after every change.
- `Make Release Zip.bat`: self-contained release zip; takes its name from the version.
- Tool runs (Birb Engine `Harness`, format in `../claude/kit/tools/README.md`): `BirbCube.exe --run smoke --seed 1` runs a fresh world for 5 sim minutes in about 3 s and writes `Reports\smoke\last.txt` beside the exe, ending in `SMOKE PASS` or `SMOKE FAIL` (exit code 0/1). Same seed and same species, same report apart from line 2. Run it after gameplay changes. `--run shots --seed 1 [--scenes room,night]` saves the check pictures (`CheckShots.cs`: room, garden, bird, hologram, night, rain, designer, store, and more; `store` opens price tags and the ledger by clicking, so store changes are checked there) into `--out`; `Check Shots.bat` builds, runs them into `screenshots\check\new\` and compares them with `approved\` (`../claude/tools/shot-diff.js`, opens `compare.html` if any changed). `--run bench --seed 1 [--scenes garden,store]` plays garden (full of birds), rain, hologram and store with vsync off and writes frame times (`BenchRun.cs`; `Reports\bench\` beside the exe: report plus a CSV per run); `Bench.bat` builds, runs it and compares with the last run of the same scenes (`../claude/tools/bench-compare.js`, `BENCH OK` / `BENCH SLOWER`); use it for performance claims, with other heavy programs closed. `--run playtest --seed 1 [--minutes 60]` lets a bot (`PlaytestBot.cs`, Birb Engine `Bot`) play a throwaway world for that much sim time in a few seconds through the game's own methods (pour, top up feeders, pick up feathers, shop, set feeders down, follow birds, open the Designer); rules are checked after every step and the report (`Reports\playtest\`) lists milestones, walls, resources and actions, ending in `PLAYTEST PASS` or `PLAYTEST FAIL`. `Playtest.bat` builds, runs it and compares with the last run (`../claude/tools/playtest-compare.js`, `PLAYTEST OK` / `PLAYTEST WORSE`); run it after changes to feeding, feathers, the store or arrivals. `--run chaos [--minutes 5] [--plant]` mashes random keys, clicks, drags and typing through Birb Engine `Input` (`ChaosRun.cs`, Birb Engine `Chaos`; the same rules as the bot, from `GameRules.cs`) and saves each new error or rule break to `Reports\chaos\found\` as an input recording; `--run replay --in <find>` plays one back and fails with REPRODUCED while the bug is there. The report's Time spent section says what chaos reached. `Chaos.bat` (new seed each run; `Chaos.bat replay` plays every find of the newest run; `Chaos.bat plant` adds a crash on K to prove finds replay). Record, replay and chaos run in a sandbox folder (`Assets.UseSandbox`), so nothing they click reaches the player's save, settings or Designer files. `--run crowd --seed 1` measures how long birds stand inside each other (at one pile, at a tray, in a full garden) and that they still get their meals (`CrowdRun.cs`, about 8 s, `CROWD PASS`); run it after changes to how birds move, land, perch or eat. `--run load-check --seed 1 [--save <file>]` locks, breaks and mangles saves in the sandbox and checks no garden is lost (`LoadCheck.cs`; also gives autosave times); run it after any change to saving or loading. `--run colors` writes the text and background pairs (`ColorsRun.cs`, Birb Engine `ColorPairs`) to `Reports\colors\colors.txt`; `Contrast.bat` runs it and the kit's `contrast-check.js` (`CONTRAST OK` / `CONTRAST LOW (n)`); the shots scenes `colorblind` (each kind seen and aided) and `text-size` (150%: panels, card, tools, Designer, Esc menu pages, Settings at 1280x720) are the pictures. The side columns, bucket, HUD and map are drawn in Birb Engine `UiSpace` (scaled by the text size as far as the window fits; read the mouse there with `UiSpace.Mouse`); the Esc menu and ImGui windows scale through `TextSize.Px` and `TextSize.PlaceNextWindow`; labels on room objects do not scale. `--run wiki-shots --out <folder>` is the wiki's pictures. `--run film --seed 1 --out <folder>` films the planned clips (`FilmRun.cs`), each as an .mp4 with a small copy. `--run record --seed 1 [--seconds 30]` lets a person play a throwaway world and saves every frame's input to `Reports\record\last-input.txt`; `--run replay [--in <file>]` plays it back and ends in `REPLAY PASS` when the world ends exactly as it did. Game code reads input and frame time through Birb Engine `Input`, never Raylib (`claude/code-rules.md`).
- Version: the single `Version` constant in `GameEngine.cs` (`"Birb Cube <n> Alpha"`). It also shows on the pedestal bezel and in the zip name.
- Compile check: `dotnet build`. Headless screenshots: `tools/ShotDriver` (separate program, excluded from the game build, `tools/ShotDriver/README.md`) needs a Linux workspace with xvfb; WSL isn't installed on this PC, so it can't run here. Do not write a new full-game driver. Exception: part and recipe previews (`PartKit`, recipes) CAN be rendered on this PC with `tools/BirbCheck` (small raylib program, hidden window; compiles only `PartKit.cs`, `BirbShape.cs`, `MotionStyle.cs`, `Enums.cs`, `BirbRecipe.cs`, `ShapeMesh.cs`, `LatheMesh.cs`, `StarterBirbs.cs`, the storybook files plus stubs; `dotnet run -- slots markings fly recipes one starter` from that folder (`starter` draws a built-in birb with the Blender parts from `resources/parts/`; those parts come from `tools/blender/make_finch_parts.py`, run with `blender -b`) writes PNG sheets to its gitignored `out/`; `BIRB_KEY` and `BIRB_ZOOM` for the `one` sheet). `dotnet run -- sculpt` draws the storybook birds the same way with the game's own drawing and shaders (overview; set `BIRB_SCULPT` to a look's name for large close-ups, and follow `claude/making-a-bird.md` when making or changing a bird; the overview sheet is Birb Engine's `ModelSheet`; the .glb writer and the general model checks are in `../claude/kit/models/`); after changing their models also run `py tools/blender/check_birds.py` (`MODELS OK` / `MODELS BAD (n)`). If PartKit starts needing another file, add it to its csproj and stubs.
- Smoke test after every change: `claude/qa-plan.md` section 3.
- Real screenshots on this PC: `tools/make-wiki-images.ps1` runs the game with `--wiki-shots` (`WikiShots.cs`: fixed scenes in a throwaway world, never saved) and writes `resources/wiki-images/*.jpg`. A new picture means a new scene there. The game window shows while it runs.

## Wiki (kept up to date)
- `resources/wiki.txt` is the player's wiki (F1 or Esc > Wiki opens `Birb Cube Wiki.html`; `Build Birb Cube.bat` writes it and copies it to `../dddsite/birbcube/index.html`). **Whenever a feature changes something a player can see or do, update its page in the same change**, or add a page and link it from a related one. Plain words; numbers only where the game shows them (rule at the top of the file). Give new pages an infobox, categories and See also like the others. The bat reports broken links and missing pictures, then runs the kit's `wording-check.js` (wording that reads as AI-written; warns only, `WORDING OK` / `WORDING WARN (n)`). Rerun `tools/make-wiki-images.ps1` when the game's look changes.
- The wiki code is shared: `BirbEngine.Wiki` in `../birb-engine` (ProjectReference, sibling folder; it also brings Raylib-cs, ImGui.NET and rlImgui-cs). `Wiki.cs` here holds only the Birb parts (colors, `{{traits}}`). Format changes and new wiki features go in Birb Engine; the kit for new wikis is `../claude/kit/wiki/`.

## Architecture
Flat project: all `.cs` files in the repo root, no namespaces. `resources/**` is copied to the output automatically. `claude/file-map.md` has one entry per file and a "Where to find things" tuning index; use it before searching.
- `GameEngine` (singleton) owns every system and runs the frame in phases (`UpdateSystems`). `World` / `Entity`: adds and removes are queued until `FlushChanges()`; ground is Y=0, X/Z run -HalfSize to +HalfSize. `Update(dt)` simulates only; drawing is separate.
- Tunable sim numbers go in `SimTuning` (Tab tools panel, persisted in the settings file).
- Rendering (`HologramRenderer`, header explains the five passes): world into an off-screen texture via `HoloCamera` + `hologram.fs`; room with `room.fs`; `post.fs` glow/scanlines; then `Hands`. The pool shape is written twice, in `Pool.DistanceAt` and `waterDistance` in `hologram.fs`; change both together.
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

## Focus
(Copy of the root `CLAUDE.md` section "Focus", whole; change the root first.)
- Scope creep, every project (red flag RF21 in `../claude/kit/game/design-extras.md`): before starting a new feature or system while the current phase or core is unfinished, say so in one line and ask whether it waits. Bugs and what I asked for in this phase don't count.
- Push back before building, not after: if a plan looks bad, too big, or against a pillar or a decision, say so when it comes up.
- Burnout: at most once per session, name in one line a sign you see in the logs or this session: several projects in one day, sessions not wrapped up (log rows written afterwards), open reminders piling up (more than about 10), a new project or big plan started while others wait on my checks. Say what you see, not how I should feel, then carry on with what I asked.

## Proof, not "done"
- Find the cause before changing anything; do not patch the first plausible one. If a bug does not reproduce, say so instead of guessing.
- Visible changes: check them in the real game with `--run shots` and show before and after: `../claude/tools/before-after.ps1 -Repo . -Build 'dotnet build -c Release --nologo -v q' -Exe bin\Release\net10.0\BirbCube.exe -RunArgs '--run shots --seed 1 --out "{out}"' -Link birb-engine` (PowerShell) builds HEAD and the working tree and lists only the changed pictures (`screenshots\check\new\compare.html`; look at them). If no scene shows the change, add one to `CheckShots.cs`. Say "checked with --run shots <scenes>"; only if that was impossible, say "not seen in game" plainly.
- Performance claims come with numbers before and after (`Bench.bat`, or `bench-compare.js <new.csv> <old.csv>` for two builds; `slowframes.txt` and the Tab panel's draw ms for what the bench scenes do not cover), worst frames included.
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
- Checks the owner marked in the game (F4, Birb Engine `Checklist`): read `../Birb Cube/checks.json` at session start if it exists. For each mark: tick that box on the board it names (delete a card whose boxes are all ticked); a Fail or a note stays on the card as the owner's words, dated, and is told to the owner. Then remove the handled marks from the file. The game writes it beside the save, so also look beside `birbcube-save.json` in other places it ran.
- I commit with GitHub Desktop. Never commit, push, stage or `git stash` here unless I ask.
- Versions follow `claude/versioning.md` (`major.minor.patch`): a finished feature bumps minor (5.44.0 -> 5.45.0), a small tweak bumps patch (5.44.0 -> 5.44.1), major only when I say. The constant still reads `5.44`; at the next bump write it in the new form (`5.45.0` for a feature, `5.44.1` for a tweak). `Make Release Zip.bat` reads three-part numbers fine.
- `README.md` follows `claude/readme-format.md` (user-facing only, Drowse format); convert an old README the next time you work here.

## Wrap up
When I say "wrap up", do all of these. `node ../claude/tools/wrap-up.js . --did "..." --next "..." --bump minor|patch|none` does the mechanical part of steps 1, 2 and 4 (file map counts and marks, the log row, counter and archive, the version) and prints what is left.
1. Update claude/file-map.md if files changed: sort the NEW rows into their sections, fix the rows marked CHECK and remove the mark, remove GONE rows.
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
