# /// script
# requires-python = ">=3.14"
# dependencies = ["fonttools"]
# ///
"""Makes the Medium and Bold of the UI from Cabin, with digits that all have one width.

The source is the variable font of the official Google Fonts repository.

    uv run tools/build_ui_font.py Cabin-Variable.ttf src/NexusClash.Game/Game/Ui/Kit/Fonts

Its licence (OFL, no reserved font name) allows that as long as OFL-Cabin.txt stays beside them.
"""

import sys
from pathlib import Path

from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

DIGIT_WIDTH = 1200
LEAST_SIDE = 60
WEIGHTS = {"Medium": 500, "Bold": 700}
PAIR_POSITIONS = 2


def widen_digits(font: TTFont, digits: list[str]) -> None:
    glyphs = font.getGlyphSet()
    for digit in digits:
        bounds = BoundsPen(glyphs)
        glyphs[digit].draw(bounds)
        left, _, right, _ = bounds.bounds
        scale = min(1, (DIGIT_WIDTH - 2 * LEAST_SIDE) / (right - left))
        shift = (DIGIT_WIDTH - (right - left) * scale) / 2 - left * scale
        pen = TTGlyphPen(glyphs)
        glyphs[digit].draw(TransformPen(pen, (scale, 0, 0, 1, shift, 0)))
        glyph = pen.glyph()
        font["glyf"][digit] = glyph
        glyph.recalcBounds(font["glyf"])
        font["hmtx"][digit] = (DIGIT_WIDTH, glyph.xMin)


def drop_digit_kerning(font: TTFont, digits: set[str]) -> None:
    for lookup in font["GPOS"].table.LookupList.Lookup:
        for table in lookup.SubTable:
            pairs = getattr(table, "ExtSubTable", table)
            if pairs.LookupType != PAIR_POSITIONS:
                continue
            first = pairs.Coverage.glyphs
            if pairs.Format == 1:
                kept = [
                    (glyph, seconds)
                    for glyph, seconds in zip(first, pairs.PairSet, strict=True)
                    if glyph not in digits
                ]
                pairs.Coverage.glyphs = [glyph for glyph, _ in kept]
                pairs.PairSet = [seconds for _, seconds in kept]
                pairs.PairSetCount = len(kept)
                for seconds in pairs.PairSet:
                    seconds.PairValueRecord = [
                        pair for pair in seconds.PairValueRecord if pair.SecondGlyph not in digits
                    ]
                    seconds.PairValueCount = len(seconds.PairValueRecord)
            else:
                pairs.Coverage.glyphs = [glyph for glyph in first if glyph not in digits]
                for classes in (pairs.ClassDef1, pairs.ClassDef2):
                    for digit in digits:
                        classes.classDefs.pop(digit, None)


def main() -> None:
    source, folder = Path(sys.argv[1]), Path(sys.argv[2])
    for name, weight in WEIGHTS.items():
        font = instancer.instantiateVariableFont(TTFont(source), {"wght": weight, "wdth": 100})
        digits = [font.getBestCmap()[ord(digit)] for digit in "0123456789"]
        widen_digits(font, digits)
        drop_digit_kerning(font, set(digits))
        family = "NexusClash Cabin"
        for record in font["name"].names:
            if record.nameID in (1, 16):
                record.string = family
            elif record.nameID == 4:
                record.string = f"{family} {name}"
            elif record.nameID == 6:
                record.string = f"NexusClashCabin-{name}"
        font.save(folder / f"Cabin-{name}.ttf")


if __name__ == "__main__":
    main()
