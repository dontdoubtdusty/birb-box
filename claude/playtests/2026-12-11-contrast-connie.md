# Contrast Connie: Birb Cube 5.55.0, 2026-12-11

Contrast Connie, Birb Cube 5.55.0 Alpha. Read: `--run colors` with the kit's `contrast-check.js`, `--run shots --seed 1` (room, garden, bird, designer, the colorblind see/aid pictures and the 150% text pictures), the Esc menu code (`PauseMenu.cs`) and the controls list (`UIHandler.ControlLines`). Not played live: the keyboard-only and sound-off passes were done by reading the input code.

## Blockers

1. **Keyboard only: she cannot play.** Turning the box on is a click on the logo; pouring is "Hold right mouse"; picking up feathers, selecting birds, the store, feeders, the radio and TV are all clicks. The Esc menu takes only Esc from the keyboard (`PauseMenu.cs:59`); its buttons are mouse-only, with no focus outline. The keyboard does pan (WASD), pause, speed, Tab, B, F, F1, F9.
   Smallest fix: arrow keys and Enter in the Esc menu first (it decides whether she can even reach Accessibility), then a key to pour at the view's center.

## Barriers

2. **Pour is a hold.** "Hold right mouse: pour bucket" is a hold with no toggle; holds hurt the hands she plays keyboard-only for. Fix: a click-to-start, click-to-stop pour option.
3. **Low contrast text (7 pairs, `CONTRAST LOW (7)`).** Worst: `panel.text-on-fill` 1.93:1 (the Food / Water / Rest bars on the bird card: white on teal) and `speed-button-hovered` 2.00:1. Also `panel.dim-text-faded` 3.52:1, ImGui dim text 3.82 to 3.86:1, held ImGui buttons 3.60 and 3.95:1. Already known from the tools plan; still open.
4. **No rebinding.** No Controls page entry to change keys.
5. **Room labels do not scale.** At 150% text the side columns, cards and menus grow (checked: `text-large-room.png`), but the deck's "BIRB" / "SHOP" labels and other labels on room objects stay tiny. Already noted in `CLAUDE.md` as a limit.

## Rough spots

6. **The Birb Designer covers the Seed Bucket panel and is see-through.** "STIR", "EMPTY", "ATTRACTS" and "to read it" show through the Designer's rows (`designer.png`), which makes the Designer harder to read for anyone, more so at low vision.
7. **The world map's creek nearly disappears for green-weak eyes.** In `see-deuteranopia.png` the creek on the map is a faint line on brown; it reads clearly with the aid on. Minor, since the aid exists.

## What already works for her
- A colorblind aid for red-, green- and blue-weak, and text size 100 / 125 / 150% for the panels, cards, menus and tool windows, all in Esc > Accessibility.
- The seed bars carry the seed's name, not just a color stripe; nothing in the shots is told apart by color alone.
- Lightning glow has Soft / Faint / Off. No screen shake anywhere in the code.
- Pause and speed (P, Space, 1 / 2 / 3, - / +): nothing fails if she is slow.
- No information comes only by sound: the feather sounds go with a feather you can see, and the hawk has a shadow and a chat line.

CONNIE CANNOT PLAY
