using System.Numerics;
using ChaosGate;

namespace ChatboxReplacer;

public sealed partial class Plugin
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
        Ui.TextDisabled("it also gets a box there: \"ChatboxReplacer/Chat\".");

        Ui.SeparatorText("Look");
        Ui.SetNextItemWidth(220);
        var style = _config.Style;
        if (Ui.Combo("Style", ref style, new[] { "Original (like the game's chat)", "Clean" }))
        {
            _config.Style = style;
            Restyle();
        }
        Ui.SetNextItemWidth(220);
        var size = _config.FontSize;
        if (Ui.SliderFloat("Text size", ref size, 10f, 32f, "%.0f"))
        {
            _config.FontSize = size;
            Changed();
        }
        Ui.SetNextItemWidth(220);
        var skinned = Skinned;
        var opacity = skinned ? _config.SkinOpacity : _config.Opacity;
        if (Ui.SliderFloat(skinned ? "Background (Menu Colours)" : "Background", ref opacity, 0f, 1f, "%.2f"))
        {
            if (skinned) _config.SkinOpacity = opacity; else _config.Opacity = opacity;
            Changed();
        }
        Check("Text shadow", () => _config.TextShadow, v => _config.TextShadow = v);
        Check("Timestamps", () => _config.Timestamps, v => _config.Timestamps = v);
        Check("Channel tags ([P], [W], [T])", () => _config.ShowChannelTag, v => _config.ShowChannelTag = v);
        Check("Names in their channel's colour", () => _config.NamesInChannelColor, v => _config.NamesInChannelColor = v);

        Ui.SeparatorText("Colours");
        Check("Follow Menu Colours (background and highlights)", () => _config.FollowMenuColours, v => { _config.FollowMenuColours = v; Restyle(); });
        Ui.TextDisabled(_config.FollowMenuColours ? _skin.Status : "Using the game's own chat colours.");
        Ui.TextDisabled("Chat text keeps the channel colours below.");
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
