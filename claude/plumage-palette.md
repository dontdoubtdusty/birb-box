# Plumage palette

Proposed 2026-12-12; not in the game yet (card `plumage` on the board). The base colors birds are painted with: recipes, Designer swatches and chick color blending. Lighting, fog and the hologram glow change them on screen; this list is only what a bird is painted with.

8 families x 4 shades = 32 colors. Each family is a ramp: shadow, base, light, highlight. Shadows lean cool (toward blue or purple), highlights lean warm (toward yellow), so ramps don't go muddy under the day cycle.

| Family | 1 Shadow | 2 Base | 3 Light | 4 Highlight | Fits |
|---|---|---|---|---|---|
| Ember | `#5A1E2B` wine | `#A33A2E` brick | `#E0663A` flame | `#F6B26B` peach | Emberwing, Cinder Wren |
| Gold | `#6B4A1F` bronze | `#B8862B` ochre | `#E8C14A` gold | `#FAEBA0` butter | Gildfinch, Goldplume |
| Moss | `#23402E` pine | `#4F7A3A` moss | `#8FB04A` leaf | `#D2DE8A` lime cream | Mossthrush, Reedstilt |
| Teal | `#163E48` deep sea | `#2A7A78` teal | `#4DB3A2` seafoam | `#A8E6CF` mint | Mallow Teal |
| Sky | `#1F2A5C` navy | `#3A5FA8` cornflower | `#6FA3DC` sky | `#C3E2F5` ice | Frostcrest, Bramble Jay, Swiftling |
| Dusk | `#2E1E45` night plum | `#5E3C7A` violet | `#9A6FB0` lavender | `#E0BFE0` mallow | Dusk Dove, Mallow Teal |
| Earth | `#2E1F1A` bark | `#5C3D2A` chestnut | `#93684A` fawn | `#D4B48C` sand | Thornshrike, Bramble Jay, wrens |
| Neutral | `#16161E` soot | `#4A4C58` slate | `#9A9CA6` dove gray | `#F2EFE6` bone | Sootcap, eyes, beaks, legs, masks |

## How to use it
- A bird has one main family (body), one accent family (crest, wing bars, markings) and neutrals for eyes, beak and legs. More than two families per bird reads as noise on faceted parts.
- Paint a part with one shade; use the next shade down on the part beside it (belly lighter than back, wing darker than body), so parts separate without outlines.
- Chick blending moves along a ramp or to the nearest swatch between two ramps, never to free RGB, so chicks stay in the palette.
- The Teal family sits close to the hologram glow color. Keep it off a bird's outline-facing parts (crest, wingtips) or it vanishes into the glow; use it for body and belly.
- Map dots and feather dots are a separate, smaller set (8 to 10 colors, plus the species heraldry shape if that is built), chosen with `Contrast.bat` and the `colorblind` shots scene. Plumage colors do not need to pass that.

## Before it goes in
- Render the starter birbs and a few draft recipes in these colors with `tools/BirbCheck` and check them under day, dusk, night and rain light in the game (`--run shots`). Adjust hex values there, not here first.
- Designer: the palette as the default swatch row, with a "custom" button for free RGB. The randomizer and chick blending use only the palette.
