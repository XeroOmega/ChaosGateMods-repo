using ChaosGate;

namespace TitleBars;

/// <summary>
/// The title screens' background hidden: the game's own textures for it (the parchment behind the login box and the
/// World screen, the World screen's landscape, character select's grey parchment) are swapped for empty ones through ChaosGate's texture swap, so the game
/// draws nothing there at any resolution, while the sword, THE WORLD logo and the menus (their own textures) stay.
/// Textures as client 0.1.825a uploads them (found with the overlay's texswap dumps, 2026-12-26). The swaps are on only
/// before the world (Title Bars' screen): the game may use the same textures in it.
/// </summary>
internal sealed partial class Plugin
{
    private static readonly (string Name, TextureKey Key)[] BackgroundTextures =
    {
        ("parchment", new TextureKey(512, 256, 0x15f5259186696046)),
        ("World screen landscape", new TextureKey(512, 300, 0x8815923ddfb62143)),
        ("character select background", new TextureKey(256, 256, 0xaa19aae5a938b844)),
        // The torn shapes: the landscape's edge on the World screen, drawn large and faded over character select.
        ("torn shapes", new TextureKey(512, 256, 0xcc728c27ac78a58d)),
        // The zig-zag band along the bottom of the World screen, with the strip under it (drawn yellow).
        ("World screen band", new TextureKey(512, 64, 0x9c012eacae840b44)),
    };

    private readonly List<TextureSwap> _background = new();
    /// <summary>Why the background can't be hidden ("" while it can, or while it's off).</summary>
    private string _backgroundWhy = "";
    private bool _backgroundOn, _parchmentToVideo;

    /// <summary>Once a frame: the swaps registered while the setting is on, removed while it's off (live both ways).</summary>
    private void SyncBackground()
    {
        try
        {
            SyncBackgroundNow();
        }
        finally
        {
            AppDomain.CurrentDomain.SetData(HiddenKey, _background.Count > 0 && _backgroundOn);
        }
    }

    private void SyncBackgroundNow()
    {
        if (!_config.HideBackground)
        {
            DropBackground();
            _backgroundWhy = "";
            return;
        }
        if (_background.Count > 0)
        {
            // Only on the screens before the world: the game may use these textures in the world too.
            var on = _screen != Screen.World;
            // UI Menu's character select video carries the parchment while it plays (the first swap on a texture wins).
            var underVideo = AppDomain.CurrentDomain.GetData(UiMenu.CharsVideoUnder.ActiveKey) is true;
            if (on != _backgroundOn || underVideo != _parchmentToVideo)
            {
                _backgroundOn = on;
                _parchmentToVideo = underVideo;
                for (var i = 0; i < _background.Count; i++)
                    _background[i].Enabled = on && !(underVideo && BackgroundTextures[i].Name == "character select background");
            }
            return;
        }
        _backgroundOn = true;
        var state = TextureSwap.State;
        if (state is TextureSwapState.Unavailable or TextureSwapState.Off or TextureSwapState.LogOnly)
        {
            _backgroundWhy = state switch
            {
                TextureSwapState.Unavailable => "ChaosGate's texture swap isn't available in this session (see the overlay log)",
                TextureSwapState.LogOnly => "ChaosGate's texture swap only logs in this session (overlay.ini)",
                _ => "ChaosGate's texture swap is off (overlay.ini [texswap] enabled=0)",
            };
            return;
        }
        foreach (var (name, key) in BackgroundTextures)
        {
            // Fully clear pixels: the game draws nothing where the texture was. Character select's at 4 times its size
            // where UI Menu's video can go under the character: the first swap a texture shows decides whether ChaosGate
            // gives it an HD image, and the video's frames are written at the size that image has (at 1 times they'd be
            // shrunk to 256 x 256, a third of the video's sharpness).
            var hd = name == "character select background" && UiMenu.CharsVideoUnder.Available ? UiMenu.CharsVideoUnder.Size / key.Width : 1;
            var swap = TextureSwap.Register(key, key.Width * hd, key.Height * hd, new byte[key.Width * hd * key.Height * hd * 4], 0,
                "UiSuite title background: " + name);
            if (swap == null)
            {
                _backgroundWhy = $"ChaosGate refused the swap for the {name} (texture swap off, or its memory limit)";
                DropBackground();
                return;
            }
            _background.Add(swap);
        }
        _backgroundWhy = "";
    }

    /// <summary>For UI Menu (the World screen's strip, which isn't a texture): the background is hidden now.</summary>
    internal const string HiddenKey = "TitleBars.BackgroundHidden";

    private void DropBackground()
    {
        foreach (var s in _background)
            s.Dispose();
        _background.Clear();
        AppDomain.CurrentDomain.SetData(HiddenKey, false);
    }

    /// <summary>For the settings page: what each swap does now.</summary>
    private string BackgroundStatus()
    {
        if (!_config.HideBackground)
            return "Off.";
        if (_backgroundWhy.Length > 0)
            return "Not available: " + _backgroundWhy + ".";
        if (!_backgroundOn)
            return "In the world: the game's own background textures are back (hidden again before the world).";
        var parts = _background.Select(s =>
        {
            var st = s.Status;
            var what = s.Name.Replace("UiSuite title background: ", "");
            return what + (st.Loaded ? " hidden" : st.Pending ? " waiting for the game" : st.OtherShown ? " taken by another mod" : " not seen yet");
        });
        return string.Join(", ", parts) + ".";
    }
}
