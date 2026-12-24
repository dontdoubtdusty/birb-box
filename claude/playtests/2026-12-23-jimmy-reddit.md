# Jimmy Reddit: Birb Cube 5.79.0, 2026-12-23

Jimmy Reddit, Birb Cube 5.79.0 Alpha (working tree). Read: `wording-check.js` (WORDING WARN 29: 13 are "dive into" in tool code, 16 are lists of three), README, changelog, `Read Me First.txt`, the first wiki pages, log lines, and the shots. Not judged: sound.

## The review he would post

> "Look, the birds are cute and someone clearly loves this room. Then I clicked a finch and the card told me it was 'SeekingFood'. One word. Capital F. That's a variable name, my guy. The read-me says press B for the Birb Designer. I pressed B. Nothing. The patch notes are 'new sculpted models, made from photos' for the jay, the green jay, the finch, the rocks, the feeders and the control panel. We get it, you have photos. Wishlisted, grudgingly, pending a proofread."

## Tells, worst first

1. **"SeekingFood" on the bird card.** Seen in the `bird` shot; `Hud.cs:630` prints the code's own name for the state. The others (Arriving, Wandering, Eating, Leaving) happen to be words. Smallest fix: "Looking for food".
2. **`release/Read Me First.txt` lists "B: Birb Designer".** The key was removed in 5.64.0. It also says "Click the Birb Cube logo" where the wiki says "the red power button". It ships in the zip, so fix it before the release card.
3. **One changelog sentence, many versions.** 5.70.0 to 5.79.0 keep saying "new sculpted model(s), made from photos of ...". Smallest fix: say it once, then only what each thing looks like.
4. **"A cozy, hologram-style 3D bird simulation"** still opens the README. The next sentence ("Sit at a bird terrarium in a spaceship cabin") is the better first line.
5. **Birds named "Gildfinch #5"** read as placeholders beside "Brother Elspeth the Gildfinch" in the store.

## What he could not fault
- The "Behind the scenes" entries that sank the changelog last time are gone, and so is the stock-looking Designer.
- Bag names and labels ("Squire Starter Mix", "Pip-Mk II Millet"), "has entered the chat", "shall henceforth be known as", purveyors of fine seed since 1312.
- The art: birds, feeders, rocks, deck and hands share one style and light. No gibberish lettering, no melted fingers.

JIMMY DOWNVOTE
