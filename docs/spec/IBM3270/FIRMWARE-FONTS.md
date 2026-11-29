# IBM APL dots from 3274 control unit firmware

Worked out 29 November 2026. RetroTerm draws 39 of the 50 code page 310 (APL) characters the screen
font lacks from IBM's own dots, taken from 3274 control unit firmware; the other 11 keep RetroTerm's
own drawings (`AplGlyphs`). The dots are in `src\RetroTerm.Core\Fonts\IbmAplGlyphs.Table.cs`; the
firmware itself is not in this repository. The IBM 3191 character ROM, which has no APL at all, is
described in `ROM-3191.md`.

## Where the dots come from

| | |
|---|---|
| Diskette | `ra513046` in bitsavers `/bits/IBM/3274/floppy/`, label "LOAD 3290 D41.00, 3179G 3192G D30.5" |
| Same data | the 3174 diskette `DSL_FC9021_N52.0`, flat image offset X'8668' |
| Font block | X'522C0' to X'53A54' in the de-interleaved ("logical") image |

## The format

Worked out by another session (its notes are the basis of this section), checked here only as far
as the glyph shapes go (see "How the codes were matched").

- **Disk order.** Track 0 has 26 sectors of 128 bytes, every other track 8 sectors of 512 bytes. In
  each 8-sector track the file order is sectors 1, 5, 2, 6, 3, 7, 4, 8 (2:1 interleave). In that
  order 6 036 bytes of font data are identical to the 3174 image at X'8668', except 16 bytes that
  are the two-byte address fields of the font headers.
- **Glyph.** A two-byte big-endian row mask (bit 15 the top row, bit 0 row 16; a 0 bit is a blank
  row), then one record per stored row. A row record is (W + 1) / 8 bytes rounded up, W being the
  font's width in dots: 1 byte for W = 5 or 7, 2 bytes for W = 9. The top W bits are the dots, the
  leftmost dot in the highest bit; the low bits left over are a repeat count (the row is used
  1 + count times). Glyphs follow each other with no index; a mask of 0000 is a blank glyph.
- **Font header.** 9 bytes (fonts A and D) or 15 bytes (B, C, E, F) with the width, the height, a
  glyph count and the first code. For B, C and E the count says X'C0' but fewer glyphs are stored
  before the next header; why is not known. Other header fields are not understood.

## The fonts on the diskette

| Font | Dots | Glyphs | What | Used |
|---|---|---|---|---|
| A | 9 x 16 | 64 | status-line (line 25) symbols | No (line 25 is drawn from the 3191 ROM) |
| B | 7 x 16 | 184 | Latin text, the 3274's internal order | No (text is drawn from the 3191 ROM) |
| C | 7 x 16 | 144 | APL: glyph = IBM chart code + X'10', chart codes X'30'-X'BF' (GA27-3831-02 p. 6-3) | **Yes**, 38 glyphs |
| D | 9 x 16 | 25 | the APL and box glyphs that touch the cell edges, followed by a code list (chart code + 1) | **Yes**, 1 glyph (⍉) |
| E | 5 x 11 | 184 | small Latin text | No |
| F, G | 5 x 12 | 5 + 149 | a small APL set | No |

Chart codes X'39' and X'7F' come out of font C as solid blocks; they are not among the 50.

## How the codes were matched

RetroTerm numbers its 50 by the code page 310 byte (the byte after Graphic Escape). IBM's font is
numbered by the character-generator chart, a different numbering. Each of the 50 was found on the
chart (GA27-3831-02 p. 6-3, "APL/APL2 Character Generator") by its shape, and the font glyph at
chart code + X'10' was then looked at, dot by dot, to confirm it is that character. The table is in
the extraction script below and in a comment on every entry of `IbmAplGlyphs.Table.cs`.

Kept as RetroTerm's own drawing, 11:

| Code page 310 | Character | Why |
|---|---|---|
| X'70' | ⋄ | APL2 only (blackened corner on the chart), not in font C |
| X'73' | ⌻ | APL2 only |
| X'74' | ⍸ | APL2 only |
| X'75' | ⍷ | APL2 only |
| X'76' | ⊢ | APL2 only |
| X'77' | ⊣ | APL2 only |
| X'83' | ⎸ | a bar graphic on the cell's left edge; font C's edge lines are 7 dots wide and would not reach a 9-dot cell's edge, and font D has none |
| X'84' | ⎹ | the same on the right edge |
| X'CC' | ⌷ | APL2 only |
| X'CE' | ⍂ | APL2 only |
| X'EC' | ∵ | APL2 only |

## A 7-dot glyph in the 9-dot cell

Font C is 7 dots wide, the 3270 cell 9. RetroTerm puts a font C glyph in dot columns 1 to 7, one
blank column on each side. Why: font D, IBM's 9-dot set, draws its centred glyph (the cross ┼) with
the upright in column 4, the middle of 9; a centred font C glyph (+, |) has its upright in its own
column 3, the middle of 7; one column of offset puts both on column 4. It is also where the 3191
ROM's letters sit (`ROM-3191.md`, "The 9th column"). This is a reading of IBM's two fonts, not a
documented rule.

## Extraction

A one-time step in a scratch folder, not shipped code. It reads the decoded font dumps
(`C_apl_7x16.txt` and `D_apl_overlay_9x16.txt`, each glyph written as its code, its logical offset,
its row mask and 16 rows of `#` and `.`), and writes `IbmAplGlyphs.Table.cs`. It prints the count
(39) and the SHA-256 of the table, computed over each entry's code page 310 byte, its character
as UTF-16 little-endian and its 16 rows of 9 as ASCII:
`fd491ffec025ada47aac64ef35fb3008e5ab9dc8b8bab7bb26effc5a4973eaa3`.
`IbmAplGlyphTests.TheTableIsTheOneTheExtractionProduced` computes the same sum from the source.

```python
# One-time extraction of IBM's APL dots from the 3274 firmware diskette ra513046 (decoded font
# dumps C_apl_7x16.txt and D_apl_overlay_9x16.txt) into C# source.
# Usage: python -I extract_apl.py <dir with the two .txt dumps> <out.cs>
# Method and font list: docs/spec/IBM3270/FIRMWARE-FONTS.md.
import hashlib, re, sys

src = sys.argv[1]


def load(name):
    t = open(src + '/' + name, encoding='utf-8').read()
    g = {}
    for m in re.finditer(r'^([0-9A-F]{2}) at logical (0x[0-9a-f]+) mask ([0-9a-f]{4})\n((?:[#.]+\n){16})', t, re.M):
        g[m.group(1)] = (int(m.group(2), 16), m.group(4).split())
    return g


C = load('C_apl_7x16.txt')
D = load('D_apl_overlay_9x16.txt')
assert len(C) == 144 and len(D) == 25

# Code page 310 byte (the byte after Graphic Escape), character, IBM registry name (as in
# AplGlyphs.cs), IBM chart code (GA27-3831-02 p. 6-3), font and glyph in that font.
# Font C glyph = chart + 0x10. Font D glyph = position in D's code list (chart + 1).
M = [
    (0x71, '∧', 'Up Caret (and)', 0xAC, 'C'),
    (0x78, '∨', 'Down Caret (or)', 0xAD, 'C'),
    (0x80, '∼', 'Tilde', 0xBD, 'C'),
    (0x8D, '⌈', 'Up Stile', 0x43, 'C'),
    (0x8E, '⌊', 'Down Stile', 0x44, 'C'),
    (0x90, '⎕', 'Quad', 0x46, 'C'),
    (0x9A, '⊃', 'Right Shoe', 0x47, 'C'),
    (0x9B, '⊂', 'Left Shoe', 0x48, 'C'),
    (0x9C, '⌑', 'Lozenge', 0x7B, 'C'),
    (0xA4, 'ₙ', 'n Small Subscript', 0x9A, 'C'),
    (0xAB, '∪', 'Down Shoe (cup)', 0x4D, 'C'),
    (0xAC, '⊥', 'Down Tack (base)', 0x4E, 'C'),
    (0xAF, '∘', 'Jot (null)', 0x51, 'C'),
    (0xB0, '⍺', 'Alpha', 0x52, 'C'),
    (0xB1, '∊', 'Epsilon', 0x53, 'C'),
    (0xB2, '⍳', 'Iota', 0x54, 'C'),
    (0xB3, '⍴', 'Rho', 0x55, 'C'),
    (0xB4, '⍵', 'Omega', 0x56, 'C'),
    (0xBA, '∇', 'Del', 0x5A, 'C'),
    (0xBC, '⊤', 'Up Tack (top)', 0x5C, 'C'),
    (0xBF, '∣', 'Stile', 0x5F, 'C'),
    (0xCA, '⍲', 'Up Caret Tilde (nand)', 0xAA, 'C'),
    (0xCB, '⍱', 'Down Caret Tilde (nor)', 0xAB, 'C'),
    (0xCD, '⌽', 'Circle Stile', 0xAE, 'C'),
    (0xCF, '⍉', 'Circle Slope', 0xAF, 'D'),
    (0xDA, '⌶', 'Down Tack Up Tack (I-beam)', 0xB2, 'C'),
    (0xDC, '⍒', 'Del Stile', 0xB6, 'C'),
    (0xDD, '⍋', 'Delta Stile', 0xB7, 'C'),
    (0xDE, '⍞', 'Quad Quote', 0xBA, 'C'),
    (0xDF, '⍝', 'Up Shoe Null (lamp)', 0xBB, 'C'),
    (0xEA, '⌿', 'Slash Bar', 0xBE, 'C'),
    (0xEB, '⍀', 'Slope Bar', 0xBF, 'C'),
    (0xED, '⊖', 'Circle Bar', 0xA4, 'C'),
    (0xEE, '⌹', 'Quad Divide (domino)', 0xA5, 'C'),
    (0xEF, '⍕', 'Up Tack Jot (top null)', 0xA8, 'C'),
    (0xFB, '⍫', 'Del Tilde', 0xA6, 'C'),
    (0xFC, '⍙', 'Delta Underbar', 0x80, 'C'),
    (0xFD, '⍟', 'Circle Star (log)', 0xA7, 'C'),
    (0xFE, '⍎', 'Down Tack Jot (base null)', 0xA9, 'C'),
]
DCODES = [0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F, 0x10, 0x12, 0x13, 0x14, 0x15, 0x29, 0x5F, 0x70,
          0x8C, 0x8D, 0x8E, 0x8F, 0x9C, 0x9D, 0x9E, 0xB0, 0xB9, 0xBA]

entries = []
for code, ch, name, chart, font in M:
    if font == 'C':
        idx = chart + 0x10
        off, rows = C['%02X' % idx]
        assert all(len(r) == 7 for r in rows)
        # A 7-dot glyph sits in dot columns 1 to 7 of the 9-dot cell (FIRMWARE-FONTS.md).
        rows9 = ['.' + r + '.' for r in rows]
    else:
        idx = DCODES.index(chart + 1)
        off, rows = D['%02X' % idx]
        assert all(len(r) == 9 for r in rows)
        rows9 = rows
    entries.append((code, ch, name, chart, font, idx, off, rows9))

h = hashlib.sha256()
for code, ch, name, chart, font, idx, off, rows in entries:
    h.update(bytes([code]))
    h.update(ch.encode('utf-16-le'))
    for r in rows:
        h.update(r.encode('ascii'))
pin = h.hexdigest()

out = []
w = out.append
w('//')
w('// SPDX-License-Identifier: MIT')
w('// Copyright (c) 1985-2026 Ronny Hansen')
w('// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm')
w('// RetroTerm — Connecting today\'s machines to yesterday\'s systems')
w('//')
w('')
w('// The dot patterns below were extracted from IBM 3274 control unit firmware: diskette image')
w('// ra513046 (bitsavers /bits/IBM/3274/floppy/, label "LOAD 3290 D41.00, 3179G 3192G D30.5"). The')
w('// same font data is on the 3174 diskette DSL_FC9021_N52.0 at flat offset X\'8668\'. "C" is the')
w('// 7-dot APL font (glyph = IBM chart code + X\'10\', GA27-3831-02 p. 6-3), "D" the 9-dot set of')
w('// APL glyphs that touch the cell edges. Each entry gives the logical offset of its glyph in the')
w('// de-interleaved diskette image. The format and how it was decoded:')
w('// docs\\spec\\IBM3270\\FIRMWARE-FONTS.md. The firmware itself is not in this repository.')
w('// GENERATED by that extraction; do not edit by hand. IbmAplGlyphsTests pins the table.')
w('')
w('namespace RetroTerm.Core.Fonts')
w('{')
w('    // The glyph table; the class is documented in IbmAplGlyphs.cs.')
w('    public static partial class IbmAplGlyphs')
w('    {')
w('        /// <summary>')
w('        /// SHA-256 of the table, as the extraction computed it: for each entry in order its code')
w('        /// page 310 byte, its character as UTF-16 little-endian and its 16 rows of 9 as ASCII.')
w('        /// </summary>')
w('        public const string TableSha256 = "%s";' % pin)
w('')
w('        private static readonly IbmAplGlyph[] Table =')
w('        {')
for code, ch, name, chart, font, idx, off, rows in entries:
    w("            // Code page 310 X'%02X' %s: IBM chart X'%02X', font %s glyph X'%02X', logical offset X'%X'" % (code, name, chart, font, idx, off))
    w("            new IbmAplGlyph(0x%02X, '\\u%04X', \"%s\", new[]" % (code, ord(ch), name))
    w('            {')
    for r in rows:
        w('                "%s",' % r)
    w('            }),')
w('        };')
w('    }')
w('}')
open(sys.argv[2], 'w', encoding='utf-8', newline='\n').write('\n'.join(out) + '\n')
print(len(entries), pin)
```
