# Chaos Chick: Birb Cube 5.55.0, 2026-12-11

Chaos Chick, Birb Cube 5.55.0 Alpha. Played: three `--run chaos` runs, 5 sim minutes each (seeds 215113634, 1958288500, 1448282015; about 40 s each). Then by hand, on a test copy in the scratch folder with its own `BirdsApp.csproj` stub: six broken save and settings files, and two copies of the game open at once.

## Breaks, worst first

1. **Lost data: two copies of the game can run at once, on the same save.** Started the game twice; both stayed up. Nothing stops a second copy (no single-instance check anywhere in `birb-box` or Raykit). Both autosave every 120 s and save on close to the same `birbcube-save.json`, so the copy closed last wins and the other copy's play is lost. Seen: both running (2 of 2). The overwrite follows from `SaveGame.Save` and `GameEngine.cs:184`; not watched happening. Steps: double-click the shortcut twice.
2. **Wrong: a Dusk Dove arriving into deep water.** Run 3, frame 751 (28.2 s), Dusk Dove #2 (Arriving) 1.09 inside the waterline at (-38.0, 28.7). Saved as `Reports\chaos\found\2026-12-11_174739_seed1448282015_1.txt`; `Chaos.bat replay` plays it back. Known, decided: card `stream` E5. 1 of 3 runs.
3. **Ugly (small): killing the game loses up to 2 minutes.** Autosave is every 120 s of real time; closing normally saves, but a crash or End Task loses the time since the last autosave. Normal for the genre; noted only because the interval is long.

## Coverage gap (what chaos never reached)
Time spent in the store, carrying a feeder, with a bird picked and following a bird: **0.0% in all three runs**. Chaos spends its time in the Esc menu (14 to 18%), the Designer (0 to 14%) and paused (17 to 31%). So nothing here says the store, the feeder carry or the bird card hold up under mashing. That is the next chaos improvement, not a pass.

## Held up
- No errors and no crash in 27,000 chaos frames; every rule but deep water held.
- Garbage save, empty save, cut-off save (half a JSON object) and a save with nulls in place of the terrain, feathers, view and story: each time the game started a fresh world, kept running, and set the old file aside as `birbcube-save.broken.json` (5 of 5). `{}` as the save starts a new world.
- A broken settings file: the game ran on defaults (no crash).
- Saves and settings are written to a temp file and then swapped in, so closing during a save cannot leave a half-written file.
- Close-step-mid-drag, losing focus mid-action, typing into the name box and spamming the menu key all held.

CHAOS FAIL
