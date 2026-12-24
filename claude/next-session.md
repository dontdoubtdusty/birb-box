DONE in 5.83.0 (2026-12-24): all three are built, see card `birdacts` on the board. Nothing here is left to do.

# Next session: three bird reactions

The owner, 2026-12-24, about the three reactions suggested to them after research on other pet games: "do the three you suggested". That is the OK to build all three. The rest of the ideas are on the board, card `reactions`; do not build those.

The birds already have good body language, but most of it plays at random. The aim is to tie movements to a cause. Body first, icon second: hearts stay rare. Calm first: no nagging, nothing constant. Reuse the poses the birds already have where they fit.

1. **Regular's greeting.** A returning bird (a regular) lands: a wing stretch, a tail flick and a two-note call. A heart only for long-time regulars.
2. **Real fright.** Hawk or thunder: the bird goes thin and tall with its feathers tight, dead still, with one sharp call; when it is over, a big shake and a fluff as it relaxes. Today a bird that freezes for the hawk uses the ordinary look-around pose, so it may not read as fear. Keep the gentler hawk (decisions.md, 2026-12-23): how many birds scatter and how long they freeze stay as they are.
3. **Favorite-seed wiggle.** The same moment as today's heart (the first bite of a meal of poured seed that is its favorite): a happy hop and a tail wag under the heart, with a short rising chirp.

Where to look (line numbers were read before the 5.82.1 split, so search by name): the heart in `Bird.Needs.cs` and `Bird.Reactions.cs`, poses and idle acts in `BirbAnimator.cs`, the freeze in `Bird.cs` and `HawkShadow.cs`, calls in `Bird.Voice.cs`, visits and regulars in the file map.

Also:
- Start from the working tree as it is. 5.82.2 (the poured bucket's new shape) is there and not committed; leave its files alone. Never commit without the owner's OK.
- Follow CLAUDE.md: changelog, version, wiki, board card with checks for the owner. Check scenes for each reaction (`--run shots`), then smoke, then `Build Birb Cube.bat`.
- Add one line to decisions.md: body language tied to causes over more icons, the owner's pick of these three.
- Tell the owner how to see each one in the game. Delete this file when all three are done.
