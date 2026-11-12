# Birb Cube: Plan

**Status and order live on the Jello board** (`claude/board/birbcube/`, one JSON file per card; open it with `Jello Board.bat`; how Claude uses it: top of `session-log.md`).

**One home per fact.** `vision.md` holds the design (what the game is and does). This doc holds, for open steps only, the build sketch, the questions to ask and the checks, plus the code patterns and the backlog of things you can make. A board card is one line plus its subtasks, pointing here. An idea with no questions worth keeping lives only on its card. When a step is built, cut its section here down to what later steps need. Finished steps and old findings: `claude/archive/`.

**Session start:** `file-map.md`, `session-log.md`, then the board ("Built, needs testing" first, then the top of "Up next"). Thursday afternoons: the de-tangling pass first (`qa-plan.md` section 7).

---

## 1. Goal for this stretch

Turn the table into a physical, hands-on cabin toy, and the world inside into a small, lived-in garden. What's built is in `vision.md` ([Built] tags); what's next is the board.

---

## 2. Patterns to follow in the code

**Everything follows `World.HalfSize`:** random ground points, edge arrivals (`BirdSpawner.SetupEdgeArrival`, at HalfSize + 2), leaving flights, `World.IsInside`, the minimap scale and pan limit, `ViewWindow.JumpTo`, `GroundWear`.

**Anything that sits on the ground goes through `Rock.PushOut` and `Pool.PushOut`**: bird steps (via `BirdMover.OnGround`), seed placed on the ground, feathers, air-arrival targets, sprouts, loaded things. New ground things (critters, a bird bath, trees, player rocks) should too, and stand at `Terrain.HeightAt` (`Terrain.SurfaceAt` over water) instead of Y=0. Seed landing in water sinks (`Food.Land`). Puddles are not obstacles; a new puddle just won't form under a feeder, rock, sprout or heap.

**The pool is one shape written twice:** `Pool.DistanceAt` in C# and `waterDistance` in `hologram.fs` (incl. the `0.9` blend). Change both. The creek is part of the shape (`Pool.Stream` in C#, `streamDistance` and `streamPts` in the shader), so the same rule covers it. Puddles are only roughly the same in both (C# uses plain circles; the shader frays the edge), so a sipping bird stands near, not exactly on, the drawn edge.

**The weather is read, not pushed:** anything that cares asks `Weather.Instance` (`Rain`, `IsRaining`, `GroundWet`, `SpoilFactor`, `Cloud`); birds check `Bird.MindsRain`. Storms (`Storm`) and rainbows (`Rainbow`) follow it; wind and snow should too: a number on `Weather`, a uniform in `RainDrawing.SetWeatherUniforms`, particles in the grain batches in box space.

**A storyteller event** is a `StoryEvent` subclass (`CanFire`, `Weight`, `Start`, `Update` returning false when done, `Drop` for save and load) in one `StoryCategory` (Big, Gift, Small), added to the list in `Storyteller`. `HawkShadow`, `Murmuration` and `Windfall` are the examples. Running events are not saved; they drop cleanly.

**New physical controls get a hand by asking `Hands`:** `Hands.Press`, `Hands.GripKnob` or `Hands.HoldRing` every frame the control is hovered or held, `Hands.Tap` on a quick click. No reaches while the ring turns (`HandsFree` in `FrameInput`).

**A pressable button:** copy the power button. State (`ButtonPush`, a 0-1 press curve) in the owner's Update; the drawing sinks the part by `ButtonPush * PushDepth`; your own click `.wav` with a fallback.

**A new control goes in its `GameEngine` phase:** a room control in `UpdateRoomControls`, a box control in `UpdateScene` or `UpdateBoxClicks`; mouse facts for later phases in `FrameInput`.

**Anything per species reads the `Species` entry** and works for any number of species (its feather tier, critter reactions, LEDs, seasons for migration). Feathers and seed prices are per tier (`FeatherTiers`: Common, Uncommon, Rare; the last tier is the lure tier), not per species, so the purse stays the same size however many species there are.

**A new trait scale:** add the scale and the traits to the enums in `Traits.cs`, an entry in `info` and a place in `stops`, any numbers it needs in `TraitEffects`, and a `ScaleWeight` if it should be rare. Then read the number where the behavior is. Traits that can't be held together go in `Clashes`.

**Changed defaults don't reach an existing settings file:** a new `SimTuning` default shows only after right-clicking its slider (or deleting the `Tuning` block). New fields start at their defaults.

**The feeding numbers (current):** 1-seed piles every 0.5 s held still, one per 0.35 units dragged; natural drops 3.5 a minute (about 5 seed); rotted seed fades; ground seed spoils 2.5x faster in steady rain. A bird eats about 1 seed a meal, hungry about every 70 s. Feathers: a full meal drops one 22% of the time (33% for regulars and named birds, 1.6x again for Open-handed birds). Seed is priced in the feathers of the tier it is for (`SeedStore.TierOf`; `Seeds.JarPrice`: a jar 2, a sack 4 jars, Blue Barley a jar 5). Rarer tiers drop less (`FeatherTier` drop factor 1.0, 0.7, 0.45). Aim: about 1 feather per 4-5 meals and a jar (10 seed) for 2 feathers, so a tier roughly pays for its own food. Still to tune by play (`Seeds.JarPrice`, `SimTuning.FeatherDropChance`, `RegularFeatherBonus` in `Bird.cs`, the tier drop factors in `FeatherTiers.cs`).

---

## 3. Open steps

Each step: questions, build, smoke test (`qa-plan.md` section 3) plus the step's checks, you commit, version +0.01. Sections follow the board's columns and order (synced Nov 8); design is in `vision.md`. Built and cut from here: Thunderstorms (5.29), Rainbows (5.30), World Beautification A to E3 (5.23-5.30); their checks are on the `v523`, `v525` and `v530` cards.

### In progress

#### Feathers: easier to see, hover feedback
Card only (`featerhover`). Look: `WorldDrawer.DrawFeathers`, `Feather.Length/Width`; hover can reuse the nearest-feather pick in `MousePicking`.

#### Chat labels blurry in the hologram
Card only (`labelblur`). Suspected cause: the labels are drawn into the low-resolution hologram texture and then glowed by `post.fs`; the likely fix is drawing them after the post pass. Confirm with a screenshot first.

#### World Beautification: what's left (E5, F)
Built (5.23-5.30): `Terrain` height grid, ground things read the height (`Bird.StandY`, `Terrain.SurfaceAt`), lit floor mesh, ground apron in the Hologram View, pool dip, the creek (`Pool.Stream`, `streamDistance` in `hologram.fs`) with crossing (`BirdMover.Crossing.cs`), seed drifting downstream (`Food.Drift`), the trickle (`CreekSound`), the creek on the minimap, spring stones (`WorldDrawer.DrawSpringStones`).
Built (5.32-5.33, untested, card `v533`): the world is 72x72 (`World.HalfSize` 36, FormatVersion 3; old saves load as they were and are offered New world). A new world's creek runs through the whole land: 25 points in order downstream (`Pool.GrowStream`), its ends 24 past the world's edge, through the middle of a 1.6x bigger pond, 3-4 wide with 2-3 riffles about 2 across (`HopSpan` 2.4, so birds hop them). The upstream half is the one on higher ground. The water surface rises to 0 at the world's edge (`Terrain.WaterLevelAt`) so the creek runs on across the flat apron without a step. Old saves keep their little stream; only they have a spring (`Pool.Spring`, its stones and bubbles).
**Still to come:**
- **E5. Creek behavior at the new size** (after testing `v533`): birds arriving on foot at the edge can walk in over the creek (`BirdSpawner.SetupEdgeArrival` doesn't check for water); sipping and bathing along the much longer banks; the trickle along the full length; check birds still use both halves of the land, since the creek now splits it and only crossings join them.
- **F. Water touches:** reeds or rushes on the banks, lily pads on the pool, a few stepping stones birds stand on to drink. Instanced like grains where possible. Stepping stones are ground things, and the creek crossing must know about them.
**Questions to ask then:** do birds perch on reeds; does a feeder or sprout ever go next to the creek; how many stepping stones, and in the pool, the creek or both; does a bird ever cross the creek on purpose to reach the other half (a home across the water, food it saw).
**Checks:** reeds and pads sit on the bank and the water at any swell, never floating or sunk; birds drink from the stones; crossings still land clear of them; draw ms with every touch on.

#### Recipe birbs
Built (5.26-5.31): `PartKit`, `BirbRecipe` / `Recipes` (JSON in `resources/recipes/`, 9 draft birbs), `RecipeGallery`; kit fixes in 5.31 (Pointed wing, Topknot, Long and Slim body, wing bars, Mask band, collar), Goldplume's gold, Mallow Teal's head and beak. Previews render on this PC with `tools/BirbCheck`.
**Board vs log:** the card's first two open subtasks (kit weak spots; Goldplume, Thornshrike mask, Mallow Teal) match what session 52 says it fixed. Look at the sheets and tick them, or say what's still off.
**Still to come:** finish polishing the drafts, then decide which leave Draft and become game species.
**Questions to ask then:** how many species the game should have; each one's tier, lure seed, tastes and feeders; do recipe species join or replace the built-in ones in `Birds.cs`.
**Checks:** a recipe set to Draft false shows in the Designer list and its birbs release and appear; LEDs, ATTRACTS and the store follow it; the sheets still read at the game's viewing distance, not only close up.

### Built, needs testing

#### 5.32-5.33 Bigger world, creek through the land
Card `v533` (checks there). See World Beautification above.

#### Shareable download for friends
Card `relzip`. Left: check the zip size, test on a PC without the .NET SDK or runtime (cimgui.dll may need the VC++ redistributable), then commit, push and upload to GitHub Releases. The zips in `Birb Cube Release` are 5.17 and 5.23 and the code is at 5.31, so make a fresh one after committing.

### Up next

#### Player-placed rocks
Card `playerrocks`. Rocks already save; birds, food, the pool, the creek and the lush ring must respect new ones. New rocks follow the gap rule from session 54: touching another rock, or at least `Rock.PassableGap` (0.5) away, so no bird traps.
**Questions to ask then:** the control (in the world, as the project prefers, or an ImGui stand-in first); moving and removing; limits (how many, which sizes, not in water or on a feeder); does it cost feathers; does a rock on a slope settle into the terrain.
**Checks:** a placed rock saves and loads; nothing walks or rests inside it; seed rolls off; no rock in water or on a feeder; birds don't jitter in a new gap; perching and roosting work on it.

#### Step 11: Storyteller, more events
Built (5.22): the pacer, Hawk's Shadow, Murmuration, Windfall, bird records on the card, Tab panel fire buttons.
**Still to come:** Rare visitor (a species that only comes under conditions such as dawn in winter; per-species conditions on `Species`, builds on the lure and seen set), Lost fledgling (needs a young-bird behavior; collected later by a regular of its kind, only while one is away), Gilded Hour (a light effect plus extra feathers, sized by the birds present), Squabble (with 12b). Later: the migration stopover (reuse `Murmuration`) and the DJ dance party. No critter events until Step 14 is decided.
**Questions to ask then:** the conditions for each rare visitor; what a fledgling looks like and does while alone; how golden the Gilded Hour gets inside the style rule, and how many extra feathers (and of which tier); which of these earn a line in a bird's record.
**Checks:** each new event fires from its Tab button, ends cleanly and drops cleanly on save and load; events still never clump; sizes follow what's in the garden, not feathers held.

#### De-tangling pass (weekly)
Card only. Date and watch list: `qa-plan.md` section 7.

#### Medieval flair pass
Decided Nov 3: small passes, cheapest first, never all at once. Rules: `vision.md`, Flavor.
**Pass 1 (strings only):** a name for the creek, and where the pool and creek names show. Already done: the weather words (Fair skies, Gathering, Mizzling, Showers, Downpour, Mending, Thunderstorm; confirmed Nov 8) and the pool's name, the Wellspring (`Pool.HouseName`). The name came with the old spring-fed stream; new worlds have no spring, so ask whether it still fits.
**Pass 2:** shop wording (a house-style unit for a jar and a sack, a title for the ledger panel).
**Pass 3:** species heraldry, the one that changes how the game feels: a device per species on the minimap dots and the bird card (`MiniMap.cs`, `Hud.cs`; the pedestal LEDs go with the Halo Puck), a field on `Species` for Designer and recipe species. Feather counts and seed prices went per tier in 5.26-5.30, so the HUD feather grid and the shelves may not carry devices any more; ask. A session by itself.
**Pass 4:** canonical hours on the day dial, once the dial exists.
**Questions to ask then (pass 1):** the creek's name (Claude drafts, you edit); whether the Wellspring still fits a pond with no spring; where the creek's name shows (the pool's already shows on the bird card and in the log; the minimap is another place).
**Checks:** the HUD word still fits its slot; the words still read in order as a spell builds and clears; nothing the player acts on got flavored; the names appear wherever the plain word did.

#### Step 12: Personality, the rest
Built scales (eleven): Nerve, Appetite, Roaming, Voice, Hours, Weather (Rain-proud), Bathing (Dabbler), Perching (Watchman), Taste (Particular), Loyalty (Oath-keeper), Giving (Open-handed). The last four are rare one-trait scales (`ScaleWeight` 0.2); no species lean any of them yet, so a species could be given leans in `Birds.cs` if one should feel more watchful or generous. Claude drafts trait names and effects, you edit them.

**Traits not built yet (draft, names in the house style):**

| Trait | Kind | What it nudges |
|---|---|---|
| Flock-kin / Loner | Pair | Flocking pull; settles its home near other birds or away. |
| Quarrelsome | One-off, 12b | Shoos others off a perch or pile; sulks on a rock when it loses. |

**12b: Social** (the board card). Quarrelsome birds shoo others off perches and piles; the loser sulks on a rock; Nerve decides who gives way (shared with the Squabble event). Flock-kin birds follow a neighbor of their kind for a while; Loners keep their distance.

#### Halo Puck and control deck
Card `halopuck`. Design and the Nov 8 decision: `vision.md` (The hologram volume). Concept sheets (C2 is the chosen one): https://claude.ai/artifact/3s61gbdBi4Gbco1XsHyeFE. Three steps, each built, tested and committed on its own: 1 the puck and the floating ring, 2 the control deck, 3 the day dial on the deck.

**Step 1a: give the pedestal its own size (no visible change).** Today `ViewWindow.HalfSize` (7.2) does two jobs: it is the pedestal's radius, and the cube is sized as a share of it (`HalfWidth = HalfSize * CubeScale`, and `CubeScale` is the player's Width slider in the Tab panel, saved as `Settings.CubeWidth`). Keep `HalfSize` as the cube's reference so the slider and saved settings mean exactly what they did, and fix its comment. Give `Pedestal` its own size constant and point every pedestal-shaped use at it instead of `view.HalfSize`: `Pedestal.BuildBody`, `LensSpot`, `WellRadius`, `LogoFace`, `RingTop`, `RayHitsLogo`, `Draw`; `Rocker` (`SurfaceShare` times `view.HalfSize`, lines 87 and 196); the table shadow (`HologramRenderer` passes `view.HalfSize` to `Backdrop.Draw` as `pedestalRadius`). The constant starts at 7.2, so nothing moves. A small diff that makes 1b readable.

**Step 1b: the puck and the floating ring.** First-guess sizes (tune by eye): the puck is 1.5 in radius, from the tabletop (`Backdrop.TableY` -2.7) up to about -1.45, with a brass foot band and a rounded top edge (one `LatheMesh` profile). The emitter sits on top in a short brass housing; `LensSpot` moves there. The ring floats where today's ring is (`LipSplit` to `LipTop`, -0.25 to 0) as its own lathe ring. Its radius follows the cube, about 0.91 of `view.HalfWidth` (4.6 at the default width), so the Width slider can never make the cube narrower than the ring.
- **Kept, re-placed:** the logo plate and power button (`DrawLogoPlate`, `DrawLogo`, `PushDepth`) on the puck front; the ring's notches, compass letters and build name (`RenderNotches`, `RenderTop`, `DrawBezelMarkings`, `DrawTopRing`), still turning with `ringYaw`.
- **Removed:** the cabinet (plinth, body, band, well, the 18 buttons: `DrawButtons`), the species LEDs (`LedSpot`, `DrawLedRims`, `DrawLedBulbs`, `DrawLedHalos`, the `LedsPerRow` block), the FEATHERS window. Pedestal.cs should shrink a lot.
- **Temporary homes until step 2:** the rocker sits on the puck front above the logo, as it sits above the logo today (`Rocker.CenterY` and its radius come from `Pedestal`). The BIRBS window is left out for one step. Both are confirmed before building (questions below).
- **Lights:** the lens light in `room.fs` only reaches inside `wellRadius`; with no well, set that reach to light the puck's top and the ring's underside. Add a faint glow under the ring while the projector is on (the maglev reason it floats); a slight bob is optional.
- **Beams:** `FieldEdges.DrawProjection` draws from `LensSpot` to the cube's floor corners and relies on the well's front wall to hide the part inside; now the whole beam shows from the emitter up. The beams fan wider and flatter; if they look too flat, try raising the emitter before touching `HoloCamera.HoloLift`.
- **Hands:** `Hands` holds the ring through `Pedestal.RingTop`, which now uses the ring's radius (4.6, not 7.36); check the resting pose still reads. The power press goes through `LogoFace`, which moves with the puck.
- **Bookkeeping:** `Pedestal.cs` header and the `HologramRenderer` header if passes change; the file map entries for `Pedestal.cs`, `Rocker.cs`, `ViewWindow.cs`, and the tuning index ("Pedestal looks", "Beams, well, lens", "Cube and pedestal size"); vision tags; version +0.01.
- **Size:** 1b rewrites most of `Pedestal.cs` (622 lines). Expect a diff larger than a few minutes' read, mostly deletions; split off the lights and beams as 1c if it runs long.

**Questions to ask then (1b):** the rocker on the puck until step 2, or straight onto a plain stand-in deck; the BIRBS window gone for one step, or briefly on the puck; whether the ring bobs; whether the walnut of the puck matches the radio's walnut or keeps the cabinet's darker wood.

**Checks (1a):** nothing in the room moved; the Width slider still resizes the cube; ring, logo and rocker click and the hands land as before.
**Checks (1b):** cube size and position on screen unchanged at default width and at both ends of the Width slider; the ring stays inside the cube's edges at every width; beams meet the cube's floor corners from the emitter; the logo powers the box on and off and the hand presses it; the rocker clicks over and the hand presses it; the hand rests on the ring and slides with it both ways; compass letters and build name read and turn with the birds and the store; the Hologram View grows out and back cleanly; the "Projector base" checkbox still hides it all; the default room view frames well and the empty table under the cube doesn't look bare; the table shadow fits the puck.

**Step 2: the control deck (sketch).** A new `ControlDeck.cs` (not `Console`, which clashes with `System.Console`) like `Radio.cs`: shape, mouse input, drawing, `HandTarget`. The rocker moves onto its sloped face (Rocker today wraps around a round band; it needs a flat mounting), the BIRBS window returns there. A short cord to the puck. Its own room control in `UpdateRoomControls`.
**Step 3: the day dial (sketch).** On the deck's right, about 2.2 wide: a scrolling texture behind the glass plus a fixed pointer. The HUD clock stays until the dial reads well on its own. **Questions to ask then:** does the weather show on it (clouds on the band, a rain glyph); canonical hours as marks along its edge (flair pass 4).

#### Zoom up to the glass
Card `glasszoom`. Design: `vision.md` (Camera and controls). Today `HoloCamera` zooms the room view between `MinDistance` 18 and `MaxDistance` 32.5 (default 29) and the wheel moves `Distance`; `LeanIn()` eases it to the closest. The puck is much smaller than the old cabinet, so the camera can go in a lot closer, past the deck, for a nice look at the cube; the Hologram View stays beyond that as the most immersive step.
- **Sketch:** lower `MinDistance` a lot (first guess around 8 to 10, tune by eye) and let the camera tilt and aim as it comes in so the cube's floor stays centered. Check near-clip so the cube's walls and the deck don't cut off, that the wheel zoom (`MousePicking`, the box's turn, the minimap and pouring) still works at the new distances, and that the Hologram View's dive starts cleanly from the closest zoom (it grows out from the box's own position, `HoloCamera.Growth`).
- **Things that need a look at close range:** the cube's edges, curtain and beams at close range; labels and name tags (`WorldDrawer`) which are sized by camera distance; the hologram's render scale (`EnsureTargetSize`) so the picture isn't soft; the brass ring and puck, which leave the frame.
- **Questions to ask then:** how close (the cube fills the screen, or the camera stops short of the glass); whether the deck stays reachable (zoom out to use it, or a key for the power and the rocker); whether the double-click to enter the Hologram View still starts from any zoom; whether hands appear at all up close.
- **Checks:** zoom from the widest to the closest and back with no jump; the cube is never clipped by the camera; birds are clickable at every distance; the double-click into the Hologram View and back out from the closest zoom; the minimap and pouring still land where the mouse is.

#### Step 14: Critters
After feathers, since critters go after seed and feeders. Small animals that come out of the fog, poke around, eat and leave, simulated like birds.
**Questions to ask:** which critters and their names; do they steal from feeders or only eat ground seed; do birds react (scatter, keep distance); clickable and nameable; in the Bird Log; Designer-built or simple shapes; do they wear grass, climb rocks or trees, join events, eat sprouts, drink at the pool, creek or puddles (and go through `Pool.PushOut`); how they take the rain and storms; needs like the birds'. Likely a shared base with birds or a separate `Critter` with its own mover; decide then.

### Ideas (not scheduled)

Card only, nothing worth keeping here yet: Step 13c (bird bath and comfort items), Step 12c (mood), Birb Builder sockets, More bird animation, More garden, Bonds and the chronicle, Forest ambience at night. The speed pass: section 4. Things you can make: the backlog at the end.


#### Weather: wind and snow
Two cards (Wind, Snow). Same pattern as storms: a number on `Weather`, a uniform in `RainDrawing.SetWeatherUniforms`, particles in the grain batches.
**Questions to ask then:** which first; does snow replace rain in winter; which traits react (a cold-hardy trait, or Frostcrests leaning to it); does wind move the rain streaks and the creek's glints; snow on the pool, creek and puddles; whether a forecast ever shows in the room (a barometer was offered, not picked).
**Checks:** particles stay inside the cube and fade at the fog; seed spoil and drift change with the weather; weather survives save and load; draw ms with snow on.

#### Trees
Perching and roosting now live in `BirdMover.Rocks.cs` (242 lines, split out in session 54); tree perches go next to them or in a `BirdMover.Trees.cs` of their own.
**Build sketch:** a `Tree` entity (growth 0-1, saved), placed per new world clear of the pool, creek, rocks and feeders, standing at `Terrain.HeightAt`, maybe sprouting in lush ground over time. Drawn from simple shapes through the hologram shader (trunk and a few canopy lumps, sway in wind later). Perch spots on branches like feeder perches (`TakePerch`); roosting picks a tree before the ground; storms send birds under the canopy. Trees go through the ground push-out like rocks. The Watchman trait (sits long and often on rocks) should like trees too.
**Questions to ask then:** how many per world and how long to full size; can they die or be removed; do new ones ever seed themselves; fruit or berries as food; do they fade like birds near the cube's walls (tall things show the fog's edge more); do they shade the ground or slow grass wear.
**Checks:** never taller than about half the cube; perches fill and free cleanly; roosting in trees at night; growth survives save and load; no tree in water or on a rock; trunks sit on slopes without floating; draw ms with full-grown trees.

#### Migration
**Build sketch:** a `Seasons` field on `Species` (built-in entries in `Birds.cs`, Designer and recipe species in their files and the Designer's species editor); `Species.CanAppear` checks the season; regulars of an out-of-season species stay away until it's back. The stopover: a `StoryEvent` close to `Murmuration` (reuse it), a flock of 8-15 of one species that flies in, eats, and leaves together within a few minutes.
**Questions to ask then:** which built-in species migrate and when; does a migrant's last bird say goodbye in the chat; are flocks a species of their own (only seen passing) or one you can also get as a resident; does a stopover show out of view (logged); does it count as "seen" for rare species.
**Checks:** out-of-season species never arrive; regulars come back when their season does; the flock arrives and leaves together; seasons survive save and load; the Designer saves and loads the seasons.

#### Species randomizer
After the pieces above, so a random species can be seasonal and use trees and the creek. The recipe engine (`PartKit`, `BirbRecipe`) is now the natural output: a random species is a random recipe.
**Build sketch:** a generator that writes a recipe (parts from `PartKit`, colors, markings) plus the species fields (name, size, a feather tier from `FeatherTiers` with a lure for the last tier, tastes, feeders, leans, voice borrowed at a random pitch, seasons), saved like any recipe or Designer species. Names from house-style word parts (a color or quality plus a bird word: Ember-, Dusk-, Gild-, Rime-, -wing, -crest, -finch, -dove).
**Questions to ask then:** where it's triggered (a Designer button, a new world, a rare stranger arriving in the garden); does a random species stay forever or visit once; the name word lists; how far looks can stray from the built-in shapes; can it produce rare-tier species.
**Checks:** every random species loads, saves and shows in the LEDs and ATTRACTS; names never repeat an existing species; deleting its file removes it cleanly like any Designer species; BirbCheck sheets of a batch look like birds.

#### DJ dance party
A `StoryEvent` (Big).
**Questions to ask then:** needs the radio on and follows its beat, or brings its own tune; who the DJs are (special one-off visitors, species of their own, or ordinary birds given the part) and what they look like (decks on a rock? on a tree branch?); how rare; which birds join (a trait?); the dance poses in `BirbAnimator.cs`; how it differs from the everyday radio dance; a house-style name for the event.
**Checks:** no strobing or hard pulses (the style rule and the lightning Settings switch both apply); everyone settles back cleanly after; the event drops cleanly on save and load.

---

## 4. Speed

Baseline at 4.77: 60 FPS (vsync), 16.7 ms frame, 0.07 ms update. The cost is drawing, not simulation. Still open:
- Room shapes are separate draws per box; fine for now. The hands add a few dozen draws while on screen.
- Small: LINQ in `BirdSpawner.cs` and `BucketPanel.cs`. Not worth touching yet.
- The Hologram View draws birds, seed and rain in the misty margin too (up to 4x rain drops). Measure draw ms there and with lots of seed down.
- Each feather on the ground is 2 model draws; a garden full of feathers (long Feather lasts setting, lots of birds, Open-handed birds) is worth a measure.
- Snow should go in the grain batches like rain. Trees are new model draws; measure with all of them full-grown.

**When:** one focused pass before the walk-around cabin (open: WASD pans the window and would clash with walking).

## 5. Testing

- Smoke test after every step (`qa-plan.md` section 3), plus the step's checks (subtasks on its board card).
- Compare speed numbers in a Release build ("Build Birb Cube.bat").
- Compile checks: `dotnet build`. Headless screenshots (`tools/ShotDriver/README.md`) need a Linux workspace with xvfb, not available on this PC.

## 6. Keeping token use down

- One feature per conversation; start fresh rather than continuing a long thread.
- Start each session with the file map, the log and the board; open only the files the step needs.
- Answer known clarifying questions in your first message.
- Do number tuning yourself: changing a constant and rebuilding costs nothing.
- New looks for existing species cost no tokens: make them in the Designer and Release into the Cube.
- Keep the docs lean: one home per fact (top of this doc), the log gets 1-2 lines per session, the file map describes only the current code.

---

## Backlog: what you can contribute (no code needed)
- **Birb part models:** `PartLibrary.cs` loads every `.glb` in `resources/parts/` (create the folder). Blender rules: origin at the joint; grow up along +Z; about 2 units tall, width and depth -1 to 1; low poly; one white or light gray material; apply transforms; export glTF Binary, selected objects only, +Y Up. Name as `slot_style` (`beak_hooked`, `crest_fan`, `wing_round`...). Good first set: 3 beaks, 3 crests, 2 tails, 2 wings. Test: drop it in, build, press B, pick it in the Mesh dropdown.
- **Birb designs and species** in the Designer (in a Release copy they save to that copy's `resources/`, so copy them back). Give eye parts the Eye role so they blink.
- **Names and writing:** `Birds.cs` (incl. feather names), `Seeds.cs`, `ChatMessages.cs`, `Shopkeeper.cs`, `SeedStore.cs`, trait names and flavor lines in `Traits.cs`, the weather words in `Weather.Word`; critter names (Step 14), event names (Step 11), comfort item names (Step 13c), a name for the creek, word parts for the species randomizer.
- **Tuning numbers:** most live in the tools panel; the rest are listed in the file map's "Where to find things".
- **Reference footage:** cardinals, doves and finches at a feeder; squirrels and chipmunks around one; birds drinking and bathing; birds hunched in the rain; birds in a passing flock.
- **Sounds:** a real rain loop to replace `rain.wav`; real feather sounds to replace `feather_land.wav` and `feather_pickup.wav`; thunder (far rolls and closer cracks); a stream trickle; wind ambience for later; a night forest recording (its own card); music for the radio (`Radio/`); real sips and splashes (`sip_1.wav`, `splash_1.wav`... any count); Designer species calls (`call_<key>_N.wav`). The unused coin sounds are kept for a later use.
- **Hand, rock, tree and radio models** in Blender (hands would need loading code).
