# Tools plan: playtest tools and production tools (2026-12-10)

Goal: tools that run from a .bat and write a short report ending in a verdict line, so the owner reads one line and
Claude reads a report only when something fails. Order set by the owner: the seven playtest tools first, then the four
production tools. Changed 2026-12-11 (owner): after Phase 2, Phases 7 and 8 come together, then 3, then the rest by number. Changed again 2026-12-11 (owner): after 4, Phases 5, 6 and 12; 9, 10 and 11 wait, and Phase 12 leaves out the bug key and play log. Each phase is its own change, with an exit test the owner checks before the next phase starts. The
owner commits between phases (Birb Cube, Birb Engine and the GitHub root are three separate repos).

## Rule: as much as possible goes in the root kit (owner, 2026-12-10)
Three layers, most general first. A piece goes in the most general layer it can work in.

| Layer | Where | Who can use it |
|---|---|---|
| Kit: formats and Node tools | `../claude/kit/tools/` (new kit, README there), scripts in `../claude/tools/` | Every project, any engine: Raylib, Unity (increment-valley), Godot (hello-bebe), web apps |
| Birb Engine: C# runtime pieces | `../birb-engine/src/` | Every Raylib game: Birb Cube, Maury Sim, Dotburg Town, Dusty's Ganjaria, Knot Shop, Drowse |
| Game: only what is about this game | `birb-box` | Birb Cube: what the bot does, which scenes, which rule checks, which files the bug key grabs |

How that works: the kit defines **file formats** (report, frame times, screenshot folders, bug folder, play log,
colors list). Any engine writes them; the Node tools read them. So the image diff, bench compare, play log summary
and the rest work for a Unity or Godot game too, once that game writes the format. Birb Engine writes all the formats for
Raylib games for free.

Limits, said plainly:
- Unity and Godot games still need their own in-game runner (bot, shots, input). This plan builds that only for
  Birb Engine. Increment Valley's `Playtest.cs` gets its report aligned to the kit format in Phase 12 (small); a Godot
  runner is not in this plan.
- A kit built from one game comes out shaped like that game. To catch that, each Birb Engine piece's API is checked
  against a second Birb Engine game (Dotburg Town) while it is written, and Phase 12 hooks Dotburg Town up for real.
- Generalizing costs about 20 to 30 percent more than a Birb-only build.

Focus note: `session-log.md` FOCUS is the core game. This plan is tooling and pushes the 5.45 feel pass and Core 1
testing back by several sessions. Card `checkshots` is folded in as Phase 1, card `seedsave`'s GameRandom into
Phase 0.

Rough total: 800k to 1.3M tokens over several sessions.

---

## Phase 0a: Formats, runner, report, GameRandom
- **Kit:** `claude/kit/tools/README.md`: the `--run <mode>` flag names every game uses (`smoke`, `shots`, `bench`,
  `playtest`, `chaos`, `replay`, `scenario`), the report format (header, sections, errors grouped by stack, verdict
  as the last line, the verdict words matching the playtest personas), and where reports go
  (`<build folder>\Reports\<mode>\`). `claude/kit/game/README.md` section 5 points here.
- **Birb Engine:** `Harness`: reads `--run`, `--seed`, `--out`; runs a game-supplied mode with a fixed step; catches
  exceptions per frame and logs them; writes the report; exit code 0 or 1. `GameRandom`: a seeded generator whose
  state the game can save (`Seed`, `State`, `Restore`).
- **Birb Cube:** `--wiki-shots` becomes a harness mode; a `smoke` mode (start, run 5 sim minutes, check, quit).
  GameRandom saved with the world (new save field; old saves get a fresh seed). `Rng` draws from it, so every
  existing `Rng` caller is seeded without touching its call site. Files with their own random (`Backdrop`,
  `Terrain`, `RadioSpeaker`, `SeedSounds`, `Tv`, `TvChannels`) checked: gameplay and world looks move to `Rng`, radio
  and TV off in tool runs, looks that must not shift gameplay get a looks-only generator.
- Exit test: `--run smoke --seed 1` twice gives the same report; an old save loads and gets a seed; play feels
  unchanged.
- Estimate 70-100k tokens.

## Phase 0b: Input wrapper
- **Birb Engine:** `Input`: the same calls as Raylib (`IsKeyPressed`, `GetMousePosition`, ...) with a swappable source:
  real, scripted, or replayed from a file. Records the last N seconds always (cheap ring buffer) for the bug key
  and chaos replays. Feeds ImGui through its IO events when the source is not real. Input recording format in the
  kit README.
- **Birb Cube:** the ~100 Raylib input calls in 15 files switched over (mechanical).
- Exit test: record 30 seconds of play, replay it with the same seed, and the end state matches.
- Estimate 40-60k tokens.

## Phase 1: Check-shots (playtest tool 3, card `checkshots`)
- **Kit:** `claude/tools/shot-diff.js <new folder> <approved folder>`: compares PNGs by name (threshold set per
  project), writes `compare.html` with only changed shots side by side and the difference highlighted. Verdict
  `SHOTS SAME` / `SHOTS CHANGED (n)`; `--approve` copies new over approved. Engine-agnostic: any game that saves
  PNGs into a folder can use it. `claude/tools/before-after.ps1`: builds HEAD into a temp folder with the project's
  build command and runs the same shots on both (git stash stays banned).
- **Birb Engine:** `Shots`: a `shots` harness mode that runs game-supplied named scenes and saves each PNG.
- **Birb Cube:** the card's scenes (garden default, one bird close up, Hologram View, night, rain, room with deck and
  TV, Designer). `Check Shots.bat`. CLAUDE.md: "checked with --run shots <scenes>" replaces "not seen in game".
- Exit test: change one color in `post.fs`; only the affected shots show in `compare.html`.
- Estimate 80-120k tokens.

## Phase 2: Bench (playtest tool 7)
- **Kit:** frame-time CSV format; `claude/tools/bench-compare.js`: average, 99th percentile, worst 10 frames per
  scene, compared with the previous run. Verdict `BENCH OK` / `BENCH SLOWER`.
- **Birb Engine:** `bench` mode: plays game-supplied scenes with a camera path, vsync off, writes the CSV and memory use.
- **Birb Cube:** scenes (garden full of birds, rain, Hologram View, store).
- Exit test: two runs in a row agree within the margin.
- Estimate 30-50k tokens.

## Phase 3: Player bot (playtest tool 1, Stress Test persona)
- **Kit:** the bot report sections (milestones with times, walls, resources over time, rule checks) added to the
  format; `claude/tools/playtest-compare.js`: two reports side by side (milestones earlier or later, new errors,
  new walls). Increment Valley's report already has most of these sections.
- **Birb Engine:** `Bot` base: decide every N sim seconds, milestone and wall tracking, rule checks run every frame,
  resource sampling. The game supplies the actions and checks.
- **Birb Cube:** the actions (pour, place and fill feeders, pick up feathers, buy, follow birds, change speed, open
  the Designer), milestones, rule checks (no bird inside a rock or the pool, counts within limits, no negative
  feathers). `Playtest.bat`. Verdict `PLAYTEST PASS` / `PLAYTEST FAIL`.
- Exit test: a 60-minute run finishes in a few real minutes; the same seed gives the same milestones.
- Estimate 100-150k tokens.

## Phase 4: Chaos mode (playtest tool 2, Chaos Chick persona)
- **Birb Engine:** `chaos` mode: a random input source for `Input`, weighted by a game-supplied list (keys that matter,
  screen regions, how often to open menus), plus generic abuse (click spam, drags, every key, closing the window
  mid-action). Every exception saved with the input before it as a replay file; `replay` mode plays one back.
- **Birb Cube:** the weights and the rule checks (no NaN positions, nothing outside the world). `Chaos.bat`.
  Verdict `CHAOS PASS` / `CHAOS FAIL`.
- Exit test: a planted crash (a temporary throw on one key) is found and its replay reproduces it.
- Estimate 60-90k tokens.

## Phase 5: Accessibility (playtest tool 4, Contrast Connie persona)
- **Kit:** colors list format (name, text color, background color); `claude/tools/contrast-check.js`: lists pairs
  under WCAG 4.5:1, verdict `CONTRAST OK` / `CONTRAST LOW (n)`. Works for web apps too (reads CSS custom properties).
  `claude/kit/tools/README.md` gets an accessibility checklist for every game.
- **Birb Engine:** a colorblind filter as a final full-screen pass (protanopia, deuteranopia, tritanopia), a text-size
  setting that scales the ImGui font, and a dump of the ImGui style colors in the colors format.
- **Birb Cube:** the filter after `post.fs`, text size also scaling `UiText` (Arkhane), both in the Esc menu's
  settings; `Palette` added to the colors dump; a wiki page. Keyboard-only play is not covered (mouse-first by
  design; the wiki page says so).
- Exit test: each filter seen in check-shots; text at its largest still fits the panels.
- Estimate 60-90k tokens.

## Phase 6: AI-wording check (playtest tool 5, Jimmy Reddit persona, first pass)
- **Kit only:** `claude/tools/wording-check.js <project>` with an editable list (`claude/kit/playtest/ai-phrases.txt`):
  overused words, "not just X, but Y", em-dash runs, stacked lists of three. Scans markdown, wiki text, HTML text
  and string literals in code, any project. Warns only.
- **Birb Cube:** run from `Build Birb Cube.bat` after the wiki check.
- Exit test: run on the current wiki; the owner agrees the hits are fair or trims the list.
- Estimate 20-30k tokens.

## Phase 7: File map refresher
- **Kit only:** `claude/tools/file-map.js <project>`: updates the Lines column and `*` marks, adds `NEW` rows for
  new files (header comment as placeholder), marks `GONE` and `CHECK` (git shows the file changed after its row
  did). Never rewrites a description. Works for any project whose file map uses the `| File | Lines | What |` table;
  others are reported as skipped.
- **Birb Cube:** run from `Build Birb Cube.bat`.
- Exit test: add a dummy file, see its `NEW` row; delete it, see `GONE`.
- Estimate 30-40k tokens.

---

## Phase 8: Wrap-up script
- **Kit only:** `claude/tools/wrap-up.js <project> --did "..." --next "..." [--bump minor|patch]`: log row, session
  counter, rows past 15 to the archive, version bump at the place `claude/versioning.md`'s table names, file map
  refresher, `kit-audit.js`, git status. Projects whose log lacks a counter or archive are handled (those steps
  skipped). `claude/wrap-up.md` and the wrap-up skill point at it.
- Exit test: on a copy of the log with 16 rows, the oldest moves and the counter and version bump correctly; then on
  a second project's log.
- Estimate 30-50k tokens.

## Phase 9: Bug key and scenario loader
- **Kit:** bug folder format (note, screenshot, save, settings, log tail, version, input tail, seed);
  `claude/tools/bugs.js <project>`: lists open bug folders as one short table, so Claude reads one file per bug.
- **Birb Engine:** `BugKey`: a key (game picks it; Birb Cube F8) opens a note box, then writes the bug folder from
  game-supplied files plus the input tail and seed. `scenario` mode: starts from a bug folder or
  `tests/scenarios/<name>/` without touching the player's save, replays the input if there is any.
- **Birb Cube:** F8, which files to grab, how a scenario's save is loaded.
- Possible extra: card `seedsave`'s `--load-check` (every save in `tests/saves/` loads) is small on top of this; not
  included unless the owner says so.
- Exit test: press F8 at a moment, start the scenario, arrive at the same moment.
- Estimate 80-120k tokens.

## Phase 10: Hot reload and tuning presets
- **Birb Engine:** `HotReload`: watches files, reloads shaders (keeps the old one and shows the error if a new one fails)
  and calls game hooks for other files. Finds the repo from `dev-source.txt` beside the exe, which the kit's build
  .bat template writes and release zips leave out. `Presets`: named JSON snapshots of any settings object, saved
  outside the install, with a "what differs" list; an ImGui panel piece any game can drop into its tools panel.
- **Kit:** `claude/kit/app/templates/Build.bat` writes `dev-source.txt`.
- **Birb Cube:** hooks for species, recipes and `wiki.txt`; presets for `SimTuning` in the Tab panel.
- Exit test: change a color in `hologram.fs` and see it without restarting; save a preset, change numbers, load it.
- Estimate 60-90k tokens.

## Phase 11: Local play log
- **Kit:** play log format; `claude/tools/play-log-summary.js`: session lengths, features never used, where people
  quit, across any number of logs. The release kit's Read Me template gets the one-line notice.
- **Birb Engine:** `PlayLog`: session start and end, `PlayLog.Used("feature")`, `PlayLog.First("event")`, the last 30
  seconds of activity before quitting; written next to the save, never sent anywhere.
- **Birb Cube:** the feature and event names (pouring, store, Designer, Hologram View, radio, TV, first purchase,
  first species), the notice in Read Me First.
- Exit test: play 10 minutes, quit, the summary matches what you did.
- Estimate 40-60k tokens.

## Phase 12: Second game and the audit
- **Dotburg Town:** hooked up to the Birb Engine pieces that fit it (smoke, shots, bench, chaos, bug key, play log) to
  prove they are not Birb-shaped. Fixes go back into Birb Engine.
- **Increment Valley:** `Playtest.cs` report aligned to the kit format so `playtest-compare.js` reads it.
- **Kit:** `kit-audit.js` gets a "tools" check: a game with no `smoke` or `shots` mode is listed (a prompt, not a
  rule break).
- Estimate 60-100k tokens.

---

## Answers (owner, 2026-12-10)
1. Chaos input: the Birb Engine input wrapper. Rejected: real Windows input (takes over the mouse, no replay), game
   methods only (misses input routing bugs).
2. Play log: on for everyone, local only, said in Read Me First. Rejected: off by default, own copies only.
3. Randomness: build card `seedsave`'s saved `GameRandom` now, in Phase 0a. This changes the 2026-11-29 decision
   (new systems only); record it in `decisions.md` when Phase 0a lands.
4. Generalize: as many tools as possible go in the root kit (formats and Node tools) or Birb Engine; only game-specific
   parts stay in the game.
