# Chaos Chick: Birb Cube 5.79.0, 2026-12-23

Chaos Chick, Birb Cube 5.79.0 Alpha (working tree). Played: six `--run chaos` runs of 5 sim minutes (seeds 1738222990, two more random ones, 7, 11, 12). Then on scratch copies: eight starts with broken or odd save and settings files, and the game started twice.

## Breaks, worst first

1. **Wrong (small): "Call a bird" and "Call 10 birds" in the Tab panel ignore Max birds.** 16 birds with a limit of 15. 1 of 6 runs, and the replay reproduces it at the same frame. Cause confirmed with a trace: the last eight birds before the break all came from the button (`UIHandler.cs:86` and `:90`, `BirdSpawner.SpawnArrival` has no limit check). Normal arrivals, good pours and the hawk's returners do check it. Either stop the buttons at the limit, or decide they may pass it and have the rule ignore birds called that way.
   Replay: `--run replay --in Reports\chaos\found\2026-12-23_232442_seed1738222990_1.txt`.
2. **Ugly (small): a kill still loses up to 2 minutes of play** (autosave every 120 s). Same as last time; normal for the genre.

## Coverage gap, still open since 2026-12-11
Time in the store: 0.8% of one run, 0% of the other five. Carrying a feeder: 0% in all six. The store, buying and feeder placing are not tested by this. A chaos plan that starts in the store with feathers in the purse would fix it.

## Held up
- No errors or crashes in 54,000 frames.
- Garbage, empty, cut-off and nulled saves: new world, old file kept as `birbcube-save.broken.json` (4 of 4). `{}`, a save with every decimal number set to minus a billion, a real 5.61.0 save and a broken settings file: started and kept running (4 of 4).
- Two copies on one save (Lost data last time): the second now exits with code 0 and the first stays up.
- The creek arrival into deep water: not seen in any run.

The run with finding 1 ended in the tool's own `CHAOS FAIL`; the persona's verdict counts only Crash, Lost data and Stuck.

CHAOS PASS
