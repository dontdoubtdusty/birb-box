# Stress Test: Birb Cube 5.55.0, 2026-12-11

Stress Test, Birb Cube 5.55.0 Alpha. Played: `--run playtest`, seed 1 for 60 sim minutes, seeds 2 and 3 for 240 sim minutes each (6 s, 14 s and 14 s real time). Reports: `bin\Release\net10.0\Reports\playtest\2026-12-11_174530_seed1.txt`, `_174537_seed2.txt`, `_174551_seed3.txt`. Seed 1 matched the earlier 15:11 run line for line.

Not measured here: frame time and memory (the bot steps the sim without drawing; `Bench.bat` covers frames).

## Findings, worst first

1. **Birds in deep water (rule break), 2 of 3 seeds.** Seed 1: 137 of 41,332 checks, first at 21:02, Dusk Dove #7 (Arriving) at (19.3, 38.0). Seed 2: 230 of 153,096, first at 30:48, Dusk Dove #6 (Leaving) at (17.6, 34.3). Seed 3 held. Known, decided: card `stream` E5. New detail: it also happens while **Leaving**, not only Arriving. To see it again: `BirbCube.exe --run playtest --seed 1`.
2. **Seed runs out and stays out.** On every seed the bag hits 0 between 25 and 70 sim minutes and stays at 0 (or near it) for the rest of the run; the bucket sits at 0 to 2 for hours. Seed 1: bag 0 from 25:00 to the end. Seed 3: bag 0 from 45:00 to 4:00:00, bucket 0 for most of it.
3. **Feathers come too slowly to buy anything.** Gaps of 9 to 15 sim minutes between pickups are the norm; seed 3 has one gap of 36:09 (1:38:40 to 2:14:48). Feathers held never pass 5. "Shop with nothing it could pay for": 27, 91 and 106 times. Seed 1's first purchase was at 48:11; seed 3 went 46:01 without one (1:30:16 to 2:16:17).
4. **Feeders are out of reach.** A feeder was bought and set down once in three runs (seed 2, at 1:20:16). Seeds 1 and 3 never set one down.
5. **Long-term goals never arrive.** No Rare Feather, no rare species and no Frostcrest in any run, including two 4-hour runs.
6. **The garden empties.** Zero birds in the garden for 3:02 and 7:16 (seed 2) and at 40:00, 1:10:00 (seed 3) and 1:25:00, 2:40:00, 3:10:00 (seed 2).

Caveat: this is the bot's strategy, not a person's. A player who picks up feathers faster or pours less could do better. But the same shape (seed gone by the first hour, then a trickle) on all three seeds points at the feather income or the seed prices, not at bad luck.

## Held up
- No errors on any seed. No bird in a rock, nothing under the ground, no NaN positions, no negative feathers or seed, bird and pile limits held.
- First bird in under a minute and 10 birds at once inside 8 minutes on every seed; regulars come back and fly straight to their spots (15 to 30 min).

PLAYTEST FAIL
