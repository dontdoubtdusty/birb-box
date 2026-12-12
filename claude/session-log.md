# Session Log

Session count: 74.

**Writing this log:** one row per session, one or two lines: version, what was built or decided, what is next. Checks go on the board card, design in `vision.md`, choices and rejections in `decisions.md`, mistakes in `lessons.md`. Keep the last 15 rows; at wrap up move older ones to `archive/session-log-archive.md` (same table). Full old rows: sessions 1-35 in `archive/history-to-session-35.md`, 36-64 (with the old long header) in `archive/session-log-before-2026-11-29.md`. Search those when needed; don't read them at session start.

**Board:** status and order live in `claude/board.md` (format: `../claude/kit/board/README.md`). Each card carries its id in backticks after the title (`core1`), which other docs cite. Read Needs testing first, then the top of Up next. A finished card is deleted. Ideas the owner didn't ask for go under Ideas. The owner reads it with `Board.bat`.

**FOCUS (set 2026-11-11):** the core game, how you play it. The TV was the last extra; if a session drifts to room or decoration extras, say so.

**Mechanics page:** `claude/mechanics-page.html` (kit: `../claude/kit/mechanics/`, data between the MECHANICS DATA markers). Every version that changes what one mechanic visibly does to another edits its links and bumps its `version` and `updated`. Check it at every wrap up. Card `mit`.

**De-tangling:** weekly, Thursday afternoon; next date and watch list in `qa-plan.md` section 7.

## Open reminders
- Test 5.47.0 (learned feeding spots, good pours) and the rest of Core 1, 5.41-5.47 (card `core1`).
- Persona playtests ran 2026-12-11 (`claude/playtests/`). Still open from them: 7 low contrast pairs (`Contrast.bat`), a key to pour and click-to-toggle pour, the Designer's stock ImGui look (Jimmy Reddit). 5.56.0-5.57.1 and Raykit 0.12.0-0.13.0 not committed. The 5.45 feel pass waits until the owner says.
- Release card `relzip`: zip size, a clean-PC test, auto-updates, then the first GitHub release.
- Open bugs: B3, the wiki "hawk" picture fails for some seeds (`qa-plan.md` section 6).

## Unlogged versions (reconstructed from the files, 2026-11-29)
- 5.44 (2026-11-11): store changes in `Dial.cs`, `SeedStore.cs` and the store's turn in `GameEngine.cs`; details lost.
- 5.46.0 (2026-11-20): Blender rain streak and splash meshes (`resources/rain/`, `tools/blender/make_rain_parts.py`), rain slanted by `Weather.Wind` (`RainDrawing.cs`, `SeedDrawing.cs`, `GrainMesh.Streak` / `Splash`).
- 5.48.0 (2026-11-25): the Birb Cube wiki: `resources/wiki.txt` becomes `Birb Cube Wiki.html` (F1 or Esc > Wiki), copied to dddsite by `Build Birb Cube.bat`; `--wiki-shots` and `tools/make-wiki-images.ps1` take its pictures (from commit f56ec26).

## Sessions
| # | Date | Version | Done | Next |
|---|---|---|---|---|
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
| 72 | 12-11 | 5.56.0 | Persona playtests with the tools (Chaos Chick, Contrast Connie, Jimmy Reddit, Stress Test; `claude/playtests/`). From them: card `economy` (bot found 80% of feathers faded out of view: they now wait off-view and show on the map, Wild Seed bag refills itself, lure 20 feathers; owner's targets and picks in `decisions.md`), card `menukeys` (Esc menu by keyboard), card `oneinstance` (Raykit 0.12.0 `SingleInstance`), Designer parts list shows names only, changelog 5.50-5.54 cut to one line each. Chaos found card `flyarc`. Row written 12-12 from the files (session not wrapped up). Not committed. | Owner checks `economy`, `menukeys`, `oneinstance`; fix `flyarc`, E5, contrast pairs. |
| 73 | 12-12 | 5.57.0 | Card `nestedtips`: CK3-style nested tips on the bird card's trait rows (Raykit 0.13.0 `NestedTips`, words in `Glossary.cs`, shots scene `tips`); owner's answers in `decisions.md`. Row written later the same day from the files. Not committed (nor Raykit). | Owner checks the tips; more places one at a time. |
| 74 | 12-12 | 5.57.1 | Rows 72-73 written (sessions not wrapped up). Card `flyarc` (moved to Needs testing): flights ride take-off to landing height above the ground; a creek hop counts as a flit (a hop cut short by a water trip resumed far away and skimmed deep water); edge walkers start clear of the creek; Designer window solid. Chaos finds seed 5, 7, 1448282015 gone; bot seeds 1-6 x 5 h: under ground 3 to 0 seeds, deep water 0 of 6; smoke PASS; shots `designer`. Then `hawklimit` (owner: hold the returner until there is room; `HawkShadow.GardenFull`): bot seeds 2 and 6 broke the limit before, 0 of 6 after. Then the rock rule: hops onto and off rocks flew a straight line through the dome; flights now stay above any rock (`StandOrRockY`); bot seeds 1-12 pass every rule. Not committed. | Owner checks `flyarc`. |
