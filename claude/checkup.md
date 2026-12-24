# Checkup results

Procedure: `GitHub\claude\checkup.md`. Numbers are compared run to run; growth is flagged.

## Baseline (2026-12-23, 5.79.0 working tree, uncommitted since 5.69.0; previous run 2026-12-16, 5.61.0)
| Number | Now | 2026-12-16 | How measured |
|---|---|---|---|
| Code lines (C#, repo root) | 36,035 in 151 files | 32,887 in 137 (+10%) | `wc -l *.cs` |
| `tools/` lines | 4,228 (C# and Python) | 1,450 (may have counted C# only) | |
| Biggest files | `CheckShots.cs` 1,343, `GameEngine.cs` 995, `Bird.cs` 839, `Hud.cs` 761, `Tv.cs` 760, `BirbDesigner.cs` 746, `ChatMessages.cs` 711 | `GameEngine.cs` 982, `Bird.cs` 839, `Hud.cs` 761 | `wc -l` |
| Install size | 129 MB without `Radio`, `TV` and `screenshots` | 122 MB (without `Radio`, `screenshots`) | `du` of `..\Birb Cube` |
| Build type | Release, framework-dependent (not rechecked) | same | the Build bat |
| `resources` | 27 MB | 21 MB | `du` |
| Compiler warnings | 0 | 0 | `dotnet build -c Release --no-incremental` |
| Analyzer pass | 6 unused usings (5 removed), 1 unused parameter, 1 unused private member | 6 unused usings | scratch copy, IDE0005/0051/0052/0060 |
| Tool runs | SMOKE PASS; PLAYTEST PASS on 4 seeds; CHAOS 5 of 6 pass; SHOTS PASS; CONTRAST OK (99 pairs) | all pass | verdict lines |
| Approved pictures | `SHOTS CHANGED (169)`, changed and new together: the approved set predates the new looks | 15 of 15 same | `shot-diff.js` |
| Start-up warnings | raylib `No mipmaps available for TRILINEAR texture filtering`, 10 in a bench run; 0 errors | 2 to 6 a run | console output |
| Frame times, bench, vsync off, 3 runs in a row (avg / p99 / worst ms) | garden 7.83 to 7.96 / 9.2 to 9.4 / 37 to 38; pour 7.98 to 8.05 / 8.8 to 8.9 / 23 to 25; rain 7.53 to 7.60 / 8.6 to 8.7 / 9; hologram 6.45 to 6.56 / 8.4 to 8.5 / 9; store 4.80 to 4.86 / 6.4 to 6.6 / 16; sunset 7.70 to 7.78 / 8.8 to 8.9 / 9 to 10 | garden 7.35 to 8.39 / 16.8 to 48.7 / 33 to 131; rain 7.00 to 7.52; hologram 5.55 to 5.64; store 5.18 to 5.52 | `--run bench --seed 1` |
| Memory | 342 to 348 MB in use, managed heap 7 to 10 MB, 3.2 to 10.4 KB allocated a frame, 0 to 1 GC a scene | 317 to 325 MB, 6.0 to 8.6 KB | bench report |

Owner's PC (GTX 1660), NordVPN, Firefox and Discord open, processor at 3% before the runs. The three runs agree
within 2%, so these numbers are steadier than last time's. Hologram is about 16% slower than 2026-12-16 (sculpted birds, rocks,
feeders and shadows came in between), store about 10% faster, garden the same. All scenes stay far under 16.7 ms on average.
Not measured: start-up time to the first frame (the bench does not report it).

## Open list (ranked)
1. **Everything since 5.69.0 is uncommitted**: 73 changed files and 45 new ones, eleven versions (5.69.1 to 5.79.0) with no
   backup. Commit before the next feature. (Owner commits with GitHub Desktop.)
2. **A 37 to 38 ms frame in the garden scene, every run** (also 23 to 24), 23 to 25 ms in pour and 16 ms in the store. Steady, so it is
   a first use of something, not the PC. Find it with `FramePhases` and load it during the splash; expected gain is that one hitch.
3. **Play copy hitches from the radio**: `slowframes.txt` has "keep playing" at 391 ms (5.74.0) and 291 ms (5.61.0),
   and "web results" at 164 ms, on the main thread. Move the slow part to a background task.
4. The radio dial (`my-stations.json`, the player's own stations) is written straight over the old file (`BackgroundWriter.cs:41`), so a
   crash mid-write can lose it. Use the temp-file way (`Assets.WriteSafely`).
5. "Call a bird" and "Call 10 birds" (Tab panel) pass the Max birds limit (`playtests/2026-12-23-chaos-chick.md`).
6. `release/Read Me First.txt` still lists "B: Birb Designer", removed in 5.64.0.
7. Approved check pictures are stale: look through them and approve, or the next real slip will hide among 169 changes.
8. Shelved code still compiled: `BirbDesigner.cs`, `Recipes.cs`, `RecipeGallery.cs` (1,234 lines), 8 recipe drafts. Kept by decision
   (2026-12-22, 2026-12-23); after the owner checks the storybook birds, the old part birds can be retired too (card `storybook`).
9. `CheckShots.cs` is now the biggest file (1,343 lines, one method per scene group). Split by area at the next de-tangling.
10. `screenshots/check/` is 451 MB on disk (outside git). `before`, `font-pass`, `sky-polish` and others are finished comparisons;
   ask the owner which can go.
11. Unused members: `DayDial.Glass` (new in 5.79.0), `Food.IsRolling`, `Sprout.IsRipe`, `WorldClock.DayOfSeason`, `Terrain.MakeFlat`,
    `dt` in `BucketPanel.cs:72`. Unused using in `BirdSculpt.cs` (line 1), left because the file has uncommitted work.
12. Files nothing loads: `resources/sounds/rocker_click_original.wav` (427 KB), `resources/birbbox_logo_black.png`, `resources/bucket/shell_window.glb`
    and `window_pane.glb` (look C, not picked), sunflower seed models (idea card). `tools/blender/old/` (11 MB) and four October
    screenshots (5 MB) are in git.
13. Play copy leftovers: `tmp-timing.txt`, `screenshot000.png` to `002.png`, `birbcube-save.broken.json` (a save: ask before deleting).
14. Copy-paste from last time (not rechecked): `FaceQuad` in `Radio.cs` and `Tv.cs`; the same `JsonSerializerOptions` in three files.
15. Raylib start-up warning in `ChatMessages.cs` (harmless).

Checked and fine: no `async void`, no TODO notes, no keys found in tracked files, web calls time out after 8 s, and the save, settings, bird
and species files go through a temp file. The TV's cache writes directly, but the game can make it again.
Closed since last time: the "slower than 2026-12-11" p99 spikes (16.8 to 48.7 ms then, 9.2 to 9.4 ms now).

## Log
| Date | Version | Parts | Fixed | Worst finding |
|---|---|---|---|---|
| 2026-12-16 | 5.61.0 | bloat, health, speed | Removed unused usings: `using Raylib_cs;` in `BirbFile.cs` and `BirbRecipe.cs`, `using System.Numerics;` in `BoxMode.cs` | Bench averages 10 to 35 percent above 2026-12-11; cause unknown (busy PC or code) |
| 2026-12-23 | 5.79.0 | bloat, health, speed | Removed unused usings in `BirbAnimator.cs`, `BoxMode.cs`, `GameRules.cs`, `InputRuns.cs`, `SproutDrawing.cs`; clean build, SMOKE PASS, same report | Eleven versions uncommitted; a 37 ms first-use frame in the garden every run |
