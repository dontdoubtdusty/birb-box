# Trees and perches: what will make birds use them

Research date: 2026-12-26. For board card `trees`. Research only, nothing built.

**Question:** how do small garden birds split their time between cover and food, how far from cover will they feed, and
how long do they stay at each? From that: how many trees, how far apart, and what should birds do in them?

## Answer
**Trees alone will not fix the empty feeling. Birds need a reason to go to them.** Today a bird only perches if one of
its random pauses happens within 2.5 units of a rock's edge. Trees under that rule would be about as unused as rocks
(awake on one 0.9% of the time). Real small birds use cover as the place they feed close to and flee to. So "eat, then
fly up to a perch" should be a trip the bird chooses, and it can be tried on the rocks we have before any tree exists.

## What the game does now (read in the code)
- `BirdMover.TryStartPerch`: at a pause, not hungry, within `PerchReach` 2.5 of a rock's edge, `PerchChance` 0.3. It then
  sits 5 to 14 s (times the bird's trait).
- `Bird.Needs.cs`, end of a meal: the bird goes back to wandering and its home moves to where it ate. Nothing sends it
  to a perch by day. Only a nap or bedtime does: `StartRoost` flies it to a rock within `RoostReach` 8.
- `Rock.PlaceNew`: 7 to 10 rocks in a 72 x 72 world.

## What the sources say
1. **Birds feed much more near cover.** Ten feeders in a Spanish mountain forest, 38 marked birds, five species: "The
   influence of distance to refuge (negative relationship) was nearly three times higher than that of temperature". [1]
   From its Table 1, the six feeders within 0.4 m of cover averaged 1,810 s of feeding per 10 hours and the four beyond
   3 m averaged 455 s, about a quarter (my averages).
2. **The drop is gradual in a garden.** Hedge in Cardiff: "32% consumed when the feeder was next to the hedge, 28% at
   2.5 m away, 23% at 5 m and 17% at 7.5 m", stronger for house sparrows and blue tits than for greenfinches. [2]
3. **Closest is not always best.** Towhees, song sparrows and juncos fed farther from dense cover, because "birds
   perceived cover as both safety and a source of attacks". Lower-ranking species fed farther out to avoid being chased.
   Juncos tended to spend over half of their time away from cover. [3]
4. **Kinds differ in how they eat.** "Chickadees, titmice, nuthatches, and woodpeckers spent, on average, 2.3 s at
   feeders to collect one seed per visit. In contrast, goldfinches spent an average of 9.0 s at feeders and consumed up
   to 30 seeds per visit." [4] In [1], tits and nuthatches stayed 58.9 s per bout, so the length depends on the feeder.
5. **Carrying seed to cover depends on the trip.** Chickadees carry food to cover when that costs little and gains much,
   and otherwise "tend to stay and eat at the patch". [5] (Abstract only.)
6. **Taller perches are used more.** In a mowed meadow with 45 stakes 0.75 to 1.75 m high, height was the only
   significant factor and explained up to 48% of the difference in use. [6] The authors note older studies disagree.

## Turning that into the garden
- **Scale:** an Emberwing is 1.09 units long; a real cardinal is 21 to 23.5 cm (search result). One unit is about 20 cm,
  so 7.5 m is about 37 units, half the world. Real distances can't set the spacing: at true scale the whole garden is
  close to cover. The pattern (closer is better, gradually) carries over; the game's distances are a design choice.
- **How many:** estimate from the game's own placement rule (middle-weighted random spots, trees 5 units apart, bird and
  camera also at random middle-weighted spots; not measured in the game):

| Trees | Bird close enough to perch by today's rule | A tree in the Close view | A tree in the Field view |
|---|---|---|---|
| 3 | 5% | 12% | 40% |
| 5 | 8% | 20% | 56% |
| 8 | 13% | 30% | 72% |
| 12 | 20% | 42% | 84% |

  "A few per world" (`vision.md`) would usually leave the Close view without a tree.

## Recommendation
1. **First, on today's rocks (small):** after a meal, a bird often flies up to the nearest perch within about 12 units,
   sits, looks about and preens, then comes down. Count perched time again with the playtest bot and look at it. This is
   the risky part of `trees`, tested without a single model.
2. **Then the trees (large):** about 8 instead of "a few". Open, with some bare branches at the top, so birds sit in
   sight and high. Same trip rule, tree before rock.
3. **Then the reason to care (small):** seed and feeders near a tree draw birds a little sooner, falling off gradually.
   Where you put a feeder starts to matter. (The gradual shape rests on a summary, [2]; read the paper first.) Kinds can differ: some stay close to cover, others feed in the open.
4. **Not now:** carrying single seeds to a branch. Only shown here for chickadee-like birds, which the game doesn't have.

**Step 1 was built the same day (5.99.0):** awake time on a rock 1.9% to 6.7% over 16 worlds, meals and feathers about level. Numbers on card `mealperch`.

The 12 units, the 8 trees and any target for perched time are my starting guesses, not findings.

**What could go wrong**
- Birds in a tree are birds not at your seed: the ground may look emptier, and feather income may fall. Compare
  `Playtest.bat` before and after.
- More trips mean more flying. Card `farseed` already asks whether there is too much of that; get that answer first.
- Leaves hide birds, and clicking one in a tree is harder.
- Eight grown trees cost drawing time; run the garden bench with all of them full size.
- A bonus near trees must stay gentle, or the one right spot for a feeder is always "beside a tree".

## Not checked
- **Share of the day spent perched: not found in anything I could read.** One search result gives winter Brown Thrashers
  45 to 49% foraging and 23 to 39% loafing in trees (Fischer 1981). The paper itself was not read, so nothing here rests on it.
- How long a real bird sits between meals: not found.
- [2] is a summary of Cowie and Simons (1991), not the paper. The PDF text of [3] is badly scanned; its quote has the
  spaces put back, and the distances in its figure could not be read.
- No source is about games; whether this feels better is for the owner's eyes.

## What failed
- SORA (bird journals): eight addresses gave only a landing page. The archive has moved to the University of South Florida.
- An Internet Archive copy of two of those papers: refused by this session's permissions, not tried another way.
- allaboutbirds.org and a Colby College blog: 403. Springer: 503 twice.

## Sources
1. Winter feeding patches, PLOS ONE 2013, PMC3709897
2. https://conservationevidencejournal.com/individual-study/1203
3. Lima, Wiebe and Dill 1987, https://www.sfu.ca/biology/faculty/dill/publications/3566005.pdf
4. RFID feeders checked against video, 2021, PMC8668810
5. Lima 1985, https://pubmed.ncbi.nlm.nih.gov/28310812 (abstract)
6. Artificial perches in a meadow, 2026, https://www.mdpi.com/2673-6004/7/1/22

## How the research rules did
The points on common words, unopened originals and reading our own code became three new lines in the root `CLAUDE.md`, Research (owner: yes, 2026-12-26).

13 searches, 10 sources opened as text (6 used), about 55 phrases looked up.
- **Helped most:** "read the original". Search summaries offered the perched-time figures I wanted; the rule kept an
  unread paper out of the recommendation. The original table in [1] also gave a stronger number than any summary.
- **Helped:** "say what could not be checked", and "stop when the question is answered".
- **Got in the way:** common words. `cover`, `min` and `feeder` printed pages of useless passages; `2.3 s` printed one good one.
- **Unclear:** what to do when the original can't be opened, and whether a summary site counts as the original.
- **Missing:** nothing says to read our own code first. Here that gave the main answer; the papers shaped the fix.
- **Tool:** `grab.js` said "0 found" for the SORA landing page as if it had read the paper. It could warn when a PDF
  address returns a web page.
