# Makes the app icon: the Emberwing's head (drawn by tools/BirbCheck) on a dark rounded tile with a gold frame.
# First, from tools/BirbCheck: BIRB_SCULPT=EmberwingCock BIRB_SHEETS=icon dotnet run -- sculpt
# Then, from the repo: py tools/make_icon.py    (writes resources/icon.png and resources/icon.ico; needs Pillow)
from PIL import Image, ImageDraw

S = 1024
EDGE, GOLD = (54, 44, 32, 255), (201, 160, 90, 255)
head = Image.open('tools/BirbCheck/out/icon-head.png').convert('RGBA').resize((S, S), Image.LANCZOS)

# A rounded square this far in from the edge, as a mask
def tile(inset, radius):
    big = Image.new('L', (S * 2, S * 2), 0)
    ImageDraw.Draw(big).rounded_rectangle((inset * 2, inset * 2, (S - inset) * 2 - 1, (S - inset) * 2 - 1), radius * 2, fill=255)
    return big.resize((S, S), Image.LANCZOS)

def build(edge, gold):
    icon = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    icon.paste(Image.new('RGBA', (S, S), EDGE), (0, 0), tile(16, 190))
    icon.paste(Image.new('RGBA', (S, S), GOLD), (0, 0), tile(16 + edge, 150))
    icon.paste(head, (0, 0), tile(16 + edge + gold, 130))
    return icon

large, small = build(36, 24), build(0, 60)    # the smallest sizes get one plain gold frame, or it turns to mud
large.resize((256, 256), Image.LANCZOS).save('resources/icon.png')
sizes = [256, 128, 64, 48, 32, 24, 16]
pictures = [(small if s <= 32 else large).resize((s, s), Image.LANCZOS) for s in sizes]
pictures[0].save('resources/icon.ico', format='ICO', sizes=[(s, s) for s in sizes], append_images=pictures[1:])

# A look at every size on light and dark
strip = Image.new('RGB', (600, 540), (240, 240, 240)); strip.paste((32, 32, 32), (0, 270, 600, 540))
for row in (0, 270):
    x = 5
    for p in pictures: strip.paste(p, (x, row + 7), p); x += p.width + 8
strip.save('tools/BirbCheck/out/icon-sizes.png')
