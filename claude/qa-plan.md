# Birb Cube QA Action Plan

The goal: every change is small, tested, and saved, so you can always step back to the last version that worked. What's waiting to be tested is on the task board ("Needs testing" in `claude/board.md`).

Section numbers stay fixed because other docs and cards point at them (section 3 is the smoke test, section 7 the de-tangling pass). The git basics, the change loop and the code reading order (old sections 1, 2 and 8) are in `claude/archive/docs-cut-2026-11-05.md`.

---

## 3. Smoke test (about 2 minutes, after every change)

Run the game and check:

- [ ] Launches without a crash message box (no new `crash.txt`); the last save and settings come back
- [ ] Click the logo: it presses in with a click, then the box powers up (lens, beams, cube rises)
- [ ] Drag sideways on the box: the contents turn with the ring, a hand rests on the ring. Drag up/down: the camera tilts
- [ ] Mouse wheel zooms in and out, including leaning in to the glass and back out
- [ ] WASD pans the view window; panning stops at the world's edge
- [ ] Clicking the minimap jumps the window there
- [ ] Birds wander in and out through the fog. None pop in or out in plain view
- [ ] Pour seed (hold right mouse): it lands where the cursor is, including after panning; holding still grows one heap, dragging leaves a trail
- [ ] Birds notice food and eat it; the bucket's ATTRACTS list names the birds its seed calls
- [ ] The pool is there (and on the minimap); birds walk around it, and now and then one sips or bathes
- [ ] Tab panel, Weather, Rain: clouds gather and the light dims, rain falls, the HUD says Rain; Clear up brings the light back
- [ ] Clicking a bird selects it: its card shows the Food, Water and Rest bars and its 2-3 standout traits (hold Left Alt for all eleven), all fitting; double-clicking a bird follows it; name tags are readable
- [ ] Clicking a feeder selects it; Move on its card lets you set it down somewhere else
- [ ] A fed bird drops a feather (or use the Tab panel's "+10 of each feather"); clicking a feather picks it up: the HUD grid and the pedestal's FEATHERS total go up
- [ ] Double-click empty box: the camera dives in to stand in the garden (columns slide away and peek back near an edge); double-click again: back to the room view as it was
- [ ] Press the rocker: the scene fogs over to the store and back
- [ ] Buying a seed spends feathers, and the HUD counts and the pedestal total update
- [ ] Radio: power on, tune, change volume; a hand reaches each control; clicking the dial opens the station finder
- [ ] F toggles fullscreen and back; F9 saves a screenshot (a line in the Bird Log)
- [ ] P, 1/2/3 and -/+ change the speed, and the right speed button lights
- [ ] Pause menu (Esc) opens and closes; Settings changes stick after a restart
- [ ] (Shelved 2026-12-22, skip) Birb Designer opens, edits, saves, and loads a birb (its preview stays clear and bright, even in rain); its Species dropdown lists every species
- [ ] Game closes cleanly

Anything that fails goes in the bug log (section 6) before you fix it. If it's broken and you can't fix it in about 20 minutes, discard changes and try a smaller step.

---

## 4. Full test (before bumping the version number)

Everything in the smoke test, plus the edge cases where bugs like to hide:

- [ ] Pan to each world edge and corner at every zoom. The view never shows past the world
- [ ] Throw food at the very edge of the cube, into the fog, onto a rock (it rolls off), and into the pool (it sinks with a ripple)
- [ ] Click a UI panel that overlaps the hologram. Does the click leak through and throw food?
- [ ] Select a bird, then let it walk out of view. Does the selection break?
- [ ] Select a bathing bird: the ring and its name tag look right while it's low in the water
- [ ] Try to set a feeder down at the water's edge: "Too close to the water."
- [ ] Press the rocker or the logo during a start-up or scene change. Nothing doubles up
- [ ] Open the Designer (B) from the store: the box fogs back to the birds and the rocker follows. Open it from inside the Hologram View: the view closes first
- [ ] Inside the Hologram View: turn all the way round and look straight down (no wall or corner line), pan to the world's edge (grass fades out, nothing beyond), try night and rain, watch draw ms
- [ ] Lots of birds: does it slow down? (FPS, update ms and draw ms in the Tab panel)
- [ ] Lots of seed down: draw ms stays about the same (grains are drawn in two batches)
- [ ] Lots of feathers down (raise "Feather lasts"): draw ms stays reasonable; feathers never rest on a rock or in the pool, and fade away if left
- [ ] Steady rain at every zoom: streaks fade at the walls and ceiling, splash on the ground but not the water, no thick columns near the eye in the Hologram View, draw ms barely moves
- [ ] Rain at night: the streaks still read and the haze stays dark, not gray
- [ ] Puddles: with worn dirt about (or Soak the ground during rain), puddles form there, birds sip at them, and they shrink after the rain; none under a feeder, rock or seed heap
- [ ] In rain: most birds hunch and none start a bath; a Rain-proud bird stands tall; the rain sound follows the Birds volume and goes quiet in the store and with the power off
- [ ] Needs: in the afternoon birds nap and get up; a thirsty bird far from the pool flies over and drinks until full; Night Owls sleep by day; no bird leaves "parched" or "worn out" in normal play
- [ ] Every species: Blue Barley brings a Frostcrest, a tube feeder turns doves away, each species' call plays, its pedestal LED lights while one is in view, and its feathers have their own name and HUD dot
- [ ] Storyteller: each Tab panel fire button runs its event, birds go back to normal after, and an event running at save time is dropped cleanly on load
- [ ] Resize the window, minimize it, Alt-Tab away and back, toggle fullscreen (both types)
- [ ] Leave it running 10+ minutes. Still smooth? Do birds bunch up or vanish? Do sprouts come up, get pecked and die back? Does anyone get stuck at the pool's edge or a puddle?
- [ ] Quit and relaunch: birds (traits, names, looks, needs, naps, records), rocks, the pool, feeders, seed heaps, sprouts, feather counts, loose feathers, the view and the weather come back the same; a bird that was bathing is on the shore; the next new bird of a kind gets the next number
- [ ] Designer: save with a long name, an odd name, overwrite an existing birb
- [ ] Spend all your feathers and try to buy something (a refusal in the log, nothing goes negative)
- [ ] Release copy ("Build Birb Cube.bat"): starts from the Desktop shortcut, saves next to `BirbCube.exe`, the radio finds its music, the rain sound plays

Then: commit, add a tag with the new version number, push.

---

## 6. Bug log

For each bug: **Version**, **What I did**, **What happened**, **What I expected**, **Status** (open / fixed in ___). If you can't make it happen again on purpose, write it down anyway and mark it "random."

### Open bugs

None.

### Fixed

**B3. Wiki pictures "hawk" and "murmuration" failed for some seeds** (tool run, not gameplay; seen 5.50.0 to 5.65.0, fixed in 5.66.0). Cause: the events centered on a random spot, not always in view, and the murmuration waited on the hawk's stragglers. Fix: `Storyteller.Fire` takes a spot and `WikiShots` passes the middle of the view; the hawk ends sooner (`GiveUpAfter` 120 s). Seeds 1, 4 and 1552426275: 0 of 3 passed on 5.65.0, 3 of 3 after.

**B2. Rain streaks near the camera are tall, thick columns in the Hologram View** (since 4.97; fixed in 5.07, confirmed Oct 31). Drops live in box space at full size, so standing inside put some a few tenths of a unit from the eye. Fix: `RainDrawing.cs` shrinks drops closer than `NearSizeCap` and makes them vanish by `NearVanish`.

**B1. Starfield drift stutters** (4.82-4.83; fixed in 4.84, confirmed Oct 29). Fix: `FramePacing.cs`, vsync alone paces frames (a 60 FPS timer on top drifted against it). **If it comes back:** `Backdrop.SkySlid`, `SpaceView.Draw` and the star sizes in `sky.fs`, the slow-frame count in the Tab panel.

---

## 7. Code-health check (the de-tangling pass, Thursday afternoons)

Once a week, Thursday afternoon after the token reset. Full passes so far: session 2 (4.42) and session 21 (Oct 29). Session 44 (Nov 5) did only the `BirdMover.cs` split; session 96 (Dec 24) split `Bird.cs`, `GameEngine.cs` and `CheckShots.cs`. **Next: Thursday, Dec 31, `Hud.cs` first.** This section is the only watch list and the one home for the next date; keep it current.

**Warning signs:**
- A file you can't describe in one sentence
- A file that both updates logic and draws (the project rule is to keep these apart)
- The same chunk of code copy-pasted in two places
- Changing one thing keeps breaking something unrelated
- Over roughly 400 lines is worth a look, but length alone isn't a reason to split. A long file with one job is fine.

**The exercise:** one sentence per file saying what it's responsible for. Any file that needs "and" more than once is a candidate to split.

**Watch list (line counts Dec 24, at 5.82.1):**
- `Hud.cs` (761): **first at the next pass.** Grew from 562 with the bird card's tips. Written off as a stand-in in November, but it is still here: the bird card and the clock dial could each be a partial-class file.
- `GameEngine.cs` (787): split again Dec 24 (`GameEngine.Clicks.cs`, `GameEngine.Drawing.cs`). If it climbs back past 850, the start-up and tool-run part (`Run`, `RunTool`, `Load`, `WarmUp`) goes next.
- `ChatMessages.cs` (711, was 490): chat lines, name tags, sleep z's, sparkles and hearts. The z's and marks are the easiest to move out.
- `PauseMenu.cs` (649): new here; the Hands page is a job of its own.
- `Food.cs` (596), `HologramRenderer.cs` (587), `UIHandler.cs` (547), `BirdSpawner.cs` (539), `SaveGame.cs` (506): one job each for now; watch them.
- `CheckShots.cs` (659) and `CheckShots.Garden.cs` (574): split Dec 24. Long lists of scenes, one job each.
- `BirdMover.cs` (576), `Bird.cs` (538): split; fine now.
- `WebStations.cs` (535) and `RadioPlayer.cs` (557): check whether the saved-stations part of `WebStations` is its own job.

**Long but one job (left whole on purpose):** `Tv.cs` (760), `StoreRenderer.cs` (518), `Backdrop.cs` (495), `Radio.cs` (484), `Hands.cs` (422), `BirbAnimator.cs` (413).
**Shelved (don't split):** `BirbDesigner.cs` (746), see card `designershelf`.
**Stand-in (to be replaced by in-world controls):** `BucketPanel.cs` (508).

Always commit before a de-tangling pass. Restructuring should change zero behavior, so the smoke test should pass the same afterward.

**Proving a split changed nothing (Dec 24):** compare every line, then run smoke, playtest seeds 1 to 4 and all shots scenes on both builds with the same seed: the reports match apart from line 2, and `shot-diff.js` calls the pictures the same except `tofu-note-*` and `text-large-tools`, which differ by up to 0.3% between two runs of one build too. Earlier way (`BirdMover`, Nov 5): compare every line of the old file against the new files (only the class line, `using`, header comments and braces should differ), compile with `dotnet build`, run the smoke test (or `tools/ShotDriver/scripts/tour.txt` where a Linux workspace is available), and for behavior code run a short script that raises the relevant chances and samples the private state.
