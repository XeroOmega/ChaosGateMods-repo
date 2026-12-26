using System.Numerics;

namespace WindowsPlus;

/// <summary>The window's motion: pure arithmetic (tested offline). The same spring and easing as the Main menu part's
/// shop and NPC windows, so Windows+ windows move like them.</summary>
internal static class Motion
{
    /// <summary>Frame to a new size (a step changed, rows came or went).</summary>
    public const float ResizeTime = 0.075f;
    /// <summary>Opening (unrolling out of the header) and closing (rolling up into it).</summary>
    public const float OpenTime = 0.16f, CloseTime = 0.2f;

    /// <summary>Critically damped spring toward <paramref name="target"/>: no overshoot, frame-time independent.</summary>
    public static float Damp(float cur, float target, ref float vel, float time, float dt)
    {
        if (dt <= 0)
            return cur;
        var omega = 2f / Math.Max(time, 1e-3f);
        var x = omega * dt;
        var exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
        var change = cur - target;
        var temp = (vel + omega * change) * dt;
        vel = (vel - omega * temp) * exp;
        return target + (change + temp) * exp;
    }

    public static Vector2 Damp(Vector2 cur, Vector2 target, ref Vector2 vel, float time, float dt)
    {
        float vx = vel.X, vy = vel.Y;
        var r = new Vector2(Damp(cur.X, target.X, ref vx, time, dt), Damp(cur.Y, target.Y, ref vy, time, dt));
        vel = new Vector2(vx, vy);
        return r;
    }

    /// <summary>Ease-out cubic of the time since <paramref name="since"/> over <paramref name="time"/>, 0..1.</summary>
    public static float EaseOut(double now, double since, float time)
    {
        var t = (float)Math.Clamp((now - since) / Math.Max(time, 1e-3f), 0, 1);
        return 1f - (1f - t) * (1f - t) * (1f - t);
    }
}

/// <summary>Where a window is in its life (docs/ModularWindow/DESIGN.md, section 3).</summary>
internal enum WindowState { Closed, Opening, Open, Closing }

/// <summary>
/// The lifecycle as a small state machine, apart from drawing (tested offline): <see cref="Tick"/> once a frame with
/// whether the game's window is up; it opens when the window comes, closes when it goes, and gives how far it is open.
/// </summary>
internal sealed class Lifecycle
{
    private double _since = double.NegativeInfinity;
    /// <summary>Opening and closing times (the template's).</summary>
    public float OpenTime = Motion.OpenTime, CloseTime = Motion.CloseTime;

    public WindowState State { get; private set; } = WindowState.Closed;
    /// <summary>0 closed .. 1 open, eased.</summary>
    public float Openness { get; private set; }
    public event Action? Opened, Closed;

    public void Tick(bool up, double now)
    {
        switch (State)
        {
            case WindowState.Closed when up:
            case WindowState.Closing when up:
                // Coming back while rolling up: unroll from where it is.
                _since = State == WindowState.Closing ? now - OpenTime * (1f - MathF.Cbrt(1f - Openness)) : now;
                State = WindowState.Opening;
                Opened?.Invoke();
                break;
            case WindowState.Opening when !up:
            case WindowState.Open when !up:
                // From where it is (an opening cut short rolls up from its height, not from fully open).
                _since = now - CloseTime * (1f - MathF.Cbrt(Openness));
                State = WindowState.Closing;
                break;
        }
        switch (State)
        {
            case WindowState.Opening:
                Openness = Motion.EaseOut(now, _since, OpenTime);
                if (Openness >= 1f)
                    State = WindowState.Open;
                break;
            case WindowState.Open:
                Openness = 1f;
                break;
            case WindowState.Closing:
                Openness = 1f - Motion.EaseOut(now, _since, CloseTime);
                if (Openness <= 0f)
                {
                    Openness = 0f;
                    State = WindowState.Closed;
                    Closed?.Invoke();
                }
                break;
            default:
                Openness = 0f;
                break;
        }
    }

    /// <summary>Straight to closed (the part turned off, the game left the world).</summary>
    public void Reset()
    {
        var was = State;
        State = WindowState.Closed;
        Openness = 0f;
        if (was != WindowState.Closed)
            Closed?.Invoke();
    }
}
