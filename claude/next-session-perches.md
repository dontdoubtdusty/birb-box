# Next session: birds fly up to a perch after a meal

**Built 2026-12-26 in 5.99.0** (card `mealperch`). Kept for the reasoning; nothing here is left to do.

Approved by the owner, 2026-12-26 ("yes to everything"): step 1 of `research/2026-12-26-trees-and-perches.md` (read its
Answer, What the game does now, and Recommendation). Card `trees`. Trees themselves are not part of this.

## Goal
After a meal, a bird often flies up to a nearby rock, sits, looks about and preens, then comes down. It tests whether
birds with somewhere to go make the garden feel alive, before any tree is modeled.

## What is there
- A meal ends in `Bird.Needs.cs`, at `if (Hunger >= Nature.FullAt)`: state goes to Wandering, `SetHome(Position)`.
- `BirdMover.Rocks.cs`: `StartRoost` already finds the nearest rock with room and company it likes within `RoostReach` 8
  and flies there. `SetPerch`, `SpotOnTop`, `WillShare`, `BirdsOn` do the rest. Share that search, don't copy it.
- `UpdatePerching` already gets a bird down when it turns hungry or something else needs it. A sit lasts 5 to 14 s times
  `Nature.PerchStay`.
- `Nature.PerchChance` and `Nature.Company` hold the traits (Watchman sits most, Faint-hearted least).
- A bird that ate at a feeder is still up on it when the meal ends; one on the ground is not. Try both.

## Starting numbers (Claude's guesses, easy to change)
Reach about 12 units; chance about half, times `Nature.PerchChance`. Put them in `SimTuning` with sliders beside "Rock perch".
Home stays where it ate, so the bird comes back.

## Order
1. Before any edit, build and keep a copy of the current game as the "before": 5.96.1 to 5.98.0 are not committed, so
   comparing with HEAD would mix them in. Never stash or commit; the owner commits with GitHub Desktop.
2. Add a count of time awake on a perch to the playtest report (none exists; the 0.9% came from the mechanics checkup, and how it
   was counted is not written down). Run it on the old behavior first, several seeds, 3 hours each.
3. Build the trip. Run the same seeds and compare: time on a perch, feathers, meals, birds leaving hungry, time in the air.
4. SMOKE, PLAYTEST, CROWD, CHAOS, and a shots scene with a bird going up after a meal (new scenes go at the end). Look at it.
5. Wiki page on rocks or birds, `CHANGELOG.md`, version (minor: 5.99.0), `Build Birb Cube.bat`, a check for the owner on the board.

## Watch for
- Too much flying. The owner has not yet answered card `farseed`, which asks the same.
- Fewer birds at the seed and fewer feathers. Say the numbers.
- Rocks filling up (`PerchRoom`) while the rest find no place; there are only 7 to 10 rocks in the world.
- Still open for the owner on card `core1`: two checks of the falling seed.
