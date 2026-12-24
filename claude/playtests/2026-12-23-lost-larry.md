# Lost Larry: Birb Cube 5.79.0, 2026-12-23 (first run)

Lost Larry, Birb Cube 5.79.0 Alpha (working tree). Played: about two scripted minutes in each of four fresh worlds (seeds 1 to 4), real clicks through the replay tool with a picture at each step. Then measured: 24 fresh worlds left alone for 5 minutes at 1x. Not a full 30 minutes, and the script cannot be surprised, so the confusions come from the pictures and the code. No tutorial screens is decided (decisions 2026-12-12, C7), so nothing here asks for one.

## Timeline (seed 1)
| Time | He tried | He expected | What happened |
|---|---|---|---|
| 0:08 | Clicked the empty ring on the table | Something | Nothing |
| 0:10 | Clicked the only red button | Power | Right: the cube came on |
| 0:19 | Left-clicked the garden | Seed drops | Nothing |
| 0:20 | Clicked Corn | Picks corn | Right: corn in the bucket, "Attracts Emberwing" |
| 0:23 | Held the right button in the middle of the view | Seed lands | It went into the creek: this world opens on the water |
| 0:50 | Waited | Birds | "Birds 3", and none on screen |
| 1:50 | Waited at 4x | Birds | "Birds 4", still none on screen |

## Confusions, worst first

1. **The counter says there are birds, and he can't see any.** With no input, the first bird came into the opening view after 2:45 in the middle case (24 worlds). Under 1:10 in 5 of them; not within 5 minutes in 3. In the first 3 minutes, 8 of 24 worlds showed no bird at all. Birds go to wild seed anywhere in a 72-wide land and the view starts at its center.
   Smallest fix: open a new world on dry ground with some wild seed in it, and let the first bird arrive inside the view.
2. **Some worlds open on water.** The middle of the first view is in the creek or pond in 6 of 24 worlds, and in 10 of 24 water covers 30% or more of the view. His first pour washes away. The same fix covers it.
3. **The game's answers are in a panel he never opens.** Log lines show only in the Bird Log, behind Tab (`UIHandler.Draw`). So these are never seen: "The seed bucket is empty. Click a seed bag...", "Click the dirt to set down...", "Too close to a rock / feeder / the water". Pouring with an empty bucket looks broken.
   Smallest fix: show the lines that answer a click for a few seconds near the bucket or the pointer.
4. **The store is nearly bare on his first visit.** Shelves open once he holds a feather of that kind; only the hidden log says so. He sees empty boards, two feeders and a jar.
   Smallest fix: a small card on the bare shelf ("Opens with your first Common Feather").
5. **How to pour is one small line, "RMB: pour"**, top right, far from the bucket at the left. Smallest fix: put it on the bucket panel while the bucket has seed.

## Guesses that were right
The red power button, the seed bags, "Attracts", the BIRB / SHOP switch, the Zoo Cam as the way back, speed buttons, Esc for the menu.

LARRY GOT LOST
