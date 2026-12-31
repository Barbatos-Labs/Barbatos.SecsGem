"""Takes the pictures of the manual from what the self-check has made of Studio on Windows, with 256 colours each.

    python3 eng/make-pictures.py <the unpacked artifact "studio">

Needs Pillow. The colours are chosen by how far they are from each other: chosen by how often each is used, the red
of an alarm in the legend is orange. They are then moved to the middle of what they stand for, or the greys, which
are nearly all of a picture, have a tint.
"""

import pathlib
import sys

from PIL import Image

DOCS = pathlib.Path(__file__).parent.parent / 'docs'


def main():
    made = pathlib.Path(sys.argv[1])

    for language in sorted(folder.name for folder in DOCS.iterdir() if folder.is_dir()):
        pictures = sorted((made / language / 'manual').glob('*.png'))

        if not pictures:
            sys.exit(f'There is no picture in {made / language / "manual"}.')

        for picture in pictures:
            colours = Image.open(picture).convert('RGB')
            to = DOCS / language / picture.name
            colours.quantize(256, method=Image.Quantize.MAXCOVERAGE, kmeans=4, dither=Image.Dither.NONE).save(to, optimize=True)
            print(to.relative_to(DOCS), f'{to.stat().st_size:,} bytes')


if __name__ == '__main__':
    main()
