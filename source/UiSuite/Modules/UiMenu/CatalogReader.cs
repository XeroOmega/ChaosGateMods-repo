namespace UiMenu;

internal static class CatalogReader
{
    /// <summary>The catalog from the exe's read-only data, with the items the client defines in its code.</summary>
    public static Catalog Read(List<MenuHook.Section> secs, Func<MenuHook.Section, byte[]> read)
    {
        var rdata = secs.FirstOrDefault(s => s.Name == ".rdata");
        var text = secs.FirstOrDefault(s => s.Name == ".text");
        var rd = read(rdata);
        var cat = Catalog.Parse(rd);
        if (text.Size > 0)
            cat.AddItems(XeroMods.CodeItems.Find(read(text), text.Rva, rd, rdata.Rva).Select(i => (i.Category, i.Id, i.Name, i.Description)));
        return cat;
    }
}
