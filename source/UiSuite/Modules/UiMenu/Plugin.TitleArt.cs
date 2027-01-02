using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// The title art drawn by UI Suite while Windows Basic or Windows+ draws the login box or the World screen's menu: THE
/// WORLD logo (and the glow round it) and, on the World screen, the sword with its words, from upscaled art in
/// pluginConfigs/UiSuite/TitleArt. The game's own copies are swapped for empty textures meanwhile (ChaosGate's texture
/// swap), so only one is seen; the moment UI Suite stops drawing them the game's come back.
/// Places and timings are the game's (client 0.1.825a, measured at 1920 x 1080 from a recording of a login, 2026-12-26):
/// the sword falls in from above the screen in 1.09 s (after the login box and coming back from character select alike;
/// from character select the logo fades in with the words) at an even speed from the moment the World screen opens (the
/// game's first sound), its words fade in after 1.15 s and their glow after 1.7 s, a white flash at 2.52 s (the second
/// sound) fades out in 0.5 s, then the glows pulse, 2 s from dim to bright and back. The glows are made from the art's
/// own shape (a soft blur of it), so they always fit it.
/// </summary>
internal sealed partial class Plugin
{
    private const string TitleArtFolder = "TitleArt";
    private const string TitleArtWindow = "Title art##UiMenu";

    /// <summary>The game's textures UI Suite draws instead (sword, its two word textures and their glow, the logo and
    /// its glow).</summary>
    private static readonly TextureKey[] GameTitleArt =
    {
        new(256, 512, 0x68b5eae500f8da03), new(256, 64, 0x3f2f8892033d18de), new(256, 64, 0x660313b90acaa905),
        new(256, 128, 0xdc7cc7e896bc9eee), new(512, 256, 0xd1a0d81976b58fe6), new(256, 128, 0xb7482f4a1ef650c7),
    };

    // Where the game draws each piece, in the picture's units (512 x 448 over TitlePicture.Rect).
    private static readonly Vector4 SwordRect = new(6.7f, -78.05f, 157.92f, 648.55f);
    private static readonly Vector4 WordsRect = new(61.98f, -48.22f, 130.46f, 334.98f);
    private static readonly Vector4 LogoRect = new(87.66f, -47.17f, 423.62f, 199.92f);
    /// <summary>Character select's faint logo: the game draws the same logo texture there, grey and see-through (measured
    /// 1074,740 to 1636,1021 at 1080p, the whole 512 x 256 texture).</summary>
    private static readonly Vector4 CharsLogoRect = new(296.65f, 328.7f, 497.15f, 475.9f);
    /// <summary>Its colour over the grey copy of the logo (the game's: darker than the parchment, light edges).</summary>
    private static readonly Vector4 CharsLogoTint = new(0.62f, 0.68f, 0.72f, 0.62f);

    private const float FallSeconds = 1.09f, WordsIn = 1.15f, WordsFull = 1.45f, GlowIn = 1.7f, GlowFull = 2.05f,
        FlashAt = 2.52f, FlashSeconds = 0.5f, PulseMin = 3.55f, PulsePeriod = 2f;
    /// <summary>From character select the logo fades in as the sword lands, slowly and eased, done just before the flash.</summary>
    private const float LogoIn = 1.05f, LogoFull = 2.3f;
    /// <summary>The game's sword is already this far into its fall when the World menu is first seen.</summary>
    private const double FirstFrameLate = 0.045;

    private static readonly Vector3 LogoGlowColour = new(0.55f, 0.95f, 0.88f), WordsGlowColour = new(1f, 0.5f, 0.1f);

    /// <summary>A piece of art: its texture and its glow, which reaches Pad (a fraction of the art's size) past each edge.</summary>
    private sealed record ArtPiece(GameTexture Art, GameTexture Glow, Vector2 Pad);

    private ArtPiece? _artSword, _artWords, _artLogo;
    /// <summary>The logo in grey, for character select's faint logo.</summary>
    private GameTexture? _artLogoGrey;
    /// <summary>The World screen's background video (optional: world-video.bin in the same folder).</summary>
    private TitleVideo? _artVideo, _artCharsVideo, _artCreateVideo, _artRankingVideo, _artBbsVideo, _artGuildVideo;
    /// <summary>BBS / RANKING (ScreenHook.BoardWindows): their capture counts and when they last drew.</summary>
    private readonly ushort[] _artBoardSeen = new ushort[2];
    private readonly double[] _artBoardAt = { -10, -10 };
    /// <summary>The World menu's entry lit when it last drew (0 LOBBY, 1 GUILD, 2 BBS, 3 RANKING, 4 QUIT), -1 none yet. GUILD's
    /// pages have no code of their own (one shared list routine draws them), so GUILD is known by having been picked:
    /// the game world is reached only through LOBBY, and the cursor is back on LOBBY whenever the World screen shows.</summary>
    private int _worldPicked = -1;
    private bool _artOnBoard;
    private string _artRankingVideoWhy = "", _artBbsVideoWhy = "", _artGuildVideoWhy = "";
    private string _artVideoWhy = "", _artCharsVideoWhy = "", _artCreateVideoWhy = "";
    /// <summary>Character creation: from its class selection (whose texts are seen) until character select's card, the
    /// World screen or the login shows again (its steps go one way: class, look, points, name, back to character select;
    /// the look step has no texts of its own).</summary>
    private bool _artCreating, _artOnCreate;
    /// <summary>Character select's card asks "Create a new character?": when the card then goes (Confirm) and nothing
    /// else of the title shows, creation's first step (CLASS) is open, whose own window isn't found in this client.</summary>
    private bool _artAskedCreate;
    private readonly ushort[] _artCreateSeen = new ushort[3];
    /// <summary>When each creation window (ScreenHook.CreateWindows) last drew.</summary>
    private readonly double[] _artCreateAt = { -10, -10, -10 };
    /// <summary>Character select seen (its card up), when it opened, and the character's box there (screen pixels).</summary>
    private double _artCharsAt = -10, _artCharsSince = -10;
    private (Vector2 Min, Vector2 Max) _artCharsHole;
    private bool _artOnChars;
    /// <summary>The login box is up (the World video plays from there on, through the World screen; Xero 2027-01-01),
    /// and when the video last began to show (its fade-in; carried on, not faded again, from login to the World screen).</summary>
    private bool _artOnLogin;
    private double _artVideoSince = -10;
    private Task? _artLoad;
    private string _artWhy = "";
    private readonly List<TextureSwap> _artSwaps = new();
    private bool _artSwapped, _artShow, _artOnWorld, _artLogoFades;
    private double _artLoginAt = -10, _artWorldAt = -10, _artFallAt = -1000, _artLoadAt = -10;

    private string TitleArtDirectory => Path.Combine(_ctx.ConfigDirectory, TitleArtFolder);
    /// <summary>The art that comes with UI Suite (its zip's TitleArt folder).</summary>
    private string ShippedArtDirectory => Path.Combine(_ctx.PluginDirectory, TitleArtFolder);

    /// <summary>A title art file: yours (pluginConfigs/UiSuite/TitleArt) if it's there, else the one UI Suite comes
    /// with; null when neither is.</summary>
    private static string? ArtFile(string own, string shipped, string name)
    {
        foreach (var dir in new[] { own, shipped })
            if (dir.Length > 0 && File.Exists(Path.Combine(dir, name)))
                return Path.Combine(dir, name);
        return null;
    }

    /// <summary>Once a frame, after the login box and the World menu: whether the art shows, the game's copies hidden
    /// to match, and the art drawn in our own window when Title Bars didn't host it this frame.</summary>
    private void SyncTitleArt()
    {
        var now = _ctx.Game.Time;
        var login = now - _artLoginAt < 0.25;
        var world = now - _artWorldAt < 0.25;
        var chars = now - _artCharsAt < 0.25 && !world;
        if (chars)
        {
            var q = GameChars.View.Question;
            if (q.Contains("new character", StringComparison.OrdinalIgnoreCase))
                _artAskedCreate = true;
            else if (q.Length == 0 && now - _artCharsAt < 0.05)
                _artAskedCreate = false;
        }
        var create = CreateOpen(login || world || chars);
        // BBS and RANKING: their own background (character select's parchment, in the same lists as creation's) carries
        // a video too; their faint logo is the game's.
        for (var i = 0; i < _artBoardSeen.Length; i++)
        {
            var w = ScreenHook.BoardWindows[i];
            if (w < 0 || !_screens.SharpHooked(w))
                continue;
            var n = _screens.SharpCaptures(w);
            if (n != _artBoardSeen[i])
            {
                _artBoardSeen[i] = n;
                _artBoardAt[i] = now;
            }
        }
        var ranking = !login && !world && !chars && !create && now - _artBoardAt[1] < 0.25;
        var guild = !login && !world && !chars && !create && !ranking && _worldPicked == 1;
        var bbs = !login && !world && !chars && !create && !ranking && !guild && now - _artBoardAt[0] < 0.25;
        var board = ranking || bbs || guild;
        // Screens whose own background is the video (creation, BBS, RANKING): drawn by the game, nothing of ours over it.
        var backdrop = create || board;
        // Point allocation's panel goes past the picture's bottom (as in the game, which has no frame there): Title Bars
        // leaves its bottom border out under it (the panel from 186 to 476 of the game's 512 units, its 4:3 box).
        TitleBars.TitlePicture.BottomGap = null;
        if (create && now - _artCreateAt[1] < 0.25 && XeroMods.HudSpace.Area(_ctx.Game) is var (ap, asz, _) && asz.Y > 0)
        {
            var bw = asz.Y * 4f / 3f;
            var bx = ap.X + (asz.X - bw) * 0.5f;
            TitleBars.TitlePicture.BottomGap = (bx + 186f / 512f * bw, bx + 476f / 512f * bw);
        }
        // On creation the game's own art stays: its faint logo is drawn under the step's panels.
        var show = ShowTitleArt && (login || world || chars || backdrop) && ArtReady() && GameArtHidden(!backdrop);
        if ((create && !_artOnCreate) || (board && !_artOnBoard))
            _charsFreeze?.Rescan();
        _artOnBoard = board;
        _artOnCreate = create;
        if (chars && !_artOnChars)
            _artCharsSince = now;
        _artOnChars = chars;
        if (!show)
            GameArtHidden(false);
        if (world && !_artOnWorld)
        {
            // The game lets the sword fall each time the World screen opens (after the login box and coming back from
            // character select); from character select its logo fades in with the words.
            _artFallAt = _artWorldAt - FirstFrameLate;
            _artLogoFades = now - _artLoginAt >= 2.0;
        }
        var videoNow = world || login;
        if (videoNow && !(_artOnWorld || _artOnLogin))
            _artVideoSince = now;
        _artOnWorld = world;
        _artOnLogin = login && !chars && !world;
        // The game's Options window (F1) is drawn under the art: the art and the videos step aside while it's open
        // (the game's copies stay hidden and character select's boxes stay cleared, so nothing flickers back).
        _optionsWatch ??= new OptionsWatch(_ctx.Memory);
        var options = show && _optionsWatch.Open(now);
        // Character select's video under the character too (ChaosGate builds with TextureSwap.Update): the parchment
        // behind the model is held still and gets each video frame, lined up with the video round the box.
        // Ready from the login and the World screen on (the parchment is character select's only), so the box shows the
        // video's first frame the moment character select opens, before UI Suite has read its card.
        // Character creation's own video goes into the same texture (its look and points steps draw the parchment too).
        var underVideo = create ? _artCreateVideo : ranking ? _artRankingVideo : bbs ? _artBbsVideo ?? _artRankingVideo
            : guild ? _artGuildVideo ?? _artRankingVideo : _artCharsVideo;
        var under = show && !options && PlayTitleVideo && underVideo != null && CharsVideoUnder.Available;
        if (CharsVideoUnder.Available)
        {
            _charsFreeze ??= new CharsBackdropFreeze(_ctx.Memory);
            _charsFreeze.Tick(under, now, chars || backdrop);
        }
        _charsUnder ??= new CharsVideoUnder();
        if (under && underVideo is { } uv)
        {
            if (backdrop)
            {
                // Creation's (BBS's, RANKING's) quad: the whole 4:3 picture (CreateBackdrop).
                var (cu0, cu1) = CoverUv(uv, new Vector2(4, 3));
                _charsUnder.Layout(cu0, cu1, true);
            }
            else
            {
                var (p0, p1) = TitleBars.TitlePicture.Rect(_ctx.Game, Ui.DisplaySize);
                var (cu0, cu1) = CoverUv(uv, p1 - p0);
                _charsUnder.Layout(cu0, cu1);
            }
        }
        _createBackdrop ??= new CreateBackdrop(_ctx.Memory);
        _createBackdrop.Tick(under && backdrop, now);
        if (under && _charsFreeze is { Still: true })
        {
            if (!_underShown)
                _underShown = _charsUnder.Show();
        }
        else
        {
            _charsUnder.Hide();
            _underShown = false;
        }
        // With the video under the character the game's parchment covers the whole picture, and the character's 3D view
        // opens to it too (ChaosGate builds with HUD clip overrides; else the character stays cut at its box).
        _charsOpen ??= new CharsViewOpen();
        _charsOpen.Tick(_underShown && chars);
        _artShow = show && !options;
        if (_artVideo != null)
            _artVideo.Wanted = show && !options && (world || _artOnLogin) && PlayTitleVideo;
        if (_artCharsVideo != null)
            _artCharsVideo.Wanted = show && !options && chars && PlayTitleVideo;
        if (_artCreateVideo != null)
            _artCreateVideo.Wanted = show && !options && create && PlayTitleVideo;
        if (_artRankingVideo != null)
            _artRankingVideo.Wanted = show && !options && (ranking || (bbs && _artBbsVideo == null) || (guild && _artGuildVideo == null)) && PlayTitleVideo;
        if (_artBbsVideo != null)
            _artBbsVideo.Wanted = show && !options && bbs && PlayTitleVideo;
        if (_artGuildVideo != null)
            _artGuildVideo.Wanted = show && !options && guild && PlayTitleVideo;
        CharsBackdropHidden(show && chars);
        // Before character select opens too: the game reads its grey when the screen opens.
        _charsView ??= new CharsViewBackground(_ctx.Memory);
        // Only where the video can go under the character (live texture updates): elsewhere a see-through grey shows
        // the 3D view's black, so the game's grey stays.
        _charsView.Tick(show && CharsVideoUnder.Available, now);
        TitleArtHost.Draw = show && !options ? DrawTitleArt : null;
        if (show && !options && TitleArtHost.HostedAt != now)
        {
            var display = Ui.DisplaySize;
            Ui.SetNextWindowPos(new Vector2(-2, -2), Cond.Always);
            Ui.SetNextWindowSize(display + new Vector2(4, 4), Cond.Always);
            Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
            try
            {
                if (Ui.Begin(TitleArtWindow, WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings
                        | WindowFlags.NoNav | WindowFlags.NoBackground | WindowFlags.NoInputs | WindowFlags.NoFocusOnAppearing
                        | WindowFlags.NoBringToFrontOnFocus))
                    DrawTitleArt();
            }
            finally
            {
                Ui.End();
                Ui.PopStyleVar();
            }
        }
    }

    /// <summary>Character creation is open (see <see cref="_artCreating"/>); <paramref name="other"/>: the login, the
    /// World screen or character select's card is up.</summary>
    /// <summary>Creation's state may say creation is open (no title screen seen since creation's windows last drew,
    /// or since load).</summary>
    private bool _artCreateReadOk = true;
    private double _artCreateFirst = -1;

    private bool CreateOpen(bool other)
    {
        for (var i = 0; i < _artCreateSeen.Length; i++)
        {
            var w = ScreenHook.CreateWindows[i];
            if (w < 0 || !_screens.SharpHooked(w))
                continue;
            var n = _screens.SharpCaptures(w);
            if (n != _artCreateSeen[i])
            {
                _artCreateSeen[i] = n;
                _artCreateAt[i] = _ctx.Game.Time;
                if (!other)
                    _artCreating = true;
                _artCreateReadOk = true;
            }
        }
        if (_artCreateFirst < 0)
            _artCreateFirst = _ctx.Game.Time;
        if (other)
        {
            _artCreating = false;
            // The first frames after load mark every title screen seen at once: not a screen shown.
            if (_ctx.Game.Time - _artCreateFirst > 2)
                _artCreateReadOk = false;
        }
        // Character Edit 1 draws no text: creation's state says it (after a reload there, say), until a title screen
        // shows (so a stale state after leaving creation can't); creation's own windows drawing again re-arm it.
        else if (!_artCreating && _artCreateReadOk && _screens.ReadCreate(out var st) && st.Screen == CreateScreen.Look)
            _artCreating = true;
        else if (_artAskedCreate)
        {
            _artAskedCreate = false;
            _artCreating = true;
        }
        return _artCreating;
    }

    /// <summary>Where the videos come from: each is its own download (a pack on Xero's repo, too big for UI Suite's
    /// zip together), unzipped into pluginConfigs/UiSuite (its TitleArt folder).</summary>
    internal const string VideoPacks = "download its pack from XeroOmega/ChaosGateMods-repo (packs/UiSuite) and unzip it into pluginConfigs/UiSuite";

    /// <summary>The videos not open yet, opened if their files are there now.</summary>
    private void OpenVideos(string dir, string shipped)
    {
        TitleVideo? Open(string name, out string why)
        {
            var v = TitleVideo.Open(ArtFile(dir, shipped, name) ?? Path.Combine(dir, name), out why);
            if (v == null && why.StartsWith("no video", StringComparison.Ordinal))
                why += ": " + VideoPacks;
            return v;
        }
        _artVideo ??= Open("world-video.bin", out _artVideoWhy);
        if (_artCharsVideo == null && (_artCharsVideo = Open("chars-video.bin", out _artCharsVideoWhy)) != null)
            _artCharsVideo.FrameTap = (px, w, h) => _charsUnder?.Push(px, w, h);
        if (_artCreateVideo == null && (_artCreateVideo = Open("create-video.bin", out _artCreateVideoWhy)) != null)
            _artCreateVideo.FrameTap = (px, w, h) => _charsUnder?.Push(px, w, h);
        if (_artRankingVideo == null && (_artRankingVideo = Open("ranking-video.bin", out _artRankingVideoWhy)) != null)
            _artRankingVideo.FrameTap = (px, w, h) => _charsUnder?.Push(px, w, h);
        // BBS's own is optional (no pack yet): without it BBS plays RANKING's.
        if (_artBbsVideo == null && (_artBbsVideo = TitleVideo.Open(ArtFile(dir, shipped, "bbs-video.bin") ?? Path.Combine(dir, "bbs-video.bin"), out _artBbsVideoWhy)) != null)
            _artBbsVideo.FrameTap = (px, w, h) => _charsUnder?.Push(px, w, h);
        // GUILD's own is optional too: without it GUILD plays RANKING's.
        if (_artGuildVideo == null && (_artGuildVideo = TitleVideo.Open(ArtFile(dir, shipped, "guild-video.bin") ?? Path.Combine(dir, "guild-video.bin"), out _artGuildVideoWhy)) != null)
            _artGuildVideo.FrameTap = (px, w, h) => _charsUnder?.Push(px, w, h);
    }

    private double _artVideoTryAt = -10;

    /// <summary>The art loaded (started the first time it's wanted, off the game's thread).</summary>
    private bool ArtReady()
    {
        if (_artLogo != null && _artSword != null && _artWords != null)
        {
            // A video pack unzipped while the game runs: looked for every 5 s while one is missing.
            if ((_artVideo == null || _artCharsVideo == null || _artCreateVideo == null || _artRankingVideo == null || _artBbsVideo == null)
                && _ctx.Game.Time - _artVideoTryAt > 5)
            {
                _artVideoTryAt = _ctx.Game.Time;
                OpenVideos(TitleArtDirectory, ShippedArtDirectory);
            }
            return true;
        }
        // Not there yet (or unreadable): looked for again every 5 s, so art put in the folder shows without a restart.
        if (_artLoad is { IsCompleted: true } && _ctx.Game.Time - _artLoadAt > 5)
            _artLoad = null;
        if (_artLoad == null)
        {
            _artLoadAt = _ctx.Game.Time;
            _artWhy = "loading the art";
            var dir = TitleArtDirectory;
            var shipped = ShippedArtDirectory;
            _artLoad = Task.Run(() => LoadTitleArt(dir, shipped));
        }
        return false;
    }

    private void LoadTitleArt(string dir, string shipped)
    {
        try
        {
            string? F(string name) => ArtFile(dir, shipped, name);
            var missing = new[] { "logo.png", "sword.png", "key-of-the-twilight.png" }.Where(f => F(f) == null).ToArray();
            if (missing.Length > 0)
            {
                _artWhy = $"art not found: {string.Join(", ", missing)} (neither in UI Suite's {TitleArtFolder} folder nor in pluginConfigs/UiSuite/{TitleArtFolder}; reinstall UI Suite)";
                return;
            }
            var logo = LoadPiece(F("logo.png")!, false, LogoGlowColour, 4, 40, 11, 1.4f, 0.62f);
            var words = LoadPiece(F("key-of-the-twilight.png")!, true, WordsGlowColour, 4, 24, 5, 2.2f, 0.75f);
            // The sword has no glow of its own: a 1 x 1 clear one.
            var (sw, sh, sword) = Png.Decode(File.ReadAllBytes(F("sword.png")!), GameTexture.MaxSize);
            var swordTex = GameTexture.Create(sw, sh, sword);
            var none = GameTexture.Create(1, 1, new byte[4]);
            if (logo == null || words == null || swordTex == null || none == null)
            {
                _artWhy = "the overlay refused the art's textures (too many or too much memory)";
                return;
            }
            var (gw, gh, grey) = Png.Decode(File.ReadAllBytes(F("logo.png")!), GameTexture.MaxSize);
            for (var i = 0; i + 3 < grey.Length; i += 4)
            {
                var l = (byte)Math.Clamp((int)(grey[i] * 0.3f + grey[i + 1] * 0.59f + grey[i + 2] * 0.11f), 0, 255);
                grey[i] = grey[i + 1] = grey[i + 2] = l;
            }
            _artLogoGrey = GameTexture.Create(gw, gh, grey);
            _artLogo = logo;
            _artWords = words;
            OpenVideos(dir, shipped);
            _artSword = new ArtPiece(swordTex, none, Vector2.Zero);
            _artWhy = $"art loaded: logo {logo.Art.Width} x {logo.Art.Height}, sword {sw} x {sh}, words {words.Art.Width} x {words.Art.Height}";
        }
        catch (Exception e)
        {
            _artWhy = "the art couldn't be read: " + e.Message;
            _ctx.Log.Info("Title art: " + e);
        }
    }

    /// <summary>A PNG as a texture (turned a quarter clockwise when <paramref name="turn"/>), with a glow made from its
    /// shape: its alpha shrunk by <paramref name="shrink"/>, given <paramref name="pad"/> pixels round it, blurred three
    /// times by <paramref name="radius"/> and coloured (its alpha at most <paramref name="cap"/>).</summary>
    private static ArtPiece? LoadPiece(string path, bool turn, Vector3 colour, int shrink, int pad, int radius, float gain, float cap)
    {
        var (w, h, rgba) = Png.Decode(File.ReadAllBytes(path), GameTexture.MaxSize);
        if (turn)
            (w, h, rgba) = (h, w, TurnClockwise(rgba, w, h));
        int gw = w / shrink + 2 * pad, gh = h / shrink + 2 * pad;
        var a = new float[gw * gh];
        for (var y = 0; y < h / shrink; y++)
            for (var x = 0; x < w / shrink; x++)
            {
                var sum = 0;
                for (var j = 0; j < shrink; j++)
                    for (var i = 0; i < shrink; i++)
                        sum += rgba[((y * shrink + j) * w + x * shrink + i) * 4 + 3];
                a[(y + pad) * gw + x + pad] = sum / (255f * shrink * shrink);
            }
        for (var pass = 0; pass < 3; pass++)
        {
            BoxBlur(a, gw, gh, radius, 1, gw);
            BoxBlur(a, gh, gw, radius, gw, 1);
        }
        var glow = new byte[gw * gh * 4];
        for (var p = 0; p < gw * gh; p++)
        {
            glow[p * 4] = (byte)(colour.X * 255);
            glow[p * 4 + 1] = (byte)(colour.Y * 255);
            glow[p * 4 + 2] = (byte)(colour.Z * 255);
            glow[p * 4 + 3] = (byte)(Math.Clamp(a[p] * gain, 0f, cap) * 255);
        }
        var art = GameTexture.Create(w, h, rgba);
        var glowTex = GameTexture.Create(gw, gh, glow);
        if (art == null || glowTex == null)
        {
            art?.Dispose();
            glowTex?.Dispose();
            return null;
        }
        return new ArtPiece(art, glowTex, new Vector2(pad / (float)(w / shrink), pad / (float)(h / shrink)));
    }

    private static byte[] TurnClockwise(byte[] src, int w, int h)
    {
        // Source (x, y) lands at (h - 1 - y, x) in an h-wide picture.
        var dst = new byte[src.Length];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                Buffer.BlockCopy(src, (y * w + x) * 4, dst, (x * h + (h - 1 - y)) * 4, 4);
        return dst;
    }

    /// <summary>One box blur along lines of <paramref name="len"/> values (step <paramref name="step"/>), <paramref name="lines"/>
    /// of them <paramref name="next"/> apart.</summary>
    private static void BoxBlur(float[] a, int len, int lines, int r, int step, int next)
    {
        var line = new float[len];
        for (var l = 0; l < lines; l++)
        {
            var o = l * next;
            for (var i = 0; i < len; i++)
                line[i] = a[o + i * step];
            float sum = 0;
            for (var i = -r; i <= r; i++)
                sum += i >= 0 && i < len ? line[i] : 0;
            for (var i = 0; i < len; i++)
            {
                a[o + i * step] = sum / (2 * r + 1);
                var add = i + r + 1;
                var drop = i - r;
                if (add < len)
                    sum += line[add];
                if (drop >= 0)
                    sum -= line[drop];
            }
        }
    }

    /// <summary>The game's copies hidden (true) or given back; false when they can't be hidden (then ours isn't drawn).</summary>
    /// <summary>Character select's model backdrop (the blue gradient box and its light edge behind your character) is a
    /// piece of this atlas; the rest of it is the folder's frame pieces, which UI Suite already skips there. Cleared while
    /// character select shows the title art, so the character stands on the screen with nothing round them.</summary>
    private static readonly TextureKey CharsBackdropAtlas = new(256, 256, 0x107a5bcfef91f363);
    private TextureSwap? _charsBackdrop;
    private bool _charsBackdropOn, _charsBackdropTried;

    private void CharsBackdropHidden(bool hide)
    {
        if (hide && _charsBackdrop == null && !_charsBackdropTried)
        {
            _charsBackdropTried = true;
            if (TextureSwap.State is TextureSwapState.On or TextureSwapState.OnWithLog)
            {
                _charsBackdrop = TextureSwap.Register(CharsBackdropAtlas, new byte[256 * 256 * 4], 0, "UiSuite character select backdrop");
            }
            _charsBackdropOn = true;
            return;
        }
        if (hide != _charsBackdropOn)
        {
            if (_charsBackdrop != null)
                _charsBackdrop.Enabled = hide;
            _charsBackdropOn = hide;
        }
        CharsBoxesHidden(hide);
    }

    /// <summary>The two boxes behind the character (a gradient, grey or blue on a filled slot, and its offset shadow)
    /// aren't textured: character select's function (+0x30CEE0) builds them as coloured vertices, the same ones the PS2
    /// original draws. Their colours are 0xAABBGGRR immediates; each site is the whole instruction's bytes and the offset
    /// of its alpha byte, which is set to 0 (fully clear) while character select shows the title art.</summary>
    private static readonly (int Rva, byte[] Code, int Alpha)[] CharsBoxSitesOld =
    {
        (0x31333C, new byte[] { 0xB8, 0x08, 0x08, 0x08, 0x60 }, 4),                // top, empty slot: mov eax,0x60080808
        (0x313341, new byte[] { 0x41, 0xBC, 0x08, 0x08, 0xC0, 0x60 }, 5),          // top, filled slot: mov r12d,0x60C00808
        (0x313488, new byte[] { 0xC7, 0x40, 0x2C, 0x80, 0x80, 0x80, 0x60 }, 6),    // bottom left: mov [rax+0x2C],0x60808080
        (0x3134EB, new byte[] { 0xC7, 0x40, 0x5C, 0x80, 0x80, 0x80, 0x60 }, 6),    // bottom right: mov [rax+0x5C],0x60808080
        (0x31369C, new byte[] { 0xC7, 0x40, 0x14, 0x20, 0x20, 0x20, 0x40 }, 6),    // shadow corner: mov [rax+0x14],0x40202020
        (0x3136C0, new byte[] { 0xC7, 0x40, 0x2C, 0x20, 0x20, 0x20, 0x40 }, 6),    // shadow corner: mov [rax+0x2C],0x40202020
    };

    /// <summary>The same six in client 0.1.825a_1 (function moved; the filled slot's colour is in r15d).</summary>
    private static readonly (int Rva, byte[] Code, int Alpha)[] CharsBoxSitesNew =
    {
        (0x3DF63F, new byte[] { 0xB8, 0x08, 0x08, 0x08, 0x60 }, 4),                // mov eax,0x60080808
        (0x3DF644, new byte[] { 0x41, 0xBF, 0x08, 0x08, 0xC0, 0x60 }, 5),          // mov r15d,0x60C00808
        (0x3DF756, new byte[] { 0xC7, 0x40, 0x2C, 0x80, 0x80, 0x80, 0x60 }, 6),
        (0x3DF7B9, new byte[] { 0xC7, 0x40, 0x5C, 0x80, 0x80, 0x80, 0x60 }, 6),
        (0x3DF926, new byte[] { 0xC7, 0x40, 0x14, 0x20, 0x20, 0x20, 0x40 }, 6),
        (0x3DF95F, new byte[] { 0xC7, 0x40, 0x2C, 0x20, 0x20, 0x20, 0x40 }, 6),
    };

    /// <summary>The set that matches this client exactly (checked once), else the old one (reported missing).</summary>
    private (int Rva, byte[] Code, int Alpha)[] CharsBoxSites = CharsBoxSitesOld;
    private readonly List<CodePatch> _charsBoxes = new();
    private CharsViewBackground? _charsView;
    private OptionsWatch? _optionsWatch;

    /// <summary>The game's Options window (F1) is up: UI Suite's windows over the HUD (the gate / NPC prompt, the party
    /// card) step aside, as ImGui windows would cover it.</summary>
    private bool OptionsUp
    {
        get
        {
            var up = (_optionsWatch ??= new OptionsWatch(_ctx.Memory)).Open(_ctx.Game.Time);
            if (_optionsWatch.Status != _optionsSaid)
                _ctx.Log.Info("Options window: " + (_optionsSaid = _optionsWatch.Status));
            return up;
        }
    }
    private string _optionsSaid = "";
    private CharsVideoUnder? _charsUnder;
    private CharsBackdropFreeze? _charsFreeze;
    private bool _underShown;
    private CharsViewOpen? _charsOpen;
    private CreateBackdrop? _createBackdrop;

    private bool _charsBoxesChecked, _charsBoxesFound;
    private string _charsBoxesWhy = "";

    private void CharsBoxesHidden(bool hide)
    {
        if (!_charsBoxesChecked)
        {
            _charsBoxesChecked = true;
            var mem = _ctx.Memory;
            bool Matches((int Rva, byte[] Code, int Alpha) s)
            {
                var b = new byte[s.Code.Length];
                return mem.ReadBytes(mem.ImageBase + s.Rva, b) == b.Length && b.AsSpan().SequenceEqual(s.Code);
            }
            if (!CharsBoxSitesOld.All(Matches) && CharsBoxSitesNew.All(Matches))
                CharsBoxSites = CharsBoxSitesNew;
            var missing = CharsBoxSites.Where(s =>
            {
                var b = new byte[s.Code.Length];
                return mem.ReadBytes(mem.ImageBase + s.Rva, b) != b.Length || !b.AsSpan().SequenceEqual(s.Code);
            }).Select(s => $"+0x{s.Rva:X}").ToArray();
            _charsBoxesFound = missing.Length == 0;
            _charsBoxesWhy = _charsBoxesFound
                ? $"found character select's two boxes behind the character (+0x{CharsBoxSites[0].Rva:X})"
                : $"character select's boxes weren't where expected ({string.Join(", ", missing)}; a different client build), so they stay";
        }
        if (!_charsBoxesFound || hide == (_charsBoxes.Count > 0))
            return;
        foreach (var p in _charsBoxes)
            p.Dispose();
        _charsBoxes.Clear();
        if (!hide)
        {
            _charsBoxesWhy = "found character select's two boxes behind the character (shown: the title art is off there)";
            return;
        }
        foreach (var (rva, code, alpha) in CharsBoxSites)
        {
            var at = _ctx.Memory.ImageBase + rva + alpha;
            if (_ctx.Memory.PatchCode(at, code.AsSpan(alpha, 1), new byte[] { 0 }) is { } p)
                _charsBoxes.Add(p);
            else
            {
                foreach (var q in _charsBoxes)
                    q.Dispose();
                _charsBoxes.Clear();
                _charsBoxesFound = false;
                _charsBoxesWhy = $"ChaosGate refused the patch at +0x{rva + alpha:X}, so character select's boxes stay";
                return;
            }
        }
        _charsBoxesWhy = "character select's two boxes behind the character are hidden";
    }

    private bool GameArtHidden(bool hide)
    {
        if (hide && _artSwaps.Count == 0)
        {
            if (TextureSwap.State is not (TextureSwapState.On or TextureSwapState.OnWithLog))
            {
                _artWhy = "ChaosGate's texture swap is off, so the game's own logo and sword can't be hidden (overlay.ini [texswap])";
                return false;
            }
            foreach (var key in GameTitleArt)
                if (TextureSwap.Register(key, new byte[key.Width * key.Height * 4], 0, "UiSuite title art") is { } s)
                    _artSwaps.Add(s);
            if (_artSwaps.Count != GameTitleArt.Length)
            {
                foreach (var s in _artSwaps)
                    s.Dispose();
                _artSwaps.Clear();
                _artWhy = "ChaosGate's texture swap refused the game's logo and sword";
                return false;
            }
        }
        if (hide != _artSwapped)
        {
            foreach (var s in _artSwaps)
                s.Enabled = hide;
            _artSwapped = hide;
        }
        return true;
    }

    /// <summary>The art, drawn into the current window (Title Bars' or ours).</summary>
    private void DrawTitleArt()
    {
        if (!_artShow || _artLogo is not { } logo || _artSword is not { } sword || _artWords is not { } words)
            return;
        var (pic0, pic1) = TitleBars.TitlePicture.Rect(_ctx.Game, Ui.DisplaySize);
        var size = pic1 - pic0;
        if (size.X <= 0 || size.Y <= 0)
            return;
        Vector2 U(float x, float y) => pic0 + new Vector2(x / 512f * size.X, y / 448f * size.Y);
        (Vector2, Vector2) R(Vector4 r) => (U(r.X, r.Y), U(r.Z, r.W));
        var now = (float)(_ctx.Game.Time - _artFallAt);
        var white = Vector4.One;

        static float Ramp(float t, float a, float b) => Math.Clamp((t - a) / (b - a), 0f, 1f);
        // The glows' pulse: dim (0.58) at PulseMin, bright (1) a second later, and so on.
        var phase = (now - PulseMin) / PulsePeriod;
        phase -= MathF.Floor(phase);
        var pulse = 0.58f + 0.42f * (phase < 0.5f ? 2f * phase : 2f - 2f * phase);

        // Character creation: its video is the game's own background (under its buttons and the model) and its faint
        // logo the game's own (not hidden there), both drawn by the game: nothing of ours over them.
        if (_artOnCreate || _artOnBoard)
            return;

        // Character select: its video across the picture round the character's box (the character is the game's, under
        // everything UI Suite draws: the box stays open), fading in as the screen opens. No logo or sword there.
        if (_artOnChars && !_artOnWorld)
        {
            if (PlayTitleVideo && _artCharsVideo is { HasFrame: true } cv)
            {
                var (cu0, cu1) = CoverUv(cv, size);
                // With the video under the character too it's whole from the first frame (a fade would show the
                // game's parchment, the video's copies repeated round the box, through it).
                var fade = _underShown ? 1f : Math.Clamp((float)(_ctx.Game.Time - _artCharsSince) / 0.4f, 0f, 1f);
                var (h0, h1) = _artCharsHole;
                CoverAround(cv.Texture, pic0, pic1, cu0, cu1, h0, h1, white with { W = fade });
            }
            // The faint logo (the game's is hidden with the other title art): your logo in grey at its place.
            if (_artLogoGrey != null)
            {
                var (g0, g1) = R(CharsLogoRect);
                var fadeIn = Math.Clamp((float)(_ctx.Game.Time - _artCharsSince) / 0.4f, 0f, 1f);
                ChaosGate.Draw.Image(_artLogoGrey, g0, g1, Vector2.Zero, Vector2.One, CharsLogoTint with { W = CharsLogoTint.W * fadeIn });
            }
            return;
        }

        // The video behind everything, from the World screen's opening on (fading in under the falling sword; Xero
        // 2027-01-01), across the whole picture: as big as covers it, its overflow cut off evenly.
        if ((_artOnWorld || _artOnLogin) && PlayTitleVideo && _artVideo is { HasFrame: true } video)
        {
            var (uv0, uv1) = CoverUv(video, size);
            var fadeIn = Math.Clamp((float)(_ctx.Game.Time - _artVideoSince) / 0.4f, 0f, 1f);
            ChaosGate.Draw.Image(video.Texture, pic0, pic1, uv0, uv1, white with { W = fadeIn });
        }

        if (_artOnWorld)
        {
            var (s0, s1) = R(SwordRect);
            var fall = Ramp(now, 0f, FallSeconds);
            var dy = -s1.Y * (1f - fall);
            ChaosGate.Draw.Image(sword.Art, s0 + new Vector2(0, dy), s1 + new Vector2(0, dy));

            var (w0, w1) = R(WordsRect);
            var wordsA = Ramp(now, WordsIn, WordsFull);
            if (wordsA > 0)
                ChaosGate.Draw.Image(words.Art, w0, w1, Vector2.Zero, Vector2.One, white with { W = wordsA });
            // The words' glow lies over them (the game's words show orange).
            var wordsGlow = now < FlashAt + FlashSeconds ? Ramp(now, GlowIn, GlowFull) : pulse;
            Piece(words.Glow, words.Pad, w0, w1, wordsGlow);
        }

        var (l0, l1) = R(LogoRect);
        // On the login screen the logo's glow holds; on the World screen it pulses after the flash.
        var logoA = 1f;
        if (_artOnWorld && _artLogoFades)
        {
            var r = Ramp(now, LogoIn, LogoFull);
            logoA = r * r * (3f - 2f * r);
        }
        var logoGlow = !_artOnWorld ? 0.84f : now < FlashAt + FlashSeconds ? 1f : pulse;
        // The glow comes in late in the logo's fade (its alpha cubed): a soft copy of the logo showing through a
        // half see-through one looks like the logo doubled and blurred.
        Piece(logo.Glow, logo.Pad, l0, l1, logoGlow * logoA * logoA * logoA);
        if (logoA > 0)
            ChaosGate.Draw.Image(logo.Art, l0, l1, Vector2.Zero, Vector2.One, white with { W = logoA });

        if (_artOnWorld && now >= FlashAt && now < FlashAt + FlashSeconds)
        {
            var a = 0.92f * (1f - (now - FlashAt) / FlashSeconds);
            ChaosGate.Draw.RectFilled(new Vector2(pic0.X, 0), new Vector2(pic1.X, Ui.DisplaySize.Y), new Vector4(1f, 1f, 0.88f, a));
        }
    }

    /// <summary>The part of a video that covers a picture of <paramref name="size"/> (its overflow cut off evenly).</summary>
    private static (Vector2, Vector2) CoverUv(TitleVideo v, Vector2 size)
    {
        var va = v.Width / (float)v.Height;
        var pa = size.X / size.Y;
        Vector2 uv0 = Vector2.Zero, uv1 = Vector2.One;
        if (va > pa)
        {
            var cut = (1f - pa / va) / 2f;
            uv0.X = cut;
            uv1.X = 1f - cut;
        }
        else
        {
            var cut = (1f - va / pa) / 2f;
            uv0.Y = cut;
            uv1.Y = 1f - cut;
        }
        return (uv0, uv1);
    }

    /// <summary>An image over p0..p1 except the hole h0..h1 (four pieces, each with its own part of the image).</summary>
    private static void CoverAround(GameTexture tex, Vector2 p0, Vector2 p1, Vector2 uv0, Vector2 uv1, Vector2 h0, Vector2 h1, Vector4 tint)
    {
        h0 = Vector2.Clamp(h0, p0, p1);
        h1 = Vector2.Clamp(h1, h0, p1);
        Vector2 Uv(Vector2 p) => uv0 + (p - p0) / (p1 - p0) * (uv1 - uv0);
        void Piece(Vector2 a, Vector2 b)
        {
            if (b.X - a.X >= 1 && b.Y - a.Y >= 1)
                ChaosGate.Draw.Image(tex, a, b, Uv(a), Uv(b), tint);
        }
        Piece(p0, new Vector2(p1.X, h0.Y));
        Piece(new Vector2(p0.X, h1.Y), p1);
        Piece(new Vector2(p0.X, h0.Y), new Vector2(h0.X, h1.Y));
        Piece(new Vector2(h1.X, h0.Y), new Vector2(p1.X, h1.Y));
    }

    /// <summary>A glow round the art's rect (reaching Pad past its edges) at alpha <paramref name="a"/>.</summary>
    private static void Piece(GameTexture glow, Vector2 pad, Vector2 a0, Vector2 a1, float a)
    {
        if (a <= 0)
            return;
        var e = (a1 - a0) * pad;
        ChaosGate.Draw.Image(glow, a0 - e, a1 + e, Vector2.Zero, Vector2.One, new Vector4(1, 1, 1, a));
    }

    private void DisposeTitleArt()
    {
        TitleArtHost.Draw = null;
        foreach (var s in _artSwaps)
            s.Dispose();
        _artSwaps.Clear();
        _artSwapped = false;
        foreach (var p in new[] { _artLogo, _artSword, _artWords })
        {
            p?.Art.Dispose();
            p?.Glow.Dispose();
        }
        _artLogo = _artSword = _artWords = null;
        _artLogoGrey?.Dispose();
        _artLogoGrey = null;
        _artVideo?.Dispose();
        _artVideo = null;
        _artCharsVideo?.Dispose();
        _artCharsVideo = null;
        _artCreateVideo?.Dispose();
        _artCreateVideo = null;
        _artRankingVideo?.Dispose();
        _artRankingVideo = null;
        _artBbsVideo?.Dispose();
        _artBbsVideo = null;
        _artGuildVideo?.Dispose();
        _artGuildVideo = null;
        _charsBackdrop?.Dispose();
        foreach (var p in _charsBoxes)
            p.Dispose();
        _charsBoxes.Clear();
        _charsBackdrop = null;
        _charsView?.Restore();
        _charsView = null;
        _optionsWatch?.Dispose();
        _optionsWatch = null;
        _charsUnder?.Dispose();
        _charsUnder = null;
        _charsFreeze?.Restore();
        _createBackdrop?.Restore();
        _charsFreeze = null;
        _charsOpen?.Dispose();
        _charsOpen = null;
        _charsBackdropTried = false;
    }
}
