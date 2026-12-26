# Making a room prop

Steps for anything on or around the table (the mug and the radio went this way; birds have `making-a-bird.md`). Aim: two
owner rounds, one to choose and one to approve. From `../birb-references/mockups/2026-12-25-blender-workflow/`.

1. **Photos.** 10 to 20, numbered, with sources, in `../birb-references/<prop>/` (outside git). Add a short list of what makes
   the thing read as itself, its real size in cm and its size in the room (1 unit is about 7.5 cm).
2. **Ask first:** which numbers, and what about them? No model yet. Concept pictures come here too, if wanted
   (`../claude/kit/imagegen/new-style.md`, Prompt rules).
3. **Three proportions:** slim, middle and chunky, plain material, no detail, shown from the player's seat at true size and close
   up. Size is what gets rejected most (rocks too tall, hands too thick, hawk too small); detail comes after the pick.
4. **Look before the owner does.** From `tools/BirbCheck`: add the prop to `PropSheet.cs`, then `dotnet run -- prop <name>` (eight sides, from
   the seat with the cube on and off, beside photos, in the room's own light). Then the flaw pictures, from the .obj it writes:
   `blender -b --factory-startup --python ../../../claude/kit/models/flaw_sheet.py -- out/prop-<name>.obj --out out/prop-<name>-flaws.png`.
   Neither shows hover, pressed buttons or the hand; use `--run shots` for those. In all: all sides, without colors, a close-up of every join, beside a photo from the same angle, from
   the seat at noon and night with the cube on and off, and hovered, pressed and with the hand on each control.
5. **Round 1, one page** in `../birb-references/mockups/<date>-<prop>/`: now, photos, then at most three questions, each with a
   recommendation.
6. **Finish the pick**, repeat step 4, then **round 2:** before and after from the real game, yes or no.
7. **Into the game:** shots scene, changelog, version, wiki page and picture, play copy.
8. **Write down** the number of rounds and the owner's words in the log row.

**C# or Blender?** One outline, spun or given a thickness: C# (`LatheMesh`, `DeckMesh`, `StoreMesh`). Parts cut into each other,
melted together or bent freely: Blender. Moving parts are separate models with their origin at the turning point.

**Rules**
- No raw square edges: at least 2 bevel segments, corners shared.
- A face with an opening goes to `glb_writer.py` as triangles (`../claude/kit/models/README.md`).
- One .glb per material: `room.fs` takes one material a draw and ignores corner colors. Leave texture coordinates out.
- Hit boxes and hand spots come from the same numbers as the model, or clicks miss.
- Where a real object has a seam, keep the seam; melt only what would be one piece.
