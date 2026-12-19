using System.Numerics;
using ChaosGate;

namespace ChatboxReplacer;

internal sealed partial class Plugin
{
    public void DrawSettings()
    {
        Ui.SeparatorText("Chat box");
        var hide = _config.HideGameChat;
        if (Ui.Checkbox("Hide the game's own chat", ref hide))
        {
            _config.HideGameChat = hide;
            Changed();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Turn this off to see the game's chat next to this one, for example to compare them.");
        var collapsed = _config.Collapsed;
        if (Ui.Checkbox("Collapsed", ref collapsed))
            ToggleCollapsed();
        Check("Collapse down to the bottom edge", () => _config.CollapseToBottom, v => _config.CollapseToBottom = v);
        Ui.SetNextItemWidth(160);
        var key = _config.CollapseKey;
        if (Ui.Combo("Collapse key", ref key, KeyNames))
        {
            _config.CollapseKey = key;
            Changed();
        }
        var idle = _config.CollapseWhenIdle;
        if (Ui.Checkbox("Collapse when idle", ref idle))
        {
            _config.CollapseWhenIdle = idle;
            Changed();
        }
        if (_config.CollapseWhenIdle)
        {
            Ui.SameLine();
            Ui.SetNextItemWidth(140);
            var secs = _config.IdleSeconds;
            if (Ui.SliderInt("##idle", ref secs, 5, 120, "after %d s"))
            {
                _config.IdleSeconds = secs;
                Changed();
            }
        }
        var locked = _config.Locked;
        if (Ui.Checkbox("Lock position and size", ref locked))
        {
            _config.Locked = locked;
            Changed();
        }
        if (Ui.Button("Reset position and size"))
        {
            _config.X = _config.Y = -1;
            _config.Width = _config.Height = 0;
            Changed();
        }
        Ui.TextDisabled("Drag the tab bar to move it and the corner to size it. With the HUD Layout Editor (1.1.0 or later)");
        Ui.TextDisabled("it also gets a box there: \"UiSuite/Chat\".");

        Ui.SeparatorText("Look");
        Combo("Shape", Shapes, () => _config.Shape, v => _config.Shape = v);
        if (_config.Shape != ShapeSquare)
            Slider(_config.Shape switch { ShapeRounded or ShapeBubbly => "Roundness", ShapeCut or ShapeAngled => "Corner cut", _ => "Slant" },
                () => _config.Corner, v => _config.Corner = v, 0f, 40f, "%.0f px");
        Combo("Background gradient", Gradients, () => _config.Gradient, v => _config.Gradient = v);
        if (_config.Gradient != 0)
            Slider("Gradient fade", () => _config.GradientStrength, v => _config.GradientStrength = v, 0f, 1f, "%.2f");
        var skinned = Skinned;
        Slider(skinned ? "Background opacity (Menu Colours)" : "Background opacity", () => skinned ? _config.SkinOpacity : _config.Opacity,
            v => { if (skinned) _config.SkinOpacity = v; else _config.Opacity = v; }, 0f, 1f, "%.2f");
        Combo("Title strip", new[] { "Automatic (with Menu Colours)", "On", "Off" }, () => _config.TitleStrip, v => _config.TitleStrip = v);
        Combo("Border", new[] { "Automatic", "On", "Off" }, () => _config.Border, v => _config.Border = v);
        if (HasBorder)
            Slider("Border opacity", () => _config.BorderOpacity, v => _config.BorderOpacity = v, 0f, 1f, "%.2f");
        Combo("Tabs", new[] { "Game style (a row of boxes)", "Clean (text with a line)" }, () => _config.Style, v => _config.Style = v);

        Ui.SeparatorText("Text");
        Combo("Font", FontNames, () => _config.TextFont, v => _config.TextFont = v);
        Slider("Text size", () => _config.FontSize, v => _config.FontSize = v, 10f, 32f, "%.0f");
        Combo("Text style", TextStyles, () => _config.TextStyle, v => _config.TextStyle = v);
        Slider("Text opacity", () => _config.TextOpacity, v => _config.TextOpacity = v, 0.2f, 1f, "%.2f");
        Check("Timestamps", () => _config.Timestamps, v => _config.Timestamps = v);
        Check("Channel tags ([P], [W], [T])", () => _config.ShowChannelTag, v => _config.ShowChannelTag = v);
        Check("Names in their channel's colour", () => _config.NamesInChannelColor, v => _config.NamesInChannelColor = v);
        if (Ui.Button("Game look"))
        {
            // The game's own chat window: square, black, bottom-up gradient, game-style tabs, shadowed text.
            var d = new Config();
            (_config.Shape, _config.Gradient, _config.GradientStrength, _config.TitleStrip, _config.Border, _config.Style) = (ShapeSquare, 1, d.GradientStrength, 0, 0, 0);
            (_config.TextStyle, _config.TextFont, _config.TextOpacity, _config.Opacity, _config.CustomColours) = (1, 0, 1f, d.Opacity, false);
            Restyle();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Back to the look of the game's own chat: square, black with a bottom-up gradient, the game's tabs. Menu Colours still applies.");

        Ui.SeparatorText("Colours");
        Check("Follow Menu Colours (window, edge and highlights)", () => _config.FollowMenuColours, v => { _config.FollowMenuColours = v; Restyle(); });
        Ui.TextDisabled(_config.FollowMenuColours ? _skin.Status : "Not following Menu Colours.");
        Check("My own window colours" + (Skinned ? " (used while Menu Colours is off)" : ""), () => _config.CustomColours, v => _config.CustomColours = v);
        if (_config.CustomColours)
        {
            Colour("Background", _config.BackgroundColor);
            Colour("Title strip", _config.TitleColor);
            Colour("Border", _config.BorderColor);
            Colour("Highlight", _config.AccentColor);
            Colour("Tab labels", _config.LabelColor);
        }
        Ui.TextDisabled("Chat text keeps the channel colours:");
        Colour("Area", _config.AreaColor);
        Colour("Party", _config.PartyColor);
        Colour("World", _config.WorldColor);
        Colour("Tell", _config.TellColor);
        Colour("System", _config.SystemColor);
        if (!_config.NamesInChannelColor)
            Colour("Names", _config.NameColor);
        if (Ui.Button("Default colours"))
        {
            var d = new Config();
            _config.AreaColor = d.AreaColor;
            _config.PartyColor = d.PartyColor;
            _config.WorldColor = d.WorldColor;
            _config.TellColor = d.TellColor;
            _config.SystemColor = d.SystemColor;
            _config.NameColor = d.NameColor;
            _config.BackgroundColor = d.BackgroundColor;
            _config.TitleColor = d.TitleColor;
            _config.BorderColor = d.BorderColor;
            _config.AccentColor = d.AccentColor;
            _config.LabelColor = d.LabelColor;
            Restyle();
        }

        Ui.SeparatorText("Tabs");
        Ui.TextDisabled("Drag a tab out of the chat box to give it a window of its own; drag that window's title back onto");
        Ui.TextDisabled("the chat box's tabs to put it back. Drag a tab along the row to move it.");
        var order = _config.TabOrder;
        for (var n = 0; n < order.Length; n++)
        {
            var tab = order[n];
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
            var outside = _config.Detached.Any(d => d.Tab == tab);
            Ui.Text(Tabs[tab] + (outside ? "  (own window)" : ""));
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
        if (_config.Detached.Count > 0 && Ui.Button("Put every tab back"))
        {
            _config.Detached.Clear();
            Restyle();
        }

        Ui.SeparatorText("Status");
        var ok = _chat.Status == "working";
        Ui.TextColored(ok ? Colors.Good : Colors.Warn, ok ? "Connected to the game's chat." : _chat.Status);
        Ui.TextDisabled($"Messages: {_chat.Messages.Count}   Input line: {(_chat.InputOffset >= 0 ? "read from the game" : "followed from the keyboard")}");
        Check("Show channel numbers on each line (for bug reports)", () => _config.Debug, v => _config.Debug = v);
        if (_config.Debug)
        {
            Ui.TextDisabled($"Client {_ctx.Game.ClientVersion}");
            Ui.TextDisabled(_chat.FunctionAddress != 0 ? $"Chat function +0x{(long)(_chat.FunctionAddress - _ctx.Memory.ImageBase):X}" : "Chat function not found");
            Ui.TextDisabled($"State 0x{(long)_chat.State:X}  messages +0x{_chat.DequeOffset:X}  input +0x{_chat.InputOffset:X}");
        }
    }

    private void Combo(string label, string[] items, Func<int> get, Action<int> set)
    {
        var v = get();
        Ui.SetNextItemWidth(240);
        if (Ui.Combo(label, ref v, items))
        {
            set(v);
            Restyle();
        }
    }

    private void Slider(string label, Func<float> get, Action<float> set, float min, float max, string format)
    {
        var v = get();
        Ui.SetNextItemWidth(240);
        if (Ui.SliderFloat(label, ref v, min, max, format))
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

    private void Check(string label, Func<bool> get, Action<bool> set)
    {
        var v = get();
        if (Ui.Checkbox(label, ref v))
        {
            set(v);
            Restyle();
        }
    }

    private void Colour(string label, float[] rgb)
    {
        var c = new Vector4(rgb[0], rgb[1], rgb[2], 1);
        if (Ui.ColorEdit(label, ref c))
        {
            rgb[0] = c.X;
            rgb[1] = c.Y;
            rgb[2] = c.Z;
            Restyle();
        }
    }

    // Wrapped lines carry their colours and prefixes, so a style change lays them out again.
    private void Restyle()
    {
        _styleStamp++;
        Changed();
    }
}
