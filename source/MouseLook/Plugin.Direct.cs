using ChaosGate;

namespace MouseLook;

/// <summary>
/// Mouse Look 2.0: the camera moved directly (<see cref="DirectCamera"/>), and the mouse looking whenever none of the
/// game's menus is up. For testers with a Mod Tools developer key until it is approved for every player (as UI Suite's
/// Windows+); without one, Mouse Look works as 1.0 (the camera keys, F8).
/// </summary>
public sealed partial class Plugin
{
    private const string UnlockFile = "developer.key";
    private string[] _unlockPaths = Array.Empty<string>();
    private long _unlockCheckedAt = -100_000;
    private string _unlockSeen = "\0";
    private bool _unlocked;
    private string _unlockWhy = "no developer key";

    private DirectCamera? _camera;
    private double _turnRest, _tiltRest, _zoomRest, _moveAt = -1;
    private bool _directOn, _userOff;
    private string _menuWhy = "";

    private void InitDirect()
    {
        _unlockPaths = new[]
        {
            Path.Combine(_ctx.ConfigDirectory, UnlockFile),
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_ctx.ConfigDirectory.TrimEnd('/', '\\'))) ?? "", "ModTools", UnlockFile),
        };
        _camera = new DirectCamera(_ctx.Memory) { Log = m => _ctx.Log.Info(m) };
    }

    private void DisposeDirect()
    {
        _camera?.Dispose();
        _camera = null;
    }

    /// <summary>A valid developer key in Mouse Look's or Mod Tools' settings folder (looked at every 2 s).</summary>
    private bool Unlocked
    {
        get
        {
            var now = Environment.TickCount64;
            if (now - _unlockCheckedAt < 2000)
                return _unlocked;
            _unlockCheckedAt = now;
            try
            {
                var found = _unlockPaths.Where(File.Exists).ToArray();
                var seen = string.Join("|", found.Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + ":" + new FileInfo(f).Length));
                if (seen == _unlockSeen)
                    return _unlocked;
                _unlockSeen = seen;
                (_unlocked, _unlockWhy) = (false, "no developer key");
                foreach (var f in found)
                {
                    var r = UiSuite.DeveloperKey.Check(File.ReadAllText(f), UiSuite.DeveloperKeyTrust.PublicKey,
                        UiSuite.DeveloperKeyTrust.OwnerFingerprint, UiSuite.DeveloperKeyTrust.Revoked, DateTime.UtcNow);
                    (_unlocked, _unlockWhy) = (r.Valid, r.Valid ? $"unlocked by {r.Holder}'s key" : r.Why);
                    if (r.Valid)
                        break;
                }
            }
            catch (Exception e)
            {
                (_unlocked, _unlockWhy) = (false, "the developer key can't be read: " + e.Message);
            }
            return _unlocked;
        }
    }

    /// <summary>Whether a game menu is up, from UI Suite (null: not known, UI Suite isn't running or too old).</summary>
    private bool? GameMenuUp()
    {
        // The game's own switch (every menu, shop, talk and question), then UI Suite's view (it also knows Options and
        // the title screens): either one up hands the mouse back.
        var game = _camera?.MenuUp;
        bool? suite = null;
        if (AppDomain.CurrentDomain.GetData("XeroMods.GameMenu") is long[] { Length: >= 2 } a
            && Environment.TickCount64 - Volatile.Read(ref a[1]) <= 1000)
            suite = Environment.TickCount64 - Volatile.Read(ref a[0]) < 250;
        if (game == null && suite == null)
        {
            _menuWhy = "the game's menus are not known (" + (_camera?.MenuStatus ?? "no camera") + "; UI Suite 2.6.1 or later also tells): F8 turns mouse look on and off";
            return null;
        }
        _menuWhy = "";
        return game == true || suite == true;
    }

    /// <summary>Each frame, before 1.0's look / pause decision: sets up the direct camera and, with AutoLook, whether
    /// the mouse looks now. Returns the capture to use (the 1.0 toggle when 2.0 isn't in charge).</summary>
    private bool DirectFrame(double now, bool capture)
    {
        var want = _config.DirectCamera && Unlocked;
        if (!want)
        {
            if (_directOn)
                _camera?.ReleaseTilt();
            _directOn = false;
            _engine.Direct = false;
            return capture;
        }
        _camera?.Tick(now);
        _directOn = _camera?.Ready == true;
        _engine.Direct = _directOn;
        if (!_directOn || !_config.AutoLook)
            return capture;
        var menu = GameMenuUp();
        if (menu == null)
            return capture;
        return !_userOff && menu == false;
    }

    /// <summary>After the decision: moves the camera by the mouse movement gathered since the last frame.</summary>
    private void DirectMove(bool looking)
    {
        if (!_directOn || _camera == null)
            return;
        var (dx, dy, notches) = _engine.TakeDirect();
        var now = _ctx.Game.Time;
        var dt = _moveAt < 0 ? 0 : Math.Clamp(now - _moveAt, 0, 0.1);
        _moveAt = now;
        if (!looking)
        {
            _camera.ReleaseTilt();
            (_turnRest, _tiltRest, _zoomRest) = (0, 0, 0);
            return;
        }
        var sens = Math.Clamp(_config.Sensitivity, 0.05f, 100f);
        // Degrees for 100 pixels, in the game's angle units (65536 a full turn).
        const double Unit = 65536.0 / 360.0 / 100.0;
        // What the mouse asked for goes in the "still to go"; each frame the camera takes a share of it (an exponential
        // ease over Smoothing seconds), so it glides even though the game updates its camera only ~40 times a second
        // and the mouse arrives in uneven steps. Smoothing 0: all at once.
        _turnRest += -dx * _config.TurnSpeed * sens * Unit;
        _tiltRest += dy * (_config.InvertY ? -1 : 1) * _config.TiltSpeed * sens * Unit;
        // The wheel turned away from you zooms in.
        _zoomRest += -notches * _config.ZoomStep;
        var tau = Math.Clamp(_config.Smoothing, 0f, 0.5f);
        var share = tau <= 0.001 ? 1.0 : 1.0 - Math.Exp(-dt / tau);
        var zoomShare = tau <= 0.001 ? 1.0 : 1.0 - Math.Exp(-dt / Math.Max(tau, 0.08));
        var turnNow = _turnRest * share;
        var tiltNow = _tiltRest * share;
        // Whole angle units only (the rest stays for later frames); the last bit goes at once, not forever.
        var turn = Math.Abs(_turnRest) < 1.5 ? (int)_turnRest : (int)turnNow;
        var tilt = Math.Abs(_tiltRest) < 1.5 ? (int)_tiltRest : (int)tiltNow;
        _turnRest -= turn;
        _tiltRest -= tilt;
        var zoom = Math.Abs(_zoomRest) < 1 ? _zoomRest : _zoomRest * zoomShare;
        _zoomRest -= zoom;
        _camera.Apply(turn, tilt, (float)zoom);
    }

    /// <summary>F8 with the direct camera and AutoLook: switches the automatic looking off and on.</summary>
    private bool DirectToggle()
    {
        if (!_directOn || !_config.AutoLook || GameMenuUp() == null)
            return false;
        _userOff = !_userOff;
        _status = _userOff ? "Mouse look off (F8 turns it back on)" : "Mouse look on whenever no menu is up";
        return true;
    }

    private void DirectSettings()
    {
        XeroMods.Kit.Card("Mouse Look 2.0 (testing)",
            "The mouse turns and tilts the game's camera itself and the wheel zooms it, and it looks whenever none of the game's menus is up: open a menu and the mouse is yours, close the last one and the camera follows the mouse again. For testers with a developer key until it is approved for everyone.");
        if (!Unlocked)
        {
            XeroMods.Kit.Status($"Not available yet (waiting for approval; {_unlockWhy}). Mouse look works as before, with the camera keys.", Colors.Dim);
            XeroMods.Kit.EndCard();
            return;
        }
        XeroMods.Kit.Status(_unlockWhy, Colors.Good);
        var direct = _config.DirectCamera;
        if (XeroMods.Kit.Toggle("Move the camera directly", ref direct, true, "Off: the camera keys are pressed, as in 1.0."))
        {
            _config.DirectCamera = direct;
            Changed();
        }
        var auto = _config.AutoLook;
        if (XeroMods.Kit.Toggle("Look whenever no menu is up", ref auto, true, "Off: F8 turns mouse look on and off, as in 1.0."))
        {
            _config.AutoLook = auto;
            Changed();
        }
        var turn = _config.TurnSpeed;
        if (XeroMods.Kit.Slider("Turn speed (degrees per 100 pixels)", ref turn, 2f, 60f, "%.0f", 15f))
        {
            _config.TurnSpeed = turn;
            Changed();
        }
        var tilt = _config.TiltSpeed;
        if (XeroMods.Kit.Slider("Tilt speed (degrees per 100 pixels)", ref tilt, 2f, 60f, "%.0f", 10f))
        {
            _config.TiltSpeed = tilt;
            Changed();
        }
        var smooth = _config.Smoothing * 1000f;
        if (XeroMods.Kit.Slider("Smoothing (ms)", ref smooth, 0f, 250f, "%.0f", 60f, "How long the camera takes to catch up with the mouse: more is smoother, less is snappier. 0: at once."))
        {
            _config.Smoothing = smooth / 1000f;
            Changed();
        }
        var zoom = _config.ZoomStep;
        if (XeroMods.Kit.Slider("Zoom per wheel notch", ref zoom, 20f, 400f, "%.0f", 120f))
        {
            _config.ZoomStep = zoom;
            Changed();
        }
        var cam = _camera?.Status ?? "not started";
        XeroMods.Kit.Status("Camera: " + cam, _camera?.Ready == true ? Colors.Good : Colors.Dim);
        GameMenuUp();
        XeroMods.Kit.Status(_menuWhy.Length == 0 ? "Menus: " + (_camera?.MenuUp != null ? _camera.MenuStatus : "known from UI Suite") : "Menus: " + _menuWhy, _menuWhy.Length == 0 ? Colors.Good : Colors.Dim);
        XeroMods.Kit.EndCard();
    }
}
