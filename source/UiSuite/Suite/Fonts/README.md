# Fonts

`BIZUDGothic-Regular-subset.ttf` and `BIZUDGothic-Bold-subset.ttf`: BIZ UD Gothic (the font HD Text draws the game's
text with), from https://github.com/google/fonts/tree/main/ofl/bizudgothic, under the SIL Open Font License 1.1
(`BIZUDGothic-OFL.txt`). Subset to Latin (with Latin Extended-A), Greek and Cyrillic (the game's Shift-JIS has both), punctuation, letter-like
symbols, arrows, maths, enclosed numbers, box drawing, shapes, miscellaneous symbols, CJK punctuation and full-width
ASCII with fontTools (2026-12-25; before that without Greek, Cyrillic, maths, box drawing and most symbols):

    pyftsubset BIZUDGothic-Regular.ttf --unicodes="U+0020-007E,U+00A0-00FF,U+0100-017F,U+0370-03FF,U+0400-045F,U+2010-2027,U+2030-203A,U+20AC,U+2100-2122,U+2190-21FF,U+2200-22FF,U+2460-24FF,U+2500-257F,U+25A0-25FF,U+2600-26FF,U+3000-303F,U+30FB,U+FF01-FF5E" --no-hinting --desubroutinize --drop-tables+=DSIG,GSUB,GPOS --name-IDs='*'

Both are embedded in UiSuite.dll with the license (fonts/...).
