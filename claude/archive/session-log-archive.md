# Session log archive

Older rows moved out of `claude/session-log.md` at wrap up, oldest first. Same table.

| # | Date | Version | Done | Next |
|---|---|---|---|---|
| 50 | 11-05 | 5.25 | Pool in a real dip; a first creek from a spring into the pool, sipped, bathed and crossed (`BirdMover.Crossing.cs`). | - |
| 51 | 11-06 | 5.26-5.30 | Reconstructed later: thunderstorms, rainbows, creek trickle, feather tiers, recipe birbs (`PartKit`, `Recipes`, `RecipeGallery`). | - |
| 52 | 11-07 | 5.31 | PartKit fixes on rendered sheets; Designer preview sized to the cube with a plain floor. | - |
| 53 | 11-07 | 5.31 | Review and reuse rules; first duplication pass (`MathEx.Smooth`, `Flat`, `Approach`). | - |
| 54 | 11-07 | 5.31 | Birds stuck between rocks and stacked roosts fixed; rock code moved to `BirdMover.Rocks.cs`. | - |
| 55 | 11-08 | 5.32-5.33 | World 72x72 (FormatVersion 3); a creek through the whole land and a bigger pond. | - |
| 56 | 11-09 | 5.34-5.36 | Halo Puck, control deck with power button and rocker, day dial. | - |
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
