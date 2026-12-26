using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// The shop window's symbols: a gold coin in place of "GP" after a price ("300 coin x6" with the amount), and a bag in
/// place of "Possess" (what you have), put beside the price on one row at the top of the right column. A mark in a
/// cell's text stands for its symbol, drawn where the mark is.
/// </summary>
internal sealed partial class Plugin
{
    private const char CoinMark = '\u0001', BagMark = '\u0002';

    private static bool IsSymbol(string v) => v.IndexOf(CoinMark) >= 0 || v.IndexOf(BagMark) >= 0;

    /// <summary>A symbol's width with its gaps, at text size <paramref name="fs"/>.</summary>
    private static float SymbolW(float fs, float s) => fs * 0.95f + 6f * s;

    /// <summary>A cell's width: its text pieces and its symbols (the text font pushed at <paramref name="fs"/>).</summary>
    private static float SymbolTextW(string v, float fs, float s)
    {
        var w = 0f;
        foreach (var part in v.Split(CoinMark, BagMark))
            if (part.Length > 0)
                w += SuiteText.Calc(part).X;
        return w + v.Count(c => c is CoinMark or BagMark) * SymbolW(fs, s);
    }

    private static void ShopSymbols(List<List<Cell>> rows)
    {
        // "100 GP" -> 100 and a coin, where "GP" was.
        foreach (var r in rows)
            for (var i = 0; i < r.Count; i++)
                if (r[i].Value.EndsWith(" GP", StringComparison.Ordinal) && Digits(r[i].Value[..^3].Trim()))
                    r[i] = r[i] with { Value = r[i].Value[..^3].Trim() + CoinMark };

        // "Money 80975 coin" -> "80975 coin": the coin says what it is; the amount takes the word's place.
        foreach (var r in rows)
        {
            var mi = r.FindIndex(c => c.Value.Trim().Equals("Money", StringComparison.OrdinalIgnoreCase));
            if (mi < 0 || r.FindIndex(mi + 1, c => c.Value.Contains(CoinMark)) is not (var ci and >= 0))
                continue;
            var label = r[mi];
            r[ci] = r[ci] with { X = label.X, End = label.X + (r[ci].End - r[ci].X), Number = false };
            r.RemoveAt(mi);
        }

        // The price with the amount after it: "300 coin x6" (the right column's price row: a price and a count).
        var priceRow = -1;
        for (var ri = 0; ri < rows.Count && priceRow < 0; ri++)
        {
            var r = rows[ri];
            var pi = r.FindIndex(c => c.X >= ShopRightX && c.Value.EndsWith(CoinMark));
            if (pi < 0)
                continue;
            priceRow = ri;
            var qi = r.FindIndex(pi + 1, c => c.Number && Digits(c.Value));
            if (qi < 0)
                continue;
            r[pi] = r[pi] with { Value = r[pi].Value + "x" + r[qi].Value, End = r[qi].End };
            r.RemoveAt(qi);
        }

        // "Possess 13" -> a bag and 13, beside the price (on its own row when there is no price). Its number may be in
        // the same text, the same row, or the row the game puts just under it.
        for (var ri = 0; ri < rows.Count; ri++)
        {
            var r = rows[ri];
            var li = r.FindIndex(c => c.Value.StartsWith("Possess", StringComparison.OrdinalIgnoreCase));
            if (li < 0)
                continue;
            var label = r[li];
            var rest = label.Value["Possess".Length..].TrimStart(':', 'e', 's', ' ').Trim();
            string? number = Digits(rest) ? rest : null;
            if (number == null && r.FindIndex(li + 1, c => Digits(c.Value)) is var ni and >= 0)
            {
                number = r[ni].Value;
                r.RemoveAt(ni);
            }
            else if (number == null && ri + 1 < rows.Count && rows[ri + 1].Count == 1 && Digits(rows[ri + 1][0].Value)
                     && rows[ri + 1][0].Y - label.Y < 24)
            {
                number = rows[ri + 1][0].Value;
                rows.RemoveAt(ri + 1);
            }
            if (number == null)
                return;
            r.RemoveAt(li);
            if (r.Count == 0)
                rows.RemoveAt(ri);
            var bag = label with { Value = BagMark + number, Number = false };
            var price = priceRow >= 0 ? rows.FindIndex(x => x.Any(c => c.X >= ShopRightX && c.Value.Contains(CoinMark))) : -1;
            if (price >= 0)
            {
                var end = rows[price].Where(c => c.X >= ShopRightX).Max(c => c.End);
                rows[price].Add(bag with { X = end + 30, End = end + 30 + 12 * number.Length, Y = rows[price][0].Y });
            }
            else
                rows.Insert(Math.Min(ri, rows.Count), new List<Cell> { bag with { End = label.X + 12 * number.Length } });
            return;
        }
    }

    /// <summary>A cell's text with its symbols where their marks are.</summary>
    private void ShopCellText(Vector2 at, Vector4 colour, string v, float fs, float s)
    {
        if (!IsSymbol(v))
        {
            SuiteText.Text(at, colour, v, Font.Body, fs);
            return;
        }
        var x = at.X;
        var part = new System.Text.StringBuilder();
        void Flush()
        {
            if (part.Length == 0)
                return;
            var t = part.ToString();
            SuiteText.Text(new Vector2(x, at.Y), colour, t, Font.Body, fs);
            x += SuiteText.Measure(t, Font.Body, fs).X;
            part.Clear();
        }
        foreach (var ch in v)
        {
            if (ch is CoinMark or BagMark)
            {
                Flush();
                ShopSymbol(ch, new Vector2(x + 3f * s, at.Y + fs * 0.04f), fs * 0.95f, colour.W);
                x += SymbolW(fs, s);
            }
            else
                part.Append(ch);
        }
        Flush();
    }

    /// <summary>A gold coin or a bag, <paramref name="size"/> square at <paramref name="at"/>.</summary>
    private static void ShopSymbol(char kind, Vector2 at, float size, float alpha, bool foreground = false)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * size;
        if (kind == CoinMark)
        {
            var gold = new Vector4(0.96f, 0.76f, 0.22f, alpha);
            var dark = new Vector4(0.62f, 0.42f, 0.08f, alpha);
            var light = new Vector4(1f, 0.93f, 0.6f, alpha);
            var r = size * 0.46f;
            var c = P(0.5f, 0.5f);
            ChaosGate.Draw.RectFilled(c - new Vector2(r), c + new Vector2(r), gold, r, foreground);
            ChaosGate.Draw.Rect(c - new Vector2(r), c + new Vector2(r), dark, r, Math.Max(1f, size * 0.07f), foreground);
            var ri = r * 0.6f;
            ChaosGate.Draw.Rect(c - new Vector2(ri), c + new Vector2(ri), dark with { W = 0.7f * alpha }, ri, Math.Max(1f, size * 0.06f), foreground);
            ChaosGate.Draw.Line(P(0.33f, 0.28f), P(0.45f, 0.2f), light, Math.Max(1f, size * 0.07f), foreground);
            return;
        }
        var brown = new Vector4(0.66f, 0.45f, 0.24f, alpha);
        var top = new Vector4(0.78f, 0.58f, 0.34f, alpha);
        var edge = new Vector4(0.36f, 0.22f, 0.1f, alpha);
        var tie = new Vector4(0.96f, 0.76f, 0.22f, alpha);
        // The sack, its neck, the flared top and the tie.
        ChaosGate.Draw.RectFilled(P(0.12f, 0.4f), P(0.88f, 1f), brown, size * 0.3f, foreground);
        ChaosGate.Draw.Rect(P(0.12f, 0.4f), P(0.88f, 1f), edge, size * 0.3f, Math.Max(1f, size * 0.06f), foreground);
        ChaosGate.Draw.Polygon(new[] { P(0.36f, 0.44f), P(0.64f, 0.44f), P(0.58f, 0.24f), P(0.42f, 0.24f) }, brown, foreground);
        ChaosGate.Draw.Polygon(new[] { P(0.26f, 0.04f), P(0.74f, 0.04f), P(0.6f, 0.24f), P(0.4f, 0.24f) }, top, foreground);
        ChaosGate.Draw.Line(P(0.36f, 0.3f), P(0.64f, 0.3f), tie, Math.Max(1f, size * 0.09f), foreground);
    }
}
