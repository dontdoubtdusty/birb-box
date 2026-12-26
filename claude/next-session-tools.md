# Next session: the second half of the owner's picks

Written 2026-12-26. Delete this file when all three are done (not `next-session.md`, which holds other open work). Read `CLAUDE.md` first.
The owner picked all of these from a list on 2026-12-26 (`decisions.md`, last lines) and asked for them to go on in a fresh session.
Done in 5.95.0: the ledger and the Murmuration shelved, `making-a-prop.md`, Gemini kit 1.2.0. Left, in this order, each its own change:

1. **Retire the old bird builder** (card `oldbuilder`: steps and traps are there). The trap: a sculpted bird's size, body and reach are still
   measured from its old parts (`BirdBody.cs`, `BirbShape.GetBounds`, `Birds.AddDesign`), and the wiki's bird portraits come from the
   Designer's preview (`WikiShots.cs`). Write down every bird's sizes before and compare after. The play copy has the owner's own designs
   in `../Birb Cube/resources/birbs` and species in `resources/species` (Bramble Jay, Verdewing): they must keep visiting.
   Baseline for the bot: `--run playtest --seed 1..4 --minutes 180`, results in `decisions.md`.
2. **One preview tool for props, with flaw pictures** (card `modeltools`). Pattern: `tools/BirbCheck` (`SculptSheet.cs`) and the mug
   mockup's program in `../birb-references/mockups/2026-12-25-mug`. Try it on the mug and the radio, since both are done.
3. **Melted joins on the Gildfinch's chin** (cards `modeltools`, `birdflaws`). Code to start from: `techniques.md`, section 3, in
   `../birb-references/mockups/2026-12-25-blender-workflow/`. A trial in a copy: show the owner smoothed and unsmoothed side by side and let
   them pick before anything goes in the game. Vertex colors don't survive the melt; thin parts get lost.

Not tested so far: the new Gemini settings (`--size 2K`, `--thinking`, not keeping requests) against the real service, only against the kit's
fake one and Google's documentation. The first paid picture will show it (about 5 cents; ask the owner first).
