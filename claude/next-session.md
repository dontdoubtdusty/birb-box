# Next session: refresh the checklist, then restyle the wiki

Two jobs, in this order: the owner is waiting on the first one to play.

## 1. The checklist

The owner, 2026-12-25: "start a new session refreshing and updating the checklist before I get into the game". They are about to play, so do this first and keep it quick.

The checklist is the in-game one (F4, Birb Engine `Checklist`; set up in `GameEngine.MakeChecklist`). It shows the open checks from this project's `claude/board.md` and the Birb Cube ones on `../birb-engine/claude/board.md`. The boards are the source; edit those, not the game's code.

1. Read `../Birb Cube/checks.json` first and move any marks onto the boards (rule: `CLAUDE.md`, Bookkeeping). It was empty at the end of the last session.
2. Go through every open check on both boards. Compare it with the code, the changelog, `session-log.md` and `decisions.md`:
   - out of date (the thing changed since, or was replaced): rewrite it for how the game is now
   - already answered by the owner in the logs or decisions: tick or remove it, and say which and where the answer is
   - the same check twice: keep one
   - vague: say what to do and what to look for, in one or two plain sentences the owner can do in the game
   - a check Claude can do with a tool run: do not put it on the owner; list it for later
   Never mark something as passed because a tool run passed. When unsure if a check is still wanted, keep it.
3. New since the last list: card `overlap` (5.87.1, birds are solid to each other). Cards `eyes` and `clips` (5.87.0) are also unchecked.
4. Put the most useful ones first (newest changes and anything that blocks other work), if the order on the board is the order F4 shows; look in the engine's Checklist code.
5. See that the refreshed list really shows in the play copy (F4). Rebuild with `Build Birb Cube.bat` only if it needs it, and not while the owner has the game open.
6. Tell the owner: how many checks are left, what was removed or reworded and why, and that the game is ready to open.

No game code changes for this part. Tell the owner as soon as it is done, before starting on the wiki.

## 2. The wiki in the style of the Birb Engine manual

The owner, 2026-12-25: "in that session also make the Birb Cube wiki look like the Birb Engine manual, style wise". Card `wikistyle`.

- The model: `../birb-engine/Birb Engine Map.html` (its look is written in `../birb-engine/map/page.js`): colors, fonts (Chakra Petch headings), sidebar, search, light and dark. Look at both pages in a browser first and take pictures.
- Style only: the wiki keeps its words, pages, links, infoboxes, pictures and traits table.
- Birb Cube's own colors are `Theme` in `Wiki.cs` here; its own layout can go in `WikiOptions.ExtraCss`. The shared layout is `Css` in `../birb-engine/src/Wiki.cs`, and Dotburg's wiki uses it too: do not change how Dotburg's looks. The page has to keep working as one file with no internet, so fonts go inside it.
- About the shared default the owner said: "the default color scheme and layout is very bland and AI-coded" (engine board, card `wikilook`). That is a note for later, not part of this job.
- Show the owner before and after pictures, light and dark, wide and phone width. Check that every page, link, search and the theme switch still work, then version, changelog and `Build Birb Cube.bat` (not while the owner has the game open).

No commit or push unless the owner asks. When both are done, replace this file's text with one line saying so.
