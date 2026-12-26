# Making or changing a storybook bird

The steps every bird goes through (owner, 2026-12-23: photos, approval, mockup, approval, game). Models come from
`tools/blender/make_storybook_birds.py`, colors from `BirdSculpt.cs`, drawing from `BirdSculptDrawing.cs`.

1. **Photos.** Numbered, with sources, in `../birb-references/<bird>/` (outside git: other people's photos). The owner approves them.
   List three or four in `tools/BirbCheck/PhotoPairs.cs` with the crop and the camera angle.
2. **Change it in a copy.** Edit the generator (a dict of measurements, marking functions, a `make()` line) and run it:
   `blender -b --factory-startup --python tools/blender/make_storybook_birds.py`.
3. **Look at it large.** From `tools/BirbCheck`, with `BIRB_SCULPT` set to the look's name (or `all`): `dotnet run -- sculpt`. In `out/`:
   `sculpt-<look>.png` eight views, `-details` the spots where flaws hid (far eye, eyelid, wing tips, tail end),
   `-eyes` the eyes from around and partway through a blink, `-clay` the shape
   without colors, `-photos` the approved photos beside the model. `BIRB_SHEETS=eyes,details` makes only those, in seconds. Without `BIRB_SCULPT` it makes `sculpt.png`, the overview of
   every look: for comparing birds, too small to judge one. The sheet before is kept as `-before`. `BIRB_LIGHT` is night or sunset.
4. **Check it.** `py tools/blender/check_birds.py` ends in MODELS OK: files, triangle budget, same as the script makes, and how the
   parts fit (`check_bird_joins.py`: beak and tail joined, folded wing and eyeball showing, eyelid color, stray marking slivers).
   After changing a check, run that script with `--broken`: it must notice every bird broken on purpose. The checks can't see
   everything (a necklace cut open passed them all), so step 3 is never skipped.
   A new model also needs its size, body and movement in `BirdFrame.cs` (what the simulation uses to land, perch and keep apart; run
   `--run crowd` afterward), and a species from a file needs a line in `BirdLook.ForFile` (`Species.cs`).
5. **See it in the game.** `--run shots --seed 1 --scenes storybook`: standing, side, back, flying, asleep by day, night, sunset, from
   inside the garden and pecking up close (bent necks have shaded wrong twice).
6. **Show the owner before and after**, then put it in the game: changelog, version, wiki pictures, play copy.

Taste (owner): chubby, soft face, natural shape, soft storybook light with faint feather marks. Colors must be warmer and deeper
than the target: the hologram tint pulls to teal, and pale ones blow out.
