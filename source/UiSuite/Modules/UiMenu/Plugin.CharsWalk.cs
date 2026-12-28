using System.Linq;
namespace UiMenu;

/// <summary>
/// Character select: walk your character round with W / S (forward, back) and turn it with A / D, on the card view
/// only (never while Start / Delete or a question is up, on an empty slot, or with the game's Options open), inside
/// limits so it stays in the picture and off the stairs and the logo (<see cref="CharsModel"/> moves it). Its own
/// setting, whether or not UI Suite draws character select; it's back at its place when character select is left.
/// </summary>
internal sealed partial class Plugin
{
    private CharsModel? _charsModel;
    /// <summary>W / A / S / D are the walk's now (kept from the game in OnWindowMessage).</summary>
    private volatile bool _walkKeys;
    private float _walkTurn, _walkX, _walkZ;
    private double _walkAt = -10, _walkSeen = -10;
    private uint _walkCaptures;
    private readonly List<ScreenHook.Text> _walkTexts = new();

    /// <summary>Game units a second (the town walk: 17.16 per 1.5 s), and radians a second (a full turn in about 3 s).</summary>
    private const float WalkSpeed = 11.4f, WalkTurnSpeed = MathF.PI * 2f / 3f;
    /// <summary>How far from its own place the character may go (game units; to be measured against the picture's
    /// west / south border, the first stair step and the logo).</summary>
    private const float WalkMinX = -60f, WalkMaxX = 60f, WalkMinZ = -60f, WalkMaxZ = 60f;

    /// <summary>What the walk found, for the settings page.</summary>
    internal string WalkStatus => _charsModel?.Status ?? "";

    private void WalkChars()
    {
        var now = _ctx.Game.Time;
        var dt = (float)Math.Clamp(now - _walkAt, 0, 0.1);
        _walkAt = now;
        if (!_config.CharsWalk || !_screens.CanCapture || !_screens.CharHooked)
        {
            WalkReset();
            return;
        }
        // Character select is up while its function keeps drawing (its captures count on).
        _screens.CaptureCharsFor(8);
        var n = _screens.CharCaptures;
        if (n != _walkCaptures)
        {
            _walkCaptures = n;
            _walkSeen = now;
        }
        if (now - _walkSeen > 0.5)
        {
            WalkReset();
            _walkCard = null;
            return;
        }
        _charsModel ??= new CharsModel(_ctx.Memory);
        var allowed = WalkAllowed(now, out var card);
        // Another card (another character, page or an empty slot): she's back at her place, nothing carries over.
        if (card != null && card != _walkCard)
        {
            if (_walkCard != null)
                WalkReset();
            _walkCard = card;
        }
        _walkKeys = allowed && _charsModel.Found;
        if (_walkKeys && _ctx.Game.IsFocused && !_ctx.Game.TextInputOpen)
        {
            var turn = (Down(0x44) ? 1 : 0) - (Down(0x41) ? 1 : 0);   // D, A
            var go = (Down(0x57) ? 1 : 0) - (Down(0x53) ? 1 : 0);     // W, S
            _walkTurn += turn * WalkTurnSpeed * dt;
            if (_walkTurn > MathF.PI)
                _walkTurn -= MathF.PI * 2f;
            else if (_walkTurn < -MathF.PI)
                _walkTurn += MathF.PI * 2f;
            if (go != 0)
            {
                // Forward is where the character faces now: the game's front plus our turn.
                _walkX = Math.Clamp(_walkX + go * WalkSpeed * dt * MathF.Sin(_walkTurn), WalkMinX, WalkMaxX);
                _walkZ = Math.Clamp(_walkZ + go * WalkSpeed * dt * MathF.Cos(_walkTurn), WalkMinZ, WalkMaxZ);
            }
        }
        _charsModel.Set(_walkTurn, _walkX, 0, _walkZ);
    }

    /// <summary>The plain card view of a character: no Start / Delete list, no question, not an empty slot, no Options.</summary>
    /// <param name="card">The card shown ("Name: ..." text, or "" for an empty slot); null when it couldn't be read.</param>
    private bool WalkAllowed(double now, out string? card)
    {
        card = null;
        if ((_optionsWatch ??= new OptionsWatch(_ctx.Memory)).Open(now))
            return false;
        _screens.ReadCaptured(_walkTexts);
        var name = false;
        var empty = false;
        var blocked = _screens.CharListHooked && (_screens.CharListNow(0).Shown || _screens.CharListNow(1).Shown);
        foreach (var t in _walkTexts)
        {
            if (t.Value.EndsWith('?') || CharChoiceWords.Contains(t.Value) || CharCommandWords.Contains(t.Value))
                blocked = true;
            if (t.Value.StartsWith("Name"))
                name = true;
            if (t.Value.Contains("----"))
                empty = true;
        }
        // The card's texts together tell one card from another ("Name:" and the name may be two texts).
        if (name)
            card = empty ? "" : string.Join("|", _walkTexts.Select(t => t.Value));
        return name && !empty && !blocked;
    }

    private static bool Down(int vk) => GetAsyncKeyState(vk) < 0;

    private string? _walkCard;

    private void WalkReset()
    {
        _walkKeys = false;
        _walkTurn = _walkX = _walkZ = 0;
        _charsModel?.Set(0, 0, 0, 0);
    }

    private void DisposeWalk()
    {
        _walkKeys = false;
        _charsModel?.Dispose();
        _charsModel = null;
    }
}
