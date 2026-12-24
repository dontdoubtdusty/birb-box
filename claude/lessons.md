# Birb Cube: lessons

Mistakes that cost a round of fixes, each turned into a rule so it is paid for once. Read the section your change
touches before starting. Add a line whenever a fix took more than one round: what happened, then the rule. Lessons
that apply to any project go in `../claude/lessons.md` instead. Seeded on 2026-11-29 from the session log.

## Seeing the change
- Many versions (5.23 to 5.47.0) shipped "compiled only, never seen"; problems surfaced sessions later from the owner's screenshots. Rule: a visible change is checked in the real game with screenshots before it is handed over (card `checkshots`); until that exists, say plainly that it was not seen.
- 5.34: the power button on the puck's front was hidden by the cube's own floor from the default camera; only a screenshot showed it. Rule: check new room controls from the default camera, not just close up.
- 5.31: the Designer preview showed the birb at about 45 px. Rule: check a new view at the size the player sees it.
- 5.38 room materials and parts were checked in throwaway raylib renders (real shader, stub engine), which miss in-game light and scale. Rule: renders prove shape, not the final look.
- 2026-12-13: a new `feeder-hover` shots scene placed before `store` shifted the clock for every later scene, so the just-approved store pictures all showed about 30% changed. Rule: add new shots scenes at the end of `CheckShots.Run` (since 2026-12-24 the end of `ControlScenes` in `CheckShots.Controls.cs`).
- 2026-12-13: a store item fetched before adding feathers could not be clicked: the shelves rebuild when the purse changes, so items are new objects in new places. Rule: in a scene, change the feathers, let a frame pass, then look items up again and compare them by `Key`.
- 2026-12-13: a tip at 94% opacity still showed the card under it clearly (only full opacity hid it). Rule: a panel drawn over other text is fully solid.
- 2026-12-24: shots scene `tofu-names` failed in some groups and the hawk scene got the blame; it also failed alone. It waited for the garden's birds to be in view, and in that world all 15 were 13 to 44 units away. Birds set down for it were not safe either: one rolled "lost interest" within half a second. Rule: a scene that needs birds sets down its own and pauses the sim for the picture; run a failing scene alone before blaming the one before it.

## Looks
- 5.62.0: the creek's surface sheared into thin swirls the longer the game was open: the flow direction, which varies from place to place, was multiplied by the running time. Dark water hid it for months. Rule: never multiply a direction or speed that varies across a surface by an ever-growing clock in a shader; carry it for a few seconds, start over, and blend two offset copies (`waterHeight`).
- 5.45.0: thin wing blades and hips vanished inside the plumper Blender body. Rule: after changing a body's size, recheck every attached part (BirbCheck `attach`, then a sheet).
- 5.64.0: bright blotches on a pecking bird's back took three rounds. Skin bent in the vertex shader keeps the smooth normals of its rest shape, so on the bend they can point away from the camera and catch the full rim glow. Rule: on bent skin, judge what faces the camera from the drawn surface (`cross(dFdx, dFdy)`), and look at peck and bathe poses, not just standing.
- 5.64.0: a second copy of the big hologram shader cost 0.4 ms a frame and long one-off frames; building it with a #define that turns unused uniforms into constants brought the average back to within about 0.1 ms. Rule: a shader variant gets a #define, not a uniform switch.
- 5.73.0: the new belly shade put a dark smudge on a pecking bird's bent neck, the 5.64.0 trap again; it took two rounds, because the first fix covered only part of the neck, and the mockup sheets did not show it up close. Rule: anything new that reads a bird's normal also checks the drawn surface over the whole bird, and mockups include the peck seen from inside the garden.
- 5.75.0: the new rocks seemed to add 20 to 40 ms spikes to the bench. New rolls had changed the whole test world, and hiding the rocks in that same world left every spike in place (name labels and first uses). Rule: when a change shifts the seeded world, compare with the new thing hidden in the new world, not with the old build.
- 5.31: a flat beak built as a square block read as poking through the face. Rule: bury parts in the head and look from the side.
- 5.34-5.36: the compass ring burned out to flat yellow until `RingBrass` and `RingShine` were toned down. Rule: check new brass and shine at dawn, noon and night before handing over.
- 5.77.0: the hover highlight, a mix of 30% toward white, turned the new dark wood feeders nearly white; it was set on the old pale ones. Rule: after changing how dark a thing is, look at it hovered, selected and see-through too.
- 5.78.0 hands: bumps for joints and pads looked right in the reference photos, but the owner saw "wobbly looking... lines are all wavy"; the next round went too thick. Rule: a storybook shape gets one straight taper per finger and clear gaps; put realism in the color and light, not in the outline.
- 5.78.0 hands: the reach to the power button took three tries (hanging over it, from the side, cuff end-on). Rule: judge a hand's pose from the game's own camera, on every control that uses it; for a control that faces up, aim away from the player and keep the slope shallow.

## Behavior
- 5.31: birds caught between two rocks: small rocks were placed closer than a bird can pass, so `Rock.PushOut` flip-flopped and the push forces cancelled. Rule: anything placed near an obstacle keeps either touching it or at least a bird's width (`Rock.PassableGap`) away.
- 5.31: two roosting birds sat on top of each other because the spot was picked at random. Rule: a spot on a shared perch checks the birds already there.
- 5.57.1: the "deep water" breaks looked like one arrival bug, but the bot's first-break lines showed three states (Arriving, Leaving, SeekingFood); a temporary dump of the mover's state showed the SeekingFood one was a creek hop that a water trip had cut short and that resumed 15 units away. The bird looked grounded because a low arc sits under `IsFlying`'s 0.05. Rule: guards that mean "busy flying" ask the mover (`Flitting`), never `IsFlying`; and when a rule break has several states, dump the mover state at the break before fixing.

## Sound and startup
- 5.41: TV volume was squared, which made it near silent. Rule: volume sliders are linear unless the owner asks otherwise, and a new sound gets a stated default level that someone has actually heard.
- 5.41: the TV froze startup for 14 s while VLC started cold. Rule: anything slow to start (VLC, web lookups, file scans) starts on a background task; check `slowframes.txt` after adding one.

## Bookkeeping
- The Nov 6 session ended without a wrap-up, so 5.26 to 5.30 had to be reconstructed from files; 5.44 and 5.46.0 were made outside logged sessions and their details are lost. Rule: every session that changes code ends with a wrap-up, even a short one, and a version bump always gets a log row.
- Changed `SimTuning` defaults never reached existing settings files, so tuning looked unchanged. Rule: after changing a default, say that the slider needs a right-click reset (`code-rules.md`).
- 5.51.0 check-shots: two shots runs with the same seed differed by up to 38% (cloud shadows). The wind direction was rolled in a field initializer, before the tool run set the seed, and `Reset` never rolled it again; smoke could not see it (no clouds in its lines). Found by diffing pictures, then a checksum of the wear data to rule the sim out. Rule: rolls the world depends on go in the reset that runs after the seed is set, and "same seed, same pictures" is checked by running shots twice, not assumed from smoke.
- Testing an old save on a copy of the game: the copy, run from the scratch folder under C:\Users\rpret, walked up and found a stray pre-git C:\Users\rpret\BirdsApp\BirdsApp.csproj, so it ignored the save beside it, started a fresh world and wrote its save and Radio/TV folders there (cost two runs; the folder is now in the Recycle Bin). Rule: a test copy of the game gets its own BirdsApp.csproj stub beside the exe, so Assets.ProjectFolder is that folder; then check where it wrote.
- 5.79.0: starting `Build Birb Cube.bat` from Claude's shell failed twice ("not recognized"), as in session 77: this shell does not find programs in the current folder by bare name. Rule: run it by its full path, from a small .cmd holding `call "<full path>\Build Birb Cube.bat" < nul`, and check the date of `../Birb Cube/BirbCube.dll` afterwards.
- 2026-12-24: a script tidying the file map's "New files" section cut everything below it too, the "Where to find things" index included; restored from a copy made minutes earlier. Rule: a script that removes a section finds where it ends (the next `## `), and its diff is read before moving on.
