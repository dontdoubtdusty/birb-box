# Contrast Connie: Birb Cube 5.79.0, 2026-12-23

Contrast Connie, Birb Cube 5.79.0 Alpha (working tree). Read: `--run colors` with `contrast-check.js` (99 pairs), the shots (red- and green-weak views, 150% text, menu by keyboard), and the input code for what has a key. Not played live by keyboard or with the sound off.

## Blockers

1. **Keyboard only: she still cannot start the game.** The power button is a mouse click with no key, and so are filling the bucket, pouring, picking up feathers, the BIRB / SHOP switch, buying and placing feeders. Smallest first step: Enter for the power button, then a key that pours at the middle of the view.

## Barriers

2. **Pouring is a hold** (right mouse, `Pouring.cs:106`), with no click-to-start, click-to-stop. Open since 2026-12-11.
3. **No rebinding.**

## Rough spots

4. **At 150% text the Tab panel covers the seed bags** (`text-large-tools`). Known: card `anchorui`.
5. **BIRB and SHOP on the deck do not grow with text size.** They are bigger since 5.79.0, but small from the farther room view.
6. **Thistle and Corn look alike to green-weak eyes**: both stripes turn yellow (`see-deuteranopia`). The names beside them carry it; seed on the ground has only shape and the colorblind aid.

## What already works for her
- CONTRAST OK: 0 low pairs of 99 (7 were low on 2026-12-11).
- The Esc menu works by keyboard with a clear white outline, so she can reach Accessibility (`menu-keys-main`).
- Text at 150% fits, down to a 1280x720 window.
- The creek on the world map now reads for red- and green-weak eyes (was a faint line).
- Seed bags have names, the hawk has a shadow as well as a sound, lightning can be turned off, nothing fails if she is slow.

CONNIE CANNOT PLAY
