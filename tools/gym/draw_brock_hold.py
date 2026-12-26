"""
Brock with his arm stretched out, for the scene where he calls Onix back: his standing picture with another arm.

    python3 draw_brock_hold.py
"""
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
NPCS = os.path.join(HERE, '..', '..', 'Pokerraria', 'Assets', 'NPCs', 'Trainers')
FRAME = (30, 48)
EXTRA = 7  # How many more of its (double) pixels there are on the left, for the arm

DARK, SHADE, SLEEVE, LIGHT = '26301a', '4a562e', '767e48', '808044'
LINE, SKIN, SKIN_SHADE = '241610', 'da925c', 'c0724c'


def rgb(code):
    return tuple(int(code[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


stand = Image.open(os.path.join(NPCS, 'Brock.png')).convert('RGBA').crop((0, 0) + FRAME)
out = Image.new('RGBA', (FRAME[0] + EXTRA * 2, FRAME[1]))
out.paste(stand, (EXTRA * 2, 0))


def dot(x, y, code):
    """x counts from the left edge of the standing picture, both in double pixels."""
    for i in range(2):
        for j in range(2):
            out.putpixel(((x + EXTRA) * 2 + i, y * 2 + j), rgb(code) if code else (0, 0, 0, 0))


# The arm that hung in front goes away: his side shows there
for y in (14, 15):
    dot(2, y, None)
    dot(3, y, LINE)
dot(3, 16, LINE)
# And there it is, straight out, palm up
rows = {
    11: {x: DARK for x in range(-2, 3)},
    12: {-5: LINE, -4: LINE, -3: DARK, **{x: LIGHT for x in range(-2, 2)}, 2: SLEEVE, 3: SHADE},
    13: {-6: LINE, -5: SKIN, -4: SKIN, -3: SLEEVE, **{x: SLEEVE for x in range(-2, 2)}, 2: SHADE, 3: SHADE},
    14: {-6: LINE, -5: SKIN_SHADE, -4: SKIN_SHADE, -3: SHADE, **{x: SHADE for x in range(-2, 2)}, 2: DARK},
    15: {-5: LINE, -4: LINE, **{x: DARK for x in range(-3, 2)}},
}
for y, row in rows.items():
    for x, code in row.items():
        dot(x, y, code)
out.save(os.path.join(NPCS, 'BrockHold.png'), optimize=True)
