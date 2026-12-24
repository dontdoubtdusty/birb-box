# Stress Test: Birb Cube 5.79.0, 2026-12-23

Stress Test, Birb Cube 5.79.0 Alpha (working tree). Played: `--run playtest`, seed 1 for 60 sim minutes, seeds 2 and 3 for 240, seed 4 for 300. Reports in `bin\Release\net10.0\Reports\playtest\` (2026-12-23, 23:23 to 23:24). Frame times are in `../checkup.md`.

## Findings, worst first

1. **The first feeder comes two to four times later than the target.** Target (decisions 2026-12-11): 15 to 20 min. Bot: 48:12, 36:09, 1:06:20, 52:14. It rarely holds more than 5 feathers before that, because it spends them on seed as they come.
2. **Dry spells for feathers in the first hour.** Longest without one: 13:41 (seed 1, 23:22 to 37:03). Seed 3's first feather took 11:16 and its first purchase 16:09.
3. **Seed 1 had an empty garden at 25:00**, with 90 seed in the bags.

Caveat: the bot is one steady strategy, not a person. It buys seed whenever a bag is under 20.

## Since 2026-12-11 (5.55.0)
- Birds in deep water: gone (0 breaks on 4 seeds; 2 of 3 seeds broke it before).
- Seed no longer runs out: lowest bag total 5 (seed 4, 1:10:00); it sat at 0 for hours before.
- Every feather that fell was picked up (32, 239, 220 and 288). Before, gaps of up to 36 minutes.
- Frostcrest and Rare Feather now arrive: Frostcrest at 1:46, 3:31 and 2:26, Rare Feather at 3:08, 3:33 and 2:34 (not in seed 1's 60 minutes). That is about the 3 to 5 hours aimed for.
- Hawks: 2 in each long run, 2 birds scattered at most.

## Held up
Every rule on every seed: rocks, water, ground, bird and pile limits, feathers, positions. No errors.

PLAYTEST PASS
