namespace StatusLayout;

/// <summary>
/// Turns the game's timer byte for one buff into seconds. The game only gets a byte from the server (0-255, the bar is
/// that part of 255), so the seconds are worked out from how fast it goes down: once it has dropped twice we know the
/// rate, and the time left is the last value over that rate, minus the time since. If the byte already counts seconds
/// the rate comes out as 1 per second and the number is exact. Until then <see cref="Seconds"/> is null.
/// </summary>
internal sealed class TimerTrack
{
    private int _last = -1;
    private double _firstT, _lastT;
    private int _firstV, _lastV, _drops;
    private double _rate;
    public double LastSeen { get; private set; }

    /// <summary>Rate learned on an earlier run of this buff, used until this run has its own.</summary>
    public double PriorRate { get; set; }

    public void Observe(int value, double now)
    {
        LastSeen = now;
        if (_last < 0 || value > _last)
        {
            // New or refreshed buff.
            if (_rate > 0)
                PriorRate = _rate;
            _last = value;
            _firstV = _lastV = value;
            _firstT = _lastT = now;
            _drops = 0;
            _rate = 0;
            return;
        }
        if (value == _last)
            return;
        _drops++;
        _last = value;
        if (_drops == 1)
        {
            // The first drop we saw marks a clean start for timing (we may have joined halfway through a step).
            _firstV = value;
            _firstT = now;
        }
        else if (now > _firstT + 0.2)
            _rate = (_firstV - value) / (now - _firstT);
        _lastV = value;
        _lastT = now;
    }

    public int Value => _last;

    public double? Seconds(double now)
    {
        var rate = _rate > 0 ? _rate : PriorRate;
        if (rate <= 0 || _last < 0)
            return null;
        return Math.Max(0, _lastV / rate - (now - _lastT));
    }
}
