"""Draws the two cursors of a hand that Windows does not have: open over what can be moved, and closed while it is.

    python3 eng/make-hands.py

Needs Pillow. The files are in the repository, so nobody needs this to build.
"""

import io
import pathlib
import struct

from PIL import Image, ImageChops, ImageDraw

SIZES = (32, 48, 64)
FINE = 16
OUT = pathlib.Path(__file__).parent.parent / 'src' / 'Presentation.Graph' / 'Hands'

# In a picture of 32 by 32: left, top, right, bottom and how round.
PALM = (9, 15, 24, 27, 5)
OPEN = [(8, 7, 11.6, 20, 1.8), (11.9, 5, 15.5, 20, 1.8), (15.8, 5.6, 19.4, 20, 1.8), (19.7, 8, 23.3, 20, 1.8), PALM]
CLOSED = [(8, 12, 11.6, 20, 1.8), (11.9, 11, 15.5, 20, 1.8), (15.8, 11.2, 19.4, 20, 1.8), (19.7, 12.4, 23.3, 20, 1.8), PALM]
THUMB = {'Open': ((9.5, 21), (5.2, 16.2)), 'Closed': ((9.5, 20), (7.4, 17.4))}


def draw(shapes, thumb, size):
    scale = size / 32 * FINE
    outline = max(1.0, size / 32 * 1.1) * FINE
    black = Image.new('L', (size * FINE,) * 2)
    white = Image.new('L', (size * FINE,) * 2)

    for picture, grown in ((black, outline), (white, 0)):
        pen = ImageDraw.Draw(picture)

        for left, top, right, bottom, round_ in shapes:
            pen.rounded_rectangle((left * scale - grown, top * scale - grown, right * scale + grown, bottom * scale + grown), round_ * scale + grown, 255)

        (x1, y1), (x2, y2) = thumb
        width = 1.8 * scale + grown
        steps = 40

        for step in range(steps + 1):
            x, y = (x1 + (x2 - x1) * step / steps) * scale, (y1 + (y2 - y1) * step / steps) * scale
            pen.ellipse((x - width, y - width, x + width, y + width), 255)

    # The fingers are beside each other, so there is a line between them.
    lines = Image.new('L', white.size)
    pen = ImageDraw.Draw(lines)

    for (_, _, right, _, _), (left, top, _, _, _) in zip(shapes[:3], shapes[1:4]):
        x = (right + left) / 2 * scale
        pen.line((x, (top + 2) * scale, x, 17.5 * scale), 255, int(0.7 * scale))

    white = ImageChops.subtract(white, lines)
    small = [picture.resize((size, size), Image.LANCZOS) for picture in (black, white)]
    return Image.merge('RGBA', (small[1], small[1], small[1], small[0]))


def bitmap(picture):
    """A cursor has its picture upside down, with a mask below it for what knows no transparency."""
    size = picture.width
    body = io.BytesIO()
    body.write(struct.pack('<IiiHHIIiiII', 40, size, size * 2, 1, 32, 0, size * size * 4, 0, 0, 0, 0))
    pixels = picture.load()

    for y in range(size - 1, -1, -1):
        for x in range(size):
            r, g, b, a = pixels[x, y]
            body.write(bytes((b, g, r, a)))

    stride = (size + 31) // 32 * 4

    for y in range(size - 1, -1, -1):
        row = bytearray(stride)

        for x in range(size):
            if pixels[x, y][3] < 128:
                row[x // 8] |= 0x80 >> x % 8

        body.write(row)

    return body.getvalue()


for name, shapes in (('Open', OPEN), ('Closed', CLOSED)):
    pictures = [draw(shapes, THUMB[name], size) for size in SIZES]
    bodies = [bitmap(picture) for picture in pictures]
    file = io.BytesIO()
    file.write(struct.pack('<HHH', 0, 2, len(bodies)))
    at = 6 + 16 * len(bodies)

    for size, body in zip(SIZES, bodies):
        file.write(struct.pack('<BBBBHHII', size, size, 0, 0, size // 2, size // 2, len(body), at))
        at += len(body)

    for body in bodies:
        file.write(body)

    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / f'{name}.cur').write_bytes(file.getvalue())
