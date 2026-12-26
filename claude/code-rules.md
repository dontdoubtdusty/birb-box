# Birb Cube: code rules

Patterns the code follows. Read the ones that touch your change before writing it. Moved here from the old plan's
section 2 on 2026-11-29 (the rest of that plan is `archive/next-session-plan-2026-11-09.md`).

**Everything follows `World.HalfSize`:** random ground points, edge arrivals (`BirdSpawner.SetupEdgeArrival`, at HalfSize + 2), leaving flights, `World.IsInside`, the minimap scale and pan limit, `ViewWindow.JumpTo`, `GroundWear`.

**Anything that sits on the ground goes through `Rock.PushOut` and `Pool.PushOut`**: bird steps (via `BirdMover.OnGround`), seed placed on the ground, feathers, air-arrival targets, sprouts, loaded things. New ground things (critters, a bird bath, trees, player rocks) should too, and stand at `Terrain.HeightAt` (`Terrain.SurfaceAt` over water) instead of Y=0. Seed landing in water sinks (`Food.Land`). Puddles are not obstacles; a new puddle just won't form under a feeder, rock, sprout or heap.

**Birds are solid to each other (5.87.1):** `BirdMover.KeepApart` runs after every sim step and moves overlapping birds on the ground apart by their real bodies (`Bird.Body`, `BirdBody.cs`). A new place where birds land goes through `ClearOfBirds`; a new thing they sit on needs its own free-place check (as `Feeder.FreeSide` and `SpotOnTop` do), because birds off the ground are not moved. Check with `--run crowd`.

**The pool is one shape written twice:** `Pool.DistanceAt` in C# and `waterDistance` in `hologram.fs` (incl. the `0.9` blend). Change both. The creek is part of the shape (`Pool.Stream` in C#, `streamDistance` and `streamPts` in the shader), so the same rule covers it. Puddles are only roughly the same in both (C# uses plain circles; the shader frays the edge), so a sipping bird stands near, not exactly on, the drawn edge.

**The weather is read, not pushed:** anything that cares asks `Weather.Instance` (`Rain`, `IsRaining`, `GroundWet`, `SpoilFactor`, `Cloud`, `Wind`); birds check `Bird.MindsRain`. Storms (`Storm`) and rainbows (`Rainbow`) follow it; wind and snow should too: a number on `Weather`, a uniform in `RainDrawing.SetWeatherUniforms`, particles in the grain batches in box space.

**A storyteller event** is a `StoryEvent` subclass (`CanFire`, `Weight`, `Start`, `Update` returning false when done, `Drop` for save and load) in one `StoryCategory` (Big, Gift, Small), added to the list in `Storyteller`. `HawkShadow` and `Windfall` are the examples. Running events are not saved; they drop cleanly.

**New physical controls get a hand by asking `Hands`:** `Hands.Press`, `Hands.GripKnob` or `Hands.HoldRing` every frame the control is hovered or held, `Hands.Tap` on a quick click. No reaches while the ring turns (`HandsFree` in `FrameInput`).

**A pressable button:** copy the power button. State (`ButtonPush`, a 0-1 press curve) in the owner's Update; the drawing sinks the part by `ButtonPush * PushDepth`; your own click `.wav` with a fallback.

**A new control goes in its `GameEngine` phase:** a room control in `UpdateRoomControls`, a box control in `UpdateScene` or `UpdateBoxClicks`; mouse facts for later phases in `FrameInput`.

**Anything per species reads the `Species` entry** and works for any number of species (its feather tier, critter reactions, seasons for migration). Feathers and seed prices are per tier (`FeatherTiers`: Common, Uncommon, Rare; the last tier is the lure tier), not per species, so the purse stays the same size however many species there are.

**A new trait scale:** add the scale and the traits to the enums in `Traits.cs`, an entry in `info` and a place in `stops`, any numbers it needs in `TraitEffects`, and a `ScaleWeight` if it should be rare. Then read the number where the behavior is. Traits that can't be held together go in `Clashes`.

**Changed defaults don't reach an existing settings file:** a new `SimTuning` default shows only after right-clicking its slider (or deleting the `Tuning` block). New fields start at their defaults.

**Gameplay randomness (changed 2026-12-10, `decisions.md`):** gameplay and world code draws from `Rng.Range` / `Chance` / `Next`, which use one seeded `GameRandom` (Birb Engine) saved with the world (`SaveData.Random`; a new world seeds it, an old save gets a fresh seed). Never `Random.Shared` or raylib's `GetRandomValue` in gameplay. Main thread and the game's update only. Sound, music, the radio, the TV and looks that must not shift the sequence use `Rng.Loose` (unseeded, any thread); fixed-seed generators for made sounds and the backdrop stay as they are. A new roll goes at the end of an existing sequence where it can, so it changes as little as possible after it. Tool runs (`--run smoke --seed n`) repeat exactly because of this: a new `Random.Shared` in gameplay breaks that.

**Input and time come from Birb Engine `Input` (2026-12-11, tools plan Phase 0b):** keys, mouse, typed characters, frame time and any clock that changes what happens are read through `Input.IsKeyPressed`, `Input.GetMousePosition`, `Input.GetFrameTime`, `Input.GetTime` and the rest, never straight from Raylib. That is what lets `--run replay` play a recording back exactly and lets tool runs ignore the real mouse. A new `Raylib.IsKeyPressed` or `Raylib.GetFrameTime` in game code silently breaks replays. Looks that animate (shader time, blinking, the TV static) read `Input.GetTime` too since 5.51.0, so `--run shots` gives the same pixels every run; `Raylib.GetTime` stays only in `FramePacing` and `SeedSounds` (sound timing), and the Tab panel's FPS line shows the real frame time on purpose. World rolls that depend on the seed happen in a reset after the seed is set (as `Weather.Reset` does for the wind), never in a field initializer or constructor that runs before it. ImGui goes through `ImGuiHost.Begin`/`End`, which feeds it from `Input`.

**Saves:** bump `SaveGame.FormatVersion` on a breaking layout change, keep a real save of the old format in `tests/saves/`, and run `--run load-check` after any save change (`LoadCheck.cs`: locked, broken and partly unknown files; `--save <file>` for a copy of a real save). Files the player can't lose go through `SafeFile` and `KnownNames`; an enum that says what a thing is goes in `KnownNames.Kinds`. Old saves load as they were; never refuse one.

**The feeding numbers (current at Nov 9; check the code before relying on one):** 1-seed piles every 0.5 s held still, one per 0.35 units dragged; natural drops 3.5 a minute (about 5 seed); rotted seed fades; ground seed spoils 2.5x faster in steady rain. A bird eats about 1 seed a meal, hungry about every 70 s. Feathers: a full meal drops one 22% of the time (33% for regulars and named birds, 1.6x again for Open-handed birds). Seed is priced in the feathers of the tier it is for (`SeedStore.TierOf`; `Seeds.JarPrice`: a jar 2, a sack 4 jars, Blue Barley a jar 5). Rarer tiers drop less (`FeatherTier` drop factor 1.0, 0.7, 0.45). Aim: about 1 feather per 4-5 meals and a jar (10 seed) for 2 feathers, so a tier roughly pays for its own food. Still to tune by play (`Seeds.JarPrice`, `SimTuning.FeatherDropChance`, `RegularFeatherBonus` in `Bird.cs`, the tier drop factors in `FeatherTiers.cs`).
