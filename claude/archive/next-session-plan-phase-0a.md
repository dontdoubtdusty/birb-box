# Next session plan: tools plan Phase 0a (written 2026-12-10, session 67)

The whole plan: `claude/tools-plan.md` (Phases 0a to 12, decided). This file is the next session only. Delete it,
or move it to `archive/`, when Phase 0a lands.

## Before any code: Raykit into git (owner)
`../raykit` is not a git repo (kit audit, 2026-12-10; root log reminder). Phase 0a edits it, and seven projects
build against it, so a mistake there has no undo. Ask first: make it its own GitHub repo with GitHub Desktop
(recommended), or go ahead without. Do not start Raykit edits until answered.

## Read at session start
- `claude/tools-plan.md`, Phase 0a and the layering rule at the top.
- `Program.cs` (flags), `GameEngine.Run` (the `wikiShots` branch, about line 166), `WikiShots.cs` (fixed step,
  scene runner, report file), `Helpers.cs` (`Rng`), `SaveGame.cs` (`FormatVersion` 3, `ToSave` / `FromSave`).
- `claude/code-rules.md`: randomness and saves sections.
- `../raykit/README.md`, `../raykit/src/App.cs`, `Shot.cs`; one other Raykit game's `Main` (Dotburg Town,
  `../dotburg-app`) so the Harness API is not Birb-shaped.
- `../claude/kit/game/README.md` section 5.

## Build, in order
1. **Kit README** `../claude/kit/tools/README.md` (new): the layering rule, `--run <mode>` names (`smoke`,
   `shots`, `bench`, `playtest`, `chaos`, `replay`, `scenario`), `--seed`, `--out`, the report format (header line,
   sections, errors grouped by stack with first time seen, verdict as last line, exit code 0/1), reports folder
   `<build folder>\Reports\<mode>\`. Point `../claude/kit/game/README.md` section 5 and `../claude/kit/README.md`
   at it.
2. **Raykit `Harness`** (`../raykit/src/Harness.cs`): parse the flags; `Harness.Run(modes, step)` where a game
   registers modes by name; fixed step; per-frame try/catch that logs exceptions into the report and keeps going
   (stops after a set count); `Report` class writing the kit format; exit code.
3. **Raykit `GameRandom`** (`../raykit/src/GameRandom.cs`): seeded generator with a saveable state (`Seed`,
   `State`, `Restore`), the same helpers `Rng` has (`Range`, `Chance`, `Next`). Note: `System.Random`'s state can't
   be saved; use a small generator whose state is a number (xorshift or PCG, explain it in one line to the owner).
4. **Birb Cube:** `Rng` draws from a `GameRandom`; tool runs seed it from `--seed`; the world saves and restores its
   state (new save field; an old save without it gets a fresh seed; no `FormatVersion` bump needed if missing
   fields load as defaults, check `FromSave`). Check the six files with their own random (`Backdrop`, `Terrain`,
   `RadioSpeaker`, `SeedSounds`, `Tv`, `TvChannels`): world and gameplay move to `Rng`; radio and TV stay unseeded
   and are off in tool runs; looks that must not shift gameplay get a looks-only generator.
5. **Birb Cube modes:** `--wiki-shots` becomes a Harness mode (the old flag keeps working for the build and
   `tools/make-wiki-images.ps1`); new `smoke` mode: new world, run 5 sim minutes with birds arriving, simple checks
   (birds arrived, no NaN positions, no errors), report, quit.
6. **Docs:** `decisions.md` (GameRandom now, the 2026-11-29 line marked as changed), `code-rules.md` randomness
   section, file map rows, CLAUDE.md Commands (`--run smoke`), `../raykit/README.md`.

## Checks (exit test for 0a)
- `BirbCube.exe --run smoke --seed 1` twice: identical reports apart from the date line.
- `--run smoke --seed 2`: a different report.
- `--wiki-shots` and `tools/make-wiki-images.ps1` still work; `Build Birb Cube.bat` passes.
- An old save (copy of the current one) loads, gets a seed, saves, loads again.
- The smoke test in `qa-plan.md` section 3; play a few minutes: nothing feels different.
- Another Raykit game (Dotburg Town) still builds after the Raykit change.

## Version
Minor bump: 5.48.1 to 5.49.0 (a finished feature: tool runs plus saved randomness).

## Then
Phase 0b (input wrapper) in the session after, per `tools-plan.md`.
