namespace UiSuite;

/// <summary>A window frame (from Xero's pictures, 2026-12-20, at half size, cropped to the frame): its size, the columns
/// (Sx0..Sx1) and rows (Sy0..Sy1) that stretch or shrink with the window, and how thick its edge is (Edge). The middle is
/// clear. Measured by Frames/windows.py; pixels of the stored picture.</summary>
internal sealed record WindowFrame(string Name, string File, int W, int H, int Sx0, int Sx1, int Sy0, int Sy1, int Edge)
{
    public static readonly WindowFrame[] All =
    {
        new("Circuit red 1", "window00.png", 200, 178, 79, 108, 76, 87, 15),
        new("Circuit orange 1", "window01.png", 200, 178, 76, 102, 89, 103, 15),
        new("Circuit cyan", "window02.png", 200, 178, 79, 115, 76, 100, 15),
        new("Circuit orange 2", "window03.png", 200, 178, 78, 119, 75, 100, 15),
        new("Circuit red 2", "window04.png", 200, 178, 60, 67, 77, 105, 15),
        new("Circuit lime", "window05.png", 200, 178, 84, 108, 76, 102, 15),
        new("Neon cyan", "window06.png", 181, 177, 76, 85, 56, 120, 13),
        new("Neon teal", "window07.png", 181, 177, 71, 105, 57, 120, 13),
        new("Neon red", "window08.png", 181, 177, 56, 70, 77, 120, 13),
        new("Neon purple", "window09.png", 181, 177, 100, 114, 56, 120, 13),
        new("Neon orange", "window10.png", 181, 177, 110, 124, 61, 120, 13),
        new("Neon silver", "window11.png", 181, 177, 72, 92, 71, 104, 13),
        new("Ornate pink 1", "window12.png", 135, 131, 54, 76, 52, 81, 15),
        new("Ornate cyan", "window13.png", 135, 130, 50, 65, 50, 80, 15),
        new("Ornate green", "window14.png", 133, 128, 51, 67, 65, 79, 14),
        new("Ornate purple", "window15.png", 135, 130, 48, 62, 69, 81, 14),
        new("Ornate orange 1", "window16.png", 132, 129, 51, 82, 49, 79, 13),
        new("Ornate pink 2", "window17.png", 135, 131, 52, 65, 50, 66, 14),
        new("Ornate red", "window18.png", 136, 131, 50, 87, 48, 80, 15),
        new("Ornate orange 2", "window19.png", 136, 131, 61, 84, 51, 66, 15),
        new("Pixel pink", "window20.png", 169, 169, 66, 95, 70, 99, 19),
        new("Pixel purple", "window21.png", 172, 169, 66, 103, 69, 99, 19),
        new("Pixel cyan", "window22.png", 173, 169, 74, 102, 86, 98, 19),
        new("Pixel lime", "window23.png", 172, 169, 67, 97, 67, 100, 19),
        new("Pixel orange", "window24.png", 173, 169, 70, 105, 69, 95, 19),
        new("Pixel silver", "window25.png", 173, 170, 82, 98, 106, 116, 19),
        // Simple frames drawn by make_simple_frames.py (clean lines that suit any colour theme).
        new("Thin gold", "window26.png", 96, 96, 32, 64, 32, 64, 8),
        new("Thin silver", "window27.png", 96, 96, 32, 64, 32, 64, 8),
        new("Double cyan", "window28.png", 96, 96, 32, 64, 32, 64, 10),
        new("Double gold", "window29.png", 96, 96, 32, 64, 32, 64, 10),
        new("Glow blue", "window30.png", 96, 96, 32, 64, 32, 64, 14),
        new("Glow magenta", "window31.png", 96, 96, 32, 64, 32, 64, 14),
        new("Bevel steel", "window32.png", 96, 96, 32, 64, 32, 64, 8),
        new("Bevel bronze", "window33.png", 96, 96, 32, 64, 32, 64, 8),
        new("Brackets white", "window34.png", 96, 96, 32, 64, 32, 64, 10),
        new("Brackets green", "window35.png", 96, 96, 32, 64, 32, 64, 10),
    };
}
