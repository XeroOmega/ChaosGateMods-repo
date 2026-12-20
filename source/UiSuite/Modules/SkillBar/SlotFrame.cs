namespace SkillBar;

/// <summary>A slot border (from Xero's pictures, 2026-12-20, at half size): its size, the columns that stretch or
/// shrink with the slot (S0..S1, plain lines), the diamond's centre and half height (the SP number goes there) and the
/// clear box on the wide side (button and name). Measured by Frames/frames.py; pixels of the stored picture.</summary>
internal sealed record SlotFrame(string Name, string File, int W, int H, int S0, int S1, float Cx, float Cy, float Dr,
    int Ix0, int Ix1, int Iy0, int Iy1)
{
    public static readonly SlotFrame[] All =
    {
        new("Glyph red", "frame00.png", 398, 88, 206, 264, 43.0f, 43.5f, 43.5f, 87, 371, 26, 61),
        new("Glyph orange 1", "frame01.png", 398, 88, 207, 248, 43.0f, 43.5f, 43.5f, 87, 371, 27, 61),
        new("Glyph cyan", "frame02.png", 398, 88, 190, 264, 43.0f, 43.5f, 43.5f, 87, 371, 26, 61),
        new("Glyph orange 2", "frame03.png", 398, 89, 190, 264, 43.0f, 44.0f, 44.0f, 87, 371, 27, 62),
        new("Glyph blue", "frame04.png", 398, 88, 211, 258, 43.0f, 43.5f, 43.5f, 87, 371, 27, 61),
        new("Glyph indigo", "frame05.png", 398, 87, 302, 340, 43.0f, 43.0f, 43.0f, 87, 371, 26, 61),
        new("Steel cyan", "frame06.png", 364, 82, 190, 225, 40.0f, 40.5f, 40.5f, 82, 335, 24, 57),
        new("Steel pink", "frame07.png", 364, 82, 214, 230, 40.0f, 40.5f, 40.5f, 81, 335, 24, 58),
        new("Steel orange", "frame08.png", 364, 82, 301, 327, 40.0f, 40.5f, 40.5f, 82, 335, 25, 58),
        new("Steel green", "frame09.png", 364, 83, 154, 253, 40.0f, 41.0f, 41.0f, 82, 335, 25, 58),
        new("Steel purple", "frame10.png", 364, 82, 154, 195, 40.0f, 40.5f, 40.5f, 82, 335, 24, 58),
        new("Steel silver", "frame11.png", 364, 82, 199, 258, 40.0f, 40.5f, 40.5f, 82, 335, 24, 57),
        new("Rune pink", "frame12.png", 395, 64, 156, 273, 29.0f, 31.5f, 31.5f, 71, 371, 17, 46),
        new("Rune teal 1", "frame13.png", 395, 64, 154, 219, 29.0f, 31.5f, 31.5f, 71, 371, 17, 46),
        new("Rune silver 1", "frame14.png", 395, 64, 161, 195, 29.0f, 31.5f, 31.5f, 71, 371, 17, 46),
        new("Rune lime", "frame15.png", 395, 64, 190, 239, 29.0f, 31.5f, 31.5f, 71, 371, 17, 46),
        new("Rune silver 2", "frame16.png", 395, 64, 157, 189, 29.0f, 31.5f, 31.5f, 71, 371, 17, 47),
        new("Rune orange", "frame17.png", 395, 64, 156, 274, 29.0f, 31.5f, 31.5f, 71, 371, 17, 46),
        new("Rune silver 3", "frame18.png", 395, 65, 234, 269, 29.0f, 32.0f, 32.0f, 71, 371, 18, 47),
        new("Rune teal 2", "frame19.png", 395, 64, 158, 197, 29.0f, 31.5f, 31.5f, 71, 371, 17, 46),
        new("Bright Rune cyan", "frame20.png", 386, 66, 275, 347, 33.0f, 32.5f, 31.5f, 65, 360, 20, 46),
        new("Bright Rune red", "frame21.png", 386, 66, 292, 347, 33.0f, 32.5f, 31.5f, 65, 360, 20, 46),
        new("Bright Rune orange", "frame22.png", 386, 66, 156, 224, 33.0f, 32.5f, 31.5f, 65, 360, 17, 49),
        new("Bright Rune teal", "frame23.png", 386, 66, 79, 113, 33.0f, 32.5f, 31.5f, 65, 360, 20, 46),
        new("Bright Rune purple", "frame24.png", 386, 66, 274, 347, 33.0f, 32.5f, 31.5f, 65, 361, 20, 45),
        new("Bright Rune silver", "frame25.png", 386, 66, 68, 131, 33.0f, 32.5f, 31.5f, 65, 360, 20, 46),
        new("Bright Rune pink", "frame26.png", 385, 65, 73, 152, 33.0f, 31.5f, 31.5f, 65, 360, 19, 45),
        new("Bright Rune blue", "frame27.png", 386, 66, 68, 126, 33.0f, 32.5f, 31.5f, 65, 360, 20, 46),
        new("Ornate pink 1", "frame28.png", 398, 68, 206, 262, 33.0f, 34.5f, 32.5f, 94, 355, 19, 51),
        new("Ornate cyan", "frame29.png", 397, 65, 174, 261, 32.0f, 32.0f, 32.0f, 97, 340, 17, 48),
        new("Ornate green", "frame30.png", 398, 65, 226, 276, 32.0f, 32.0f, 32.0f, 79, 360, 17, 48),
        new("Ornate purple", "frame31.png", 398, 65, 230, 267, 32.0f, 32.0f, 32.0f, 94, 347, 17, 49),
        new("Ornate pink 2", "frame32.png", 397, 65, 178, 254, 32.0f, 32.0f, 32.0f, 89, 345, 17, 49),
        new("Ornate red", "frame33.png", 397, 67, 171, 275, 33.0f, 33.0f, 33.0f, 92, 347, 18, 49),
        new("Ornate orange", "frame34.png", 398, 67, 189, 224, 33.0f, 33.0f, 33.0f, 96, 342, 17, 49),
        new("Tech orange 1", "frame35.png", 408, 86, 109, 130, 42.0f, 42.5f, 42.5f, 87, 380, 24, 62),
        new("Tech orange 2", "frame36.png", 408, 87, 324, 348, 42.0f, 43.0f, 43.0f, 87, 380, 24, 62),
        new("Tech orange 3", "frame37.png", 408, 87, 110, 144, 43.0f, 43.0f, 43.0f, 87, 380, 24, 62),
        new("Tech cyan 1", "frame38.png", 408, 87, 213, 228, 43.0f, 43.0f, 43.0f, 87, 380, 24, 62),
        new("Tech cyan 2", "frame39.png", 408, 86, 109, 145, 42.0f, 42.5f, 42.5f, 87, 380, 24, 62),
        new("Tech orange 4", "frame40.png", 408, 86, 268, 281, 42.0f, 42.5f, 42.5f, 87, 380, 24, 62),
        new("Tech blue", "frame41.png", 408, 86, 220, 244, 42.0f, 42.5f, 42.5f, 87, 380, 24, 62),
        new("Tech indigo", "frame42.png", 408, 86, 224, 244, 42.0f, 42.5f, 42.5f, 87, 380, 24, 62),
    };
}
