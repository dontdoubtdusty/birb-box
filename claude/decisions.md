# Birb Cube: decisions and rejections

Settled calls and rejected ideas, with why and what would reopen them. Check this before suggesting a feature or design
change, and do not re-propose anything rejected here unless its "revisit if" has happened. `vision.md` describes the
game as decided; this file keeps the choices behind it. Newest last within each section. Add a line whenever the owner
rejects an idea or settles a question. Harvested on 2026-11-29 from `vision.md`, the session log and board cards.

## Direction
- 2026-11-11 Core pass (`vision.md`, Core pass): progress through bird lives, gentle stakes. Why: a session (feed, look) felt flat, birds felt interchangeable, feathers bought little. Rejected: pure vibe with no progress; real stakes (birds dying, gardens declining). Revisit if the core loop feels like a chore once built.
- 2026-11-11 FOCUS: the TV is the last extra. Room and decoration extras wait until the core pass is done; say so if a session drifts to extras.
- 2026-11-11 5.45 feel pass picked (card `core1`). Not picked: seed behaving by kind, a refill ritual, a rake ("a chore"), hand-feeding (Core 2), treats (Core 3).
- 2026-11-03 Medieval flair goes in small passes, cheapest first, never all at once.
- 2026-11-26 Wiki: describe looks only when it helps find or recognize something; no scenery prose.

## Feeding and birds
- 2026-11-05 (5.19) Traits stay discrete: no per-scale numbers.
- 2026-11-07 Birds stuck between rocks: fixed in both movement and placement. Rejected: movement only (new worlds keep pointless slits), placement only (the current save keeps its trap). Revisit if birds still jitter in a gap (raise `PassableGap` or give birds a body radius).
- 2026-11-11 (5.43) First-bite mark: a solid 3D heart for a favorite seed (owner's call over a flat billboard heart). Rejected: squabbles at feeders (needs perch stealing); saving the poured-seed flag (save format change for little gain).
- 2026-11-25 (5.47.0) Learned spots: memory per bird; a good pour is size plus seed something eats; regulars first; one log line a visit. Rejected: a garden-wide feeding heat map (makes birds interchangeable); favorite-seed-only pours (nothing works in a new world).
- 2026-11-19 (5.45.0) Blender birbs: a part set per kit option, not one rigged mesh per bird (keeps animation, recipes, colors, Designer); a clean faceted look, not smooth or detailed; in-game species first, pedestal later. Revisit if facets read as noise at play distance.

## The device and the room
- 2026-11-08 Chunky rocker waits for the control deck. Rejected: building it in the wood band (0.55 tall, too thin, and it would be rebuilt for the deck).
- 2026-11-08 Halo Puck with a control deck, built in three steps (puck and floating ring, deck, day dial). Rejected: a lamp column (ring shrinks to 4, tiny grip), a tripod stand (legs need a mesh, a readout is lost), a thin spindle with a ring of light (loses the brass ring, splits the hands). Revisit if the floating ring reads as magic rather than tech, or reaching down to the deck feels worse than the band did.
- 2026-11-09 The logo is the power button's cap on the deck; the puck carries a small inlaid bird. Why: from the default camera the cube's floor hides the puck's front (a screenshot showed it). Rejected: the logo as a second power button on the puck; raising the puck. Revisit if the inlay looks cheap.
- 2026-11-09 Day dial: no weather (the HUD has it), no canonical-hour marks yet, plain ticks every 3 hours, band from today's real sunrise and sunset, about 10 hours visible.
- 2026-11-09 Zoom up to the glass is planned as a middle distance. Rejected: replacing the Hologram View with it. Revisit if close-up birds are too small to be worth it.
- 2026-11-11 (5.37) One material model for the room; all brass satin (owner's pick over a polished ring). Rejected: image textures (UV work per shape), a painterly banded look, a tone-down only. The cube's contents keep the hologram look. Puck inlay: mother-of-pearl bird; rejected enamel, engraving, a struck medallion. Revisit if the room reads too dark.
- 2026-11-11 (5.38) The deck is a late-1970s console from the owner's Atari 2600 photo, brass pinstripe instead of orange.
- 2026-11-11 (5.39-5.40) TV: YouTube dropped (its player rules, yt-dlp's terms). Video through LibVLCSharp at the owner's call; Internet Archive public-domain channels only.
- Undated: no corner brackets or ticks on the cube; nothing pinned to its walls (`vision.md`, The hologram volume). The species LEDs and FEATHERS window went with the cabinet.

## The world
- 2026-11-05 World Beautification order: the ground first, then the pool and the creek carved into it, so nothing is built twice. Old saved worlds are never converted; they load as they were and are offered a New world once.
- 2026-11-08 (5.33) World 72x72. Rejected: 64 (still cramped at the widest zoom), 80 (felt empty at 4.51). Revisit if the garden feels sparse away from the feeders: raise `MaxBirds` first, shrink the world second.
- 2026-11-08 (5.33) A creek through the whole land, fog to fog through the pool. Rejected: a bigger stream from a spring inside the garden (still starts nowhere); a creek ending in the pool (half the effect). Revisit if the creek keeps birds on one side, or its segments cost real draw time.
- 2026-11-08 Rain swells the creek only slightly. The weather words (Fair skies to Thunderstorm) stand.
- A forecast in the room (a barometer) was offered and not picked.

## Working setup
- 2026-11-11 Standing permission: run `Build Birb Cube.bat` after every change.
- De-tangling is weekly, Thursday afternoon after the token reset; no every-5th-session rule.
- 2026-11-29 Gameplay randomness: one seeded generator for new systems only; old code moves over when touched. Rejected: a retrofit pass now. Changed 2026-12-10, see below.
- 2026-11-29 Saves: sample saves per format plus a `--load-check` flag.
- 2026-11-29 Auto-updates come with the first GitHub release (card `relzip`), not before.
- 2026-11-29 A `--check-shots` mode so Claude can see its own changes in the real game; built before the 5.45 feel pass.
- 2026-11-29 The five unused `.glb` files left `resources/` for `tools/blender/old/`.
- 2026-11-29 Task board: the Jello server (drag and drop) was too heavy and laggy; replaced by a read-only page from the shared board kit (`Board.bat`). The owner only looks; Claude moves cards in the JSON files. Jello deleted.
- 2026-12-09 Task board again: the JSON cards and HTML page were "too overdesigned" for one reader; now one `claude/board.md` (shared kit), finished cards deleted (owner picked "drop done entirely").
- 2026-12-10 Tools before the feel pass: the tools plan (`tools-plan.md`, card `tools`) is built before the 5.45 feel pass, to cut tokens per session and give Claude eyes. Order (owner): the seven playtest tools (bot, chaos, check-shots, accessibility toggles, AI-wording check, file map refresher, bench), then wrap-up script, bug key with scenarios, hot reload with presets, play log. Rejected: running the playtest personas now (most could only read the game, not play it). Revisit if the plan stalls past Phase 3 with the core pass untouched.
- 2026-12-10 Tools go in the most general place they work: formats and Node tools in the root kit, C# runtime pieces in Raykit, only game-specific parts here (owner: "as many as possible ... added to the rootkit").
- 2026-12-10 Chaos and replay input: a Raykit input wrapper over the Raylib input calls. Rejected: real Windows input (takes over the mouse, no replay); game methods only (misses input routing bugs).
- 2026-12-10 Play log: on in every copy, local only, never sent, said in Read Me First. Rejected: off by default; only the owner's copies.
- 2026-12-10 GameRandom now (owner's call), with `Rng` drawing from it, so every existing `Rng` caller is seeded; seed and state saved with the world. Replaces the 2026-11-29 new-systems-only rule. Rejected: seeding `Rng` for tool runs only.
- 2026-12-11 Tools plan order after Phase 1: 2 (bench), then 7 and 8 together (file map refresher, wrap-up script), then 3 (player bot), then the rest by number (owner: "I agree: 2, then 7 and 8 together, then 3", agreeing with Claude's suggestion). Why (Claude's reasoning, which the owner accepted): bench is next in the plan and fits after shots; 7 and 8 are cheap kit scripts that save work at every wrap-up, so they come before the large player bot.
- 2026-12-11 Player bot (Phase 3) acts through the game's own methods (pour, buy, place, follow), not through scripted mouse input. Claude's call, told to the owner. Why: driving the mouse needs every frame drawn, so an hour of play would take 10+ real minutes instead of 6 s, and chaos mode (Phase 4) already covers the input path. Cost: the bot shops without walking to the store and never tests clicking. Revisit if a bug slips through that only the click path has.
- 2026-12-11 Tools plan: Phases 5, 6 and 12 next; 9 (bug key), 10 (hot reload) and 11 (play log) wait (owner: "I want to proceed with the tools since we're going to be using these in multiple projects, not just birb box. Let's move on to 5, 6, and 12. The others can wait."). Claude had suggested pausing after Phase 6 for game work (the Nov 11 focus rule); the owner chose the tools because other projects use them. Phase 12 hooks Dotburg Town up to smoke, shots, bench and chaos only, since bug key and play log are not built.
- 2026-12-11 Text size (Phase 5) scales the ImGui windows and the flat 2D panels (HUD, bucket, Esc menu, side columns, map), with their layouts made to fit at the largest size; labels on things in the room (pedestal bezel, radio, TV, price tags, ledger) stay fixed, and so do chat lines over birds, which are labels in the room too (owner picked "Panels, not objects"). Rejected: ImGui only; every label.
- 2026-12-11 Colorblind filter (Phase 5): the player setting corrects colors (daltonize: shifts what the eye cannot tell apart into colors it can); the shots run also shows the simulation (what a colorblind player sees), so Claude can check the game looks readable. Claude's call, told to the owner: a simulation alone is useless to a colorblind player.
- 2026-12-11 Wording check (Phase 6): all 9 hits on Birb Cube are noise, nothing rewritten (owner: "I don't see a problem with any of those wording hits, all just noise, I agree with your assessment"). The hits were "the dive into the garden" in tool-run messages and lists of real options or names (color aids, text sizes, rarities, traits). Revisit if the check is tightened and flags something new.
