using System.Numerics;
using ChaosGate;

namespace ChatboxReplacer;

internal sealed partial class Plugin
{
    /// <summary>The settings' defaults, for each row's Reset.</summary>
    private static readonly Config Defaults = new();

    public void DrawSettings()
    {
        var d = Defaults;
        XeroMods.Kit.Card("Chat box", "Drag the tab bar to move it and the corner to size it. With the HUD Layout Editor (1.1.0 or later) it also gets a box there: \"UiSuite/Chat\".");
        var hide = _config.HideGameChat;
        if (XeroMods.Kit.Toggle("Hide the game's own chat", ref hide, d.HideGameChat,
                "Turn this off to see the game's chat next to this one, for example to compare them."))
        {
            _config.HideGameChat = hide;
            Changed();
        }
        var collapsed = _config.Collapsed;
        if (XeroMods.Kit.Toggle("Collapsed", ref collapsed, d.Collapsed) && collapsed != _config.Collapsed)
        {
            _config.Collapsed = collapsed;
            _config.Compact = false;
            if (!collapsed)
                _unread = 0;
            Changed();
        }
        Check("Three lines before collapsing", () => _config.ThreeLineStep, v =>
        {
            _config.ThreeLineStep = v;
            if (!v)
                _config.Compact = false;
        }, d.ThreeLineStep);
        XeroMods.Kit.Note("The collapse button (and key) first shrinks the box to three lines of chat, then to its bar; the bar opens it in full.");
        Check("Grow on new messages", () => _config.GrowOnMessage, v => _config.GrowOnMessage = v, d.GrowOnMessage);
        XeroMods.Kit.Note("A new line makes the box bigger for 3 seconds, then it eases back to its size.");
        Check("Collapse down to the bottom edge", () => _config.CollapseToBottom, v => _config.CollapseToBottom = v, d.CollapseToBottom);
        var key = _config.CollapseKey;
        if (XeroMods.Kit.Choice("Collapse key", ref key, KeyNames, d.CollapseKey))
        {
            _config.CollapseKey = key;
            Changed();
        }
        var idle = _config.CollapseWhenIdle;
        if (XeroMods.Kit.Toggle("Collapse when idle", ref idle, d.CollapseWhenIdle))
        {
            _config.CollapseWhenIdle = idle;
            Changed();
        }
        if (_config.CollapseWhenIdle)
        {
            var secs = _config.IdleSeconds;
            if (XeroMods.Kit.SliderInt("Collapse when idle after", ref secs, 5, 120, "%d s", d.IdleSeconds))
            {
                _config.IdleSeconds = secs;
                Changed();
            }
        }
        var locked = _config.Locked;
        if (XeroMods.Kit.Toggle("Lock position and size", ref locked, d.Locked))
        {
            _config.Locked = locked;
            Changed();
        }
        if (XeroMods.Kit.Action("Position and size", "Reset position and size"))
        {
            _config.X = _config.Y = -1;
            _config.Width = _config.Height = 0;
            Changed();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Look");
        Combo("Shape", Shapes, () => _config.Shape, v => _config.Shape = v, d.Shape);
        if (_config.Shape != ShapeSquare)
            Slider(_config.Shape switch { ShapeRounded or ShapeBubbly => "Roundness", ShapeCut or ShapeAngled => "Corner cut", _ => "Slant" },
                () => _config.Corner, v => _config.Corner = v, 0f, 40f, "%.0f px", d.Corner);
        Combo("Background gradient", Gradients, () => _config.Gradient, v => _config.Gradient = v, d.Gradient);
        if (_config.Gradient != 0)
            Slider("Gradient fade", () => _config.GradientStrength, v => _config.GradientStrength = v, 0f, 1f, "%.2f", d.GradientStrength);
        var skinned = Skinned;
        Slider(skinned ? "Background opacity (Menu Colours)" : "Background opacity", () => skinned ? _config.SkinOpacity : _config.Opacity,
            v => { if (skinned) _config.SkinOpacity = v; else _config.Opacity = v; }, 0f, 1f, "%.2f", skinned ? d.SkinOpacity : d.Opacity);
        Combo("Title strip", new[] { "Automatic (with Menu Colours)", "On", "Off" }, () => _config.TitleStrip, v => _config.TitleStrip = v, d.TitleStrip);
        Combo("Border", new[] { "Automatic", "On", "Off" }, () => _config.Border, v => _config.Border = v, d.Border);
        if (HasBorder)
            Slider("Border opacity", () => _config.BorderOpacity, v => _config.BorderOpacity = v, 0f, 1f, "%.2f", d.BorderOpacity);
        Combo("Tabs", new[] { "Game style (a row of boxes)", "Clean (text with a line)" }, () => _config.Style, v => _config.Style = v, d.Style);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Text");
        Combo("Font", FontNames, () => _config.TextFont, v => _config.TextFont = v, d.TextFont);
        Slider("Text size", () => _config.FontSize, v => _config.FontSize = v, 10f, 32f, "%.0f", d.FontSize);
        Combo("Text style", TextStyles, () => _config.TextStyle, v => _config.TextStyle = v, d.TextStyle);
        Slider("Text opacity", () => _config.TextOpacity, v => _config.TextOpacity = v, 0.2f, 1f, "%.2f", d.TextOpacity);
        Check("Timestamps", () => _config.Timestamps, v => _config.Timestamps = v, d.Timestamps);
        Check("Channel tags ([P], [W], [T])", () => _config.ShowChannelTag, v => _config.ShowChannelTag = v, d.ShowChannelTag);
        Check("Names in their channel's colour", () => _config.NamesInChannelColor, v => _config.NamesInChannelColor = v, d.NamesInChannelColor);
        if (XeroMods.Kit.Action("Game look", "Game look",
                "Back to the look of the game's own chat: square, black with a bottom-up gradient, the game's tabs. Menu Colours still applies."))
        {
            // The game's own chat window: square, black, bottom-up gradient, game-style tabs, shadowed text.
            (_config.Shape, _config.Gradient, _config.GradientStrength, _config.TitleStrip, _config.Border, _config.Style) = (ShapeSquare, 1, d.GradientStrength, 0, 0, 0);
            (_config.TextStyle, _config.TextFont, _config.TextOpacity, _config.Opacity) = (1, 0, 1f, d.Opacity);
            Restyle();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Colours");
        var source = _config.ColourSource;
        if (XeroMods.Kit.Choice("Window colours", ref source, new[] { "Automatic", "Vanilla", "My own" }, d.ColourSource,
                "Automatic: the menu's colours, as UI Suite's other windows: Menu Colours' window, edge and highlights while Menu Colours is installed and on, else the game's menu teal. Vanilla: the game's own chat box, see-through teal (about 0.4 background opacity looks like the game's). My own: always the colours below."))
        {
            _config.ColourSource = source;
            Restyle();
            Changed();
        }
        XeroMods.Kit.Note(_config.ColourSource switch
        {
            0 => _skin.Active ? "Now: Menu Colours. " + _skin.Status : "Now: the game's menu teal, as UI Suite's menu (Menu Colours isn't on). " + _skin.Status,
            1 => "Now: the game's own chat box teal.",
            _ => "Now: your own colours.",
        });
        if (_config.ColourSource == 2)
        {
            Colour("Background", _config.BackgroundColor);
            Colour("Title strip", _config.TitleColor);
            Colour("Border", _config.BorderColor);
            Colour("Highlight", _config.AccentColor);
            Colour("Tab labels", _config.LabelColor);
        }
        XeroMods.Kit.Note("Chat text keeps the channel colours:");
        Colour("Area", _config.AreaColor);
        Colour("Party", _config.PartyColor);
        Colour("World", _config.WorldColor);
        Colour("Tell", _config.TellColor);
        Colour("System", _config.SystemColor);
        if (!_config.NamesInChannelColor)
            Colour("Names", _config.NameColor);
        if (XeroMods.Kit.Action("Every colour", "Default colours"))
        {
            _config.AreaColor = (float[])d.AreaColor.Clone();
            _config.PartyColor = (float[])d.PartyColor.Clone();
            _config.WorldColor = (float[])d.WorldColor.Clone();
            _config.TellColor = (float[])d.TellColor.Clone();
            _config.SystemColor = (float[])d.SystemColor.Clone();
            _config.NameColor = (float[])d.NameColor.Clone();
            _config.BackgroundColor = (float[])d.BackgroundColor.Clone();
            _config.TitleColor = (float[])d.TitleColor.Clone();
            _config.BorderColor = (float[])d.BorderColor.Clone();
            _config.AccentColor = (float[])d.AccentColor.Clone();
            _config.LabelColor = (float[])d.LabelColor.Clone();
            Restyle();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Tabs", "Drag a tab out of the chat box to give it a window of its own; drag that window's title back onto the chat box's tabs to put it back. Drag a tab along the row to move it.");
        var order = _config.TabOrder;
        for (var n = 0; n < order.Length; n++)
        {
            var tab = order[n];
            var outside = _config.Detached.Any(dt => dt.Tab == tab);
            if (!XeroMods.Kit.Row(Tabs[tab] + (outside ? "  (own window)" : "")))
                continue;
            Ui.PushId("tab" + tab);
            Ui.BeginDisabled(n == 0);
            if (Ui.SmallButton("Up"))
                Swap(n, n - 1);
            Ui.EndDisabled();
            Ui.SameLine();
            Ui.BeginDisabled(n == order.Length - 1);
            if (Ui.SmallButton("Down"))
                Swap(n, n + 1);
            Ui.EndDisabled();
            Ui.SameLine();
            if (outside)
            {
                if (Ui.SmallButton("Put back"))
                    PutBack(tab);
            }
            else
            {
                Ui.BeginDisabled(DockedTabs().Count() <= 1);
                if (Ui.SmallButton("Pull out"))
                {
                    var (p, sz) = Stock();
                    PullOut(tab, p + new Vector2(sz.X + 20, 0));
                }
                Ui.EndDisabled();
            }
            Ui.PopId();
        }
        if (_config.Detached.Count > 0 && XeroMods.Kit.Action("Pulled-out tabs", "Put every tab back"))
        {
            _config.Detached.Clear();
            Restyle();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Status");
        var ok = _chat.Status == "working";
        XeroMods.Kit.Status(ok ? "Connected to the game's chat." : _chat.Status, ok ? Colors.Good : Colors.Warn);
        ModuleContext.WindowControlStatus(("chat", "Chat", "Chat"));
        XeroMods.Kit.Note($"Messages: {_chat.Messages.Count}   Input line: {(_chat.InputOffset >= 0 ? "read from the game" : "followed from the keyboard")}");
        XeroMods.Kit.EndCard();
    }

    private void Combo(string label, string[] items, Func<int> get, Action<int> set, int def)
    {
        var v = get();
        if (XeroMods.Kit.Choice(label, ref v, items, def))
        {
            set(v);
            Restyle();
        }
    }

    private void Slider(string label, Func<float> get, Action<float> set, float min, float max, string format, float def)
    {
        var v = get();
        if (XeroMods.Kit.Slider(label, ref v, min, max, format, def))
        {
            set(v);
            Restyle();
        }
    }

    private void Swap(int a, int b)
    {
        (_config.TabOrder[a], _config.TabOrder[b]) = (_config.TabOrder[b], _config.TabOrder[a]);
        Restyle();
    }

    private void Check(string label, Func<bool> get, Action<bool> set, bool def)
    {
        var v = get();
        if (XeroMods.Kit.Toggle(label, ref v, def))
        {
            set(v);
            Restyle();
        }
    }

    private void Colour(string label, float[] rgb)
    {
        if (UiSuite.SettingsRows.Colour(label, rgb))
            Restyle();
    }

    // Wrapped lines carry their colours and prefixes, so a style change lays them out again.
    private void Restyle()
    {
        _styleStamp++;
        Changed();
    }
}
