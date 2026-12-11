# Session Log

Session count: 71.

**Writing this log:** one row per session, one or two lines: version, what was built or decided, what is next. Checks go on the board card, design in `vision.md`, choices and rejections in `decisions.md`, mistakes in `lessons.md`. Keep the last 15 rows; at wrap up move older ones to `archive/session-log-archive.md` (same table). Full old rows: sessions 1-35 in `archive/history-to-session-35.md`, 36-64 (with the old long header) in `archive/session-log-before-2026-11-29.md`. Search those when needed; don't read them at session start.

**Board:** status and order live in `claude/board.md` (format: `../claude/kit/board/README.md`). Each card carries its id in backticks after the title (`core1`), which other docs cite. Read Needs testing first, then the top of Up next. A finished card is deleted. Ideas the owner didn't ask for go under Ideas. The owner reads it with `Board.bat`.

**FOCUS (set 2026-11-11):** the core game, how you play it. The TV was the last extra; if a session drifts to room or decoration extras, say so.

**Mechanics page:** `claude/mechanics-page.html` (kit: `../claude/kit/mechanics/`, data between the MECHANICS DATA markers). Every version that changes what one mechanic visibly does to another edits its links and bumps its `version` and `updated`. Check it at every wrap up. Card `mit`.

**De-tangling:** weekly, Thursday afternoon; next date and watch list in `qa-plan.md` section 7.

## Open reminders
- Test 5.47.0 (learned feeding spots, good pours) and the rest of Core 1, 5.41-5.47 (card `core1`).
- Tools plan done except 9-11 (on hold); all exit tests passed 2026-12-11 and everything is committed (birb-box 6216999, raykit 9fbff54, root 7c9f92d). Next: persona playtests using the tools (`Playtest.bat`, `Chaos.bat`, `Contrast.bat`, `Check Shots.bat`). Findings waiting: card `stream` E5 (an arriving bird walks into deep water at the creek; the bot and chaos both hit it), 7 low contrast pairs (`Contrast.bat`, mostly dim ImGui text). The 5.45 feel pass waits until the owner says.
- Release card `relzip`: zip size, a clean-PC test, auto-updates, then the first GitHub release.
- Open bugs: B3, the wiki "hawk" picture fails for some seeds (`qa-plan.md` section 6).

## Unlogged versions (reconstructed from the files, 2026-11-29)
- 5.44 (2026-11-11): store changes in `Dial.cs`, `SeedStore.cs` and the store's turn in `GameEngine.cs`; details lost.
- 5.46.0 (2026-11-20): Blender rain streak and splash meshes (`resources/rain/`, `tools/blender/make_rain_parts.py`), rain slanted by `Weather.Wind` (`RainDrawing.cs`, `SeedDrawing.cs`, `GrainMesh.Streak` / `Splash`).
- 5.48.0 (2026-11-25): the Birb Cube wiki: `resources/wiki.txt` becomes `Birb Cube Wiki.html` (F1 or Esc > Wiki), copied to dddsite by `Build Birb Cube.bat`; `--wiki-shots` and `tools/make-wiki-images.ps1` take its pictures (from commit f56ec26).

## Sessions
| # | Date | Version | Done | Next |
|---|---|---|---|---|
| 57 | 11-11 | 5.37-5.38 | One material model for the room; mother-of-pearl inlay; late-1970s deck and chunky lit rocker. | - |
| 58 | 11-11 | 5.39-5.41 | Mini CRT TV with channels and video (LibVLCSharp); core pass decided; 5.41 the in-garden pour bucket. | - |
| 59 | 11-11 | 5.41 | Faceted low-poly bird shapes (drafts); TV start off the main thread; TV volume made linear. | - |
| 60 | 11-11 | 5.42-5.43 | Seed sounds made in code, feeders fill visibly; birds notice your seed, squabbles, first-bite heart. | - |
| 61 | 11-19 | 5.45.0 | Gildfinch built from nine Blender parts (`tools/blender/make_finch_parts.py`); BirbCheck `starter` sheet. | - |
| 62 | 11-25 | 5.47.0 | Learned feeding spots (`Bird.Spots.cs`) and good pours that call a bird in. | Test 5.47.0. |
| 63 | 11-26 | 5.48.0 | Wiki prose trimmed; looks-only-when-useful rule. Committed and pushed at the owner's request (922293d). | - |
| 64 | 11-26 | 5.48.1 | Wiki code moved to `Raykit.Wiki` in `../raykit`; no player-visible change. | Game window code could move to Raykit too. |
| 65 | 11-29 | 5.48.1 | Docs only, from the GitHub root kit: `decisions.md`, `lessons.md`, `code-rules.md` (plan archived), log slimmed, unlogged versions reconstructed, cards `tv`, `materials`, `chunkyrocker`, `blenderbirbs` done (owner tested), new cards `checkshots`, `seedsave`; old `.glb` files to `tools/blender/old/`. | Build `--check-shots`. |
| 66 | 11-29 | 5.48.1 | Docs only, from the GitHub root: area status table in `vision.md` (game kit section 6); Jello board replaced by the read-only `Board.bat` page (shared board kit), Jello deleted. | Test 5.47.0; build `--check-shots`. |
| 67 | 12-10 | 5.48.1 | Docs only. Tools plan (`tools-plan.md`): 7 playtest tools, then bug key and scenarios, hot reload and presets, play log, wrap-up script; formats and Node tools in the root kit, C# pieces in Raykit. Owner: input wrapper, play log on for all, GameRandom now. | Phase 0a (`next-session-plan.md`). |
| 68 | 12-11 | 5.51.0 | Tools plan phases 0a (5.49.0, built 12-10, unlogged then: Harness smoke, GameRandom), 0b (5.50.0: Raykit `Input`, record/replay, 40 s replay matched) and 1 (5.51.0: `--run shots`, `CheckShots.cs`, `ShotStage.cs`, `Check Shots.bat`, kit `shot-diff.js`/`before-after.ps1`; looks read the `Input` clock; wind rolled in `Weather.Reset` so same seed gives same pixels). Committed and pushed (582e5e9). | Owner checks exit tests 0a-1. Phase 2: bench. Wiki hawk scene fails for some seeds (seed 1 now). |
| 69 | 12-11 | 5.52.0 | Tools plan phases 2 (5.52.0: `--run bench`, `BenchRun.cs`, `Bench.bat`, Raykit `Bench`, kit `bench-compare.js`; two runs agreed within 1%; owner: BENCH OK), 7 (kit `file-map.js`, run by `Build Birb Cube.bat`) and 8 (kit `wrap-up.js`). Not committed. | Owner checks exit tests 7 and 8, commits birb-box, raykit and root. Phase 3: player bot. |
| 70 | 12-11 | 5.54.0 | Phase 3 player bot 5.53.0 (owner: PLAYTEST OK). Phase 4 chaos mode: `--run chaos`, `ChaosRun.cs`, rules moved to `GameRules.cs`, `Chaos.bat`; Raykit 0.10.0 `Chaos` (finds saved as recordings with world state, replay says REPRODUCED), `Harness.Active`, tool-run `FreshSeed`; record, replay and chaos sandboxed (`Assets.UseSandbox`). First runs sat 80% paused; ways out added (about 20% now). Planted crash and the E5 creek arrival both found and reproduced. Kit README "Chaos". Not committed. | Owner checks exit test 4 (`Chaos.bat plant`, then `Chaos.bat replay`); Phase 5. |
| 71 | 12-11 | 5.55.0 | Tools plan phases 5 (5.55.0: Accessibility page, colorblind aid, text size, `Contrast.bat`, shots scenes `colorblind`/`text-size`), 6 (kit `wording-check.js` in the build .bat) and 12 (Dotburg tool runs, Increment Valley report) built in an unlogged session. This session: all exit tests run by Claude (0a old save, 0b owner recording REPLAY PASS, 4 plant REPRODUCED, 5, 6, 7, 8, 12). Owner: the 9 wording hits are all noise. `Chaos.bat replay` now plays every find of the newest run. Committed and pushed (6216999). | Tools plan done except 9-11 (on hold). Persona playtests with the tools; card `stream` E5 (birds arriving into deep water, found by bot and chaos); 7 low contrast pairs. |
