# Checkup results

Procedure: `GitHub\claude\checkup.md`. Numbers are compared run to run; growth is flagged.

## Baseline (2026-12-27, 5.100.0; previous run 2026-12-23, 5.79.0)
| Number | Now | 2026-12-23 | How measured |
|---|---|---|---|
| Code lines (C#, repo root) | 36,567 in 168 files (36,608 before this run's removals) | 36,035 in 151 | `cat *.cs \| wc -l` |
| `tools/` lines | 4,486 (C# and Python) | 4,228 | |
| Biggest files | `CheckShots.cs` 915, `GameEngine.cs` 767, `Hud.cs` 762, `CheckShots.Controls.cs` 750, `ChatMessages.cs` 710, `PauseMenu.cs` 642 | `CheckShots.cs` 1,343, `GameEngine.cs` 995, `Bird.cs` 839 | `wc -l` |
| Install size | 37 MB without `Radio`, `TV` and `screenshots` | 129 MB (the TV's VLC packages, shelved in 5.94.0) | `du` of `..\Birb Cube` |
| Build type | Release, framework-dependent | same | the Build bat |
| `resources` | 24 MB | 27 MB | `du` |
| Compiler warnings | 0 | 0 | `dotnet build -c Release --no-incremental` |
| Analyzer pass | 5 unused usings and 1 unused member (removed), 1 unused parameter | 6, 1, 1 | scratch copy, IDE0005/0051/0052/0060 |
| Tool runs | SMOKE, CROWD, LOAD-CHECK PASS; PLAYTEST PASS on 4 seeds; CHAOS PASS on 3 seeds of 2 minutes; CONTRAST OK (93 pairs); SHOTS FAIL (open item 1, the check itself) | CHAOS 5 of 6, the rest pass | verdict lines |
| Approved pictures | `SHOTS CHANGED (274)`, changed and new together | 169 | `shot-diff.js` |
| Start-up warnings | raylib `No mipmaps available for TRILINEAR texture filtering`, 7 in a bench run; 0 errors | 10 | console output |
| Frame times, bench, vsync off, 3 runs in a row (avg / p99 / worst ms) | garden 7.53 to 8.21 / 9.8 to 10.9 / 38 to 248; pour 7.58 to 8.08 / 8.9 to 21.6 / 23 to 64; rain 7.52 to 7.82 / 9.1 to 16.6 / 23 to 80; hologram 6.35 to 6.51 / 8.3 to 8.8 / 9 to 11; store 2.72 to 3.05 / 4.5 to 6.6 / 14 to 15; sunset 7.74 to 7.98 / 9.0 to 9.2 / 9 to 71 | garden 7.83 to 7.96 / 9.2 to 9.4 / 37 to 38; pour 7.98 to 8.05 / 8.8 to 8.9 / 23 to 25; rain 7.53 to 7.60 / 8.6 to 8.7 / 9; hologram 6.45 to 6.56 / 8.4 to 8.5 / 9; store 4.80 to 4.86 / 6.4 to 6.6 / 16; sunset 7.70 to 7.78 / 8.8 to 8.9 / 9 to 10 | `--run bench --seed 1` |
| Memory | 324 to 336 MB in use, managed heap 7 to 10 MB, 3.6 to 14.7 KB allocated a frame, 0 to 1 GC a scene | 342 to 348 MB, 3.2 to 10.4 KB | bench report |
| Autosave | 0.3 ms median, 2.4 ms worst; save on quit 9.9 ms, 24.2 ms worst | not measured | `--run load-check` |

Owner's PC (GTX 1660), NordVPN, Firefox and Discord open, processor at 7% before the runs. Averages are level with last time; the store is
about 40% faster. This was a noisier evening: the single 248, 80, 76, 71 and 64 ms frames came once each at different places, so they are
read as the PC. Slow frames at the same frame in all three runs are the game (open items 2 and 3).
Not measured: start-up time to the first frame; the radio's sound; anything on a second PC.

## Open list (ranked)
Items 1 (the full picture check) and 2 (the first name label) were closed in 5.100.1; the other numbers stay as they were.

3. **A 21 to 25 ms frame about every 5 sim seconds** in garden, pour and now rain (7 to 8 ms is usual; the last run had none in rain). It is in
   `WorldDrawer.DrawContents`, about 15 ms instead of 6. Ruled out: the wear map, small fonts, the window's planet. Next: time its parts.
4. **Three stalls in the play copy's `slowframes.txt`**: 849 ms in `ReadInput` (5.99.0, 13:18, most likely F1 writing and opening the wiki:
   the wiki check was marked that minute), 105 and 140 ms in "menu, room controls, keys" (5.92.0), 133 ms in "dial: make the JSON" (5.92.0; the
   file is small, so it is probably the first use of the JSON code). Move the wiki writing and the dial's JSON to the background.
   "Keep playing" (391 ms) has not come back since 5.74.0; the radio starts in the background since 5.89.1.
5. "Call a bird" and "Call 10 birds" (Tab panel) pass the Max birds limit (`UIHandler.cs:86`).
6. Approved check pictures are stale (274 changed or new): look through them and approve, or the next real slip will hide among them.
7. `screenshots/check/` is 210 MB (was 451), 180 of it the approved set. `font-pass`, `labels-feathers`, `sky-polish` are finished comparisons.
8. Files nothing loads: `resources/sounds/rocker_click_original.wav` (427 KB), `resources/birbbox_logo_black.png`,
   `resources/bucket/shell_window.glb` and `window_pane.glb` (look C, not picked), sunflower seed models (idea card). In git and not
   needed to play: `tools/blender/old/` (11 MB), four October screenshots (5 MB).
9. Play copy leftovers: `tmp-timing.txt`, `screenshot000.png` to `002.png`, `birbcube-save.broken.json` (a save: ask before deleting).
10. `dt` in `BucketPanel.Update` is not used. `SaveGame.RestockTimers` looks unused but reads old saves: keep.
11. The same `JsonSerializerOptions` in `SaveGame.cs`, `Settings.cs` and `SpeciesFile.cs`; raylib's mipmap warning (harmless).

Checked and fine: no `async void`, no TODO notes, no keys found in tracked files, web calls time out after 8 s and radio streams after 15 s,
save, settings, stations and species files go through `SafeFile`. No copy-pasted block of 8 lines or more beyond mesh set-up in `WorldDrawer.cs`.
Closed since last time: 5.69.1 to 5.82.0 committed; the radio dial's unsafe save (5.85.4); `CheckShots.cs` split (5.82.1); shelved bird
code out of the build (5.96.0); "Birb Designer" gone from `release/Read Me First.txt`; `FaceQuad` copied in `Tv.cs` (TV shelved); unused members.

## Log
| Date | Version | Parts | Fixed | Worst finding |
|---|---|---|---|---|
| 2026-12-16 | 5.61.0 | bloat, health, speed | Removed unused usings: `using Raylib_cs;` in `BirbFile.cs` and `BirbRecipe.cs`, `using System.Numerics;` in `BoxMode.cs` | Bench averages 10 to 35 percent above 2026-12-11; cause unknown (busy PC or code) |
| 2026-12-23 | 5.79.0 | bloat, health, speed | Removed unused usings in `BirbAnimator.cs`, `BoxMode.cs`, `GameRules.cs`, `InputRuns.cs`, `SproutDrawing.cs`; clean build, SMOKE PASS, same report | Eleven versions uncommitted; a 37 ms first-use frame in the garden every run |
| 2026-12-27 | 5.100.0 | bloat, health, speed | Removed 10 members with no callers (`Food.IsRolling`, `Palette.BrassPlinth`, `Assets.WriteSafely`, `InlayMesh.Circle`, `Pool.Shallows`, `Sprout.IsRipe`, `Terrain.MakeFlat`, `UnitShapes.BallTurned`, `WorldClock.DayOfSeason`, `DayDial.Glass`) and 5 unused usings, 41 lines; clean build, SMOKE same report, SHOTS SAME on 6 scenes | The full picture check fails every time because of its own scene order |
