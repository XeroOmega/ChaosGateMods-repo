namespace UiMenu;

/// <summary>Finding the list in a captured page's texts.</summary>
internal static class PageRows
{
    /// <summary>The rows of the game's list: the texts that start in the column most texts start in, top to bottom
    /// (one per line), cut to the longest run of evenly spaced lines (a heading or a footer in the same column sits
    /// further away).</summary>
    internal static List<ScreenHook.Text> ListRows(IReadOnlyList<ScreenHook.Text> texts)
    {
        var lines = new List<ScreenHook.Text>();
        if (texts.Count == 0)
            return lines;
        var column = texts.GroupBy(t => MathF.Round(t.X / 4f)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First();
        foreach (var t in column.OrderBy(t => t.Y))
            if (lines.Count == 0 || t.Y - lines[^1].Y > 4f)
                lines.Add(t);
        if (lines.Count < 3)
            return lines;
        var gaps = new List<float>();
        for (var i = 1; i < lines.Count; i++)
            gaps.Add(lines[i].Y - lines[i - 1].Y);
        var sorted = gaps.OrderBy(g => g).ToList();
        var step = sorted[(sorted.Count - 1) / 2];   // the lower median: headings and footers add the big gaps
        int bestStart = 0, bestLen = 1, start = 0;
        for (var i = 1; i <= lines.Count; i++)
        {
            if (i < lines.Count && lines[i].Y - lines[i - 1].Y <= step * 1.5f)
                continue;
            if (i - start > bestLen)
                (bestStart, bestLen) = (start, i - start);
            start = i;
        }
        return lines.GetRange(bestStart, bestLen);
    }

    /// <summary>The row the game shows as chosen: the one row in a colour none of the others have (its highlight), or
    /// -1 when the rows don't tell.</summary>
    internal static int LitRow(IReadOnlyList<ScreenHook.Text> rows)
    {
        if (rows.Count < 2)
            return -1;
        var odd = rows.Select((t, i) => (t, i)).GroupBy(x => x.t.Colour).Where(g => g.Count() == 1).ToList();
        return odd.Count == 1 && rows.Count > 2 ? odd[0].First().i : -1;
    }

}
