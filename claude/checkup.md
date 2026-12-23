# Checkup results

Procedure: `GitHub\claude\checkup.md`. Numbers are compared run to run; growth is flagged.

## Baseline (2026-12-16, 5.61.0 working tree with the uncommitted tofu work, first run)
| Number | Value | How measured |
|---|---|---|
| Code lines (C#, repo root) | 32,887 in 137 files; `tools/` another 1,450 | `wc -l *.cs` |
| Biggest files | `GameEngine.cs` 982, `Bird.cs` 839, `Hud.cs` 761, `Tv.cs` 760, `BirbDesigner.cs` 740, `ChatMessages.cs` 682 | `wc -l` |
| Install size | 122 MB without the player's `Radio` (760 MB) and `screenshots` (53 MB): `libvlc` 90 MB, `resources` 21 MB, DLLs about 8 MB | `du` of `..\Birb Cube` after `Build Birb Cube.bat` |
| Build type | Release, framework-dependent (`dotnet publish -c Release -r win-x64 --self-contained false`) | the Build bat |
| Repo assets | `resources` 21 MB (sounds 16 MB, `starfield.png` 2.8 MB); tracked files 40.7 MB in 327 files; `tools/blender/old` 11.5 MB of old .glb | `du`, `git ls-files` |
| Compiler warnings | 0 (`dotnet build -c Release --no-incremental`) | |
| Analyzer pass | 6 unused usings (3 removed, 3 in files with uncommitted tofu work); 0 unused private members | build with `EnforceCodeStyleInBuild`, IDE0005/0051/0052/0060 |
| Tool runs | SMOKE PASS; PLAYTEST PASS (60 min, 37,035 checks); CHAOS PASS seed 7 (5 min, nothing found); SHOTS PASS, 15 of 15 approved pictures identical, 33 with no approved picture | verdict lines |
| Start-up warnings | 2 to 6 raylib lines `No mipmaps available for TRILINEAR texture filtering` (render textures in `ChatMessages.cs` get the filter before their mipmaps); 0 errors | console output of the tool runs |
| Smoke run time | 3.3 to 11.5 s (first, cold run 11.5 s; doc says about 3 s); process 4.1 to 8.2 s | report line 2, `Measure-Command` |
| Frame times, bench, 1600x900, vsync off (3 runs) | garden avg 7.35 to 8.39 ms, p99 16.8 to 48.7, worst 33.5 to 130.9; rain avg 7.00 to 7.52, p99 9.6 to 22.2, worst 23.6 to 61.3; hologram avg 5.55 to 5.64, p99 7.8 to 9.3, worst 12.5 to 23.9; store avg 5.18 to 5.52, p99 7.2 to 7.7, worst 11.2 to 50.9 | `--run bench --seed 1` |
| Memory | 317 to 325 MB in use, managed heap 4 to 7 MB, 6.0 to 8.6 KB allocated a frame, 0 to 1 GC per scene | bench report |

Measured on the owner's PC (GTX 1660), the target, with other programs busy (NordVPN, Firefox, Discord); the three
bench runs of one build spread widely, so p99 and worst frames are noisy. Last bench before this (2026-12-11, about
5.51): garden avg 6.77 ms, p99 7.63, worst 12.8; store avg 4.03. Averages are 10 to 35 percent higher now, but the
committed build (5.60.1, still on `Raykit`) cannot be built beside the renamed engine, so the cause (code since 5.51 or
the busy PC) is not known. Start-up time to the first frame is not in the bench report, so it is not tracked.

## Open list (ranked)
1. Bench slower than 2026-12-11 (garden avg 6.77 to 7.4-8.4 ms, p99 7.6 to 16.8-48.7 ms). Rerun `Bench.bat` with
   other programs closed before reading anything into it; if it holds, bisect by version.
2. `slowframes.txt` in the play copy shows 177 to 211 ms frames on "colorblind aid" (a first-use hitch when the aid is
   switched on, by the look of it). Not covered by a bench scene.
3. Designer saves write straight over the file (`BirbFile.cs` line 59, `SpeciesFile.cs` line 116): a crash mid-write
   loses the bird or species. `SaveGame` and `Settings` already write a temp file, then rename.
4. Bench has no start-up time; the first speed check asks for one (`Bench` in Birb Engine or `BenchRun.cs`). Smoke
   took 11.5 s cold against the documented 3 s.
5. Unused members left open since the 2026-11-07 dead-code pass: `Food.IsRolling`, `Sprout.IsRipe`,
   `WorldClock.DayOfSeason`, `Terrain.MakeFlat` (`SaveGame.RestockTimers` kept on purpose). Report only, per CLAUDE.md.
6. Files nothing loads: `resources/sounds/rocker_click_original.wav` (427 KB), `resources/birbbox_logo_black.png`;
   kept on purpose: `coin_land.wav`, `coin_pickup.wav`, Quicksand font. `tools/blender/old/*.glb` (11.5 MB, five
   files) and four October screenshots in `screenshots/` (5 MB) are tracked in git.
7. 3 unused usings in files with uncommitted tofu work: `GameRules.cs` (System.Numerics), `InputRuns.cs`
   (System.Numerics), `SproutDrawing.cs` (System.Numerics). Remove after the tofu work is committed.
8. Raylib start-up warning: `ChatMessages.cs` sets `Trilinear` on new render textures before they have mipmaps
   (harmless; mipmaps follow). Unused parameter `dt` in `BucketPanel.cs` line 72.
9. Copy-paste: `FaceQuad` in `Radio.cs` and `Tv.cs`; the same `JsonSerializerOptions` block in `BirbFile.cs`,
   `BirbRecipe.cs` and `SpeciesFile.cs`; mesh upload lines in `ExtrudeMesh.cs`, `ShapeMesh.cs`, `InlayMesh.cs`.
10. 33 check-shot scenes have no approved picture (tips, text size, colorblind, menus, pour, map, tofu).
11. `starfield.png` is 1920x1080 RGBA, 2.8 MB; drawn mirrored behind the window glass. Fine unless install size matters.

## Log
| Date | Version | Parts | Fixed | Worst finding |
|---|---|---|---|---|
| 2026-12-16 | 5.61.0 | bloat, health, speed | Removed unused usings: `using Raylib_cs;` in `BirbFile.cs` and `BirbRecipe.cs`, `using System.Numerics;` in `BoxMode.cs` | Bench averages 10 to 35 percent above 2026-12-11; cause unknown (busy PC or code) |
