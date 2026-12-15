namespace Yoinks.Core.Animation;

/// <summary>
/// A small under-damped harmonic oscillator that gives the completion pill its "liquid" motion.
///
/// Independent implementation: instead of stepping an integrator, the motion between two target
/// changes is evaluated from the closed-form solution of the damped spring equation
///   x'' + 2·ζ·ω₀·x' + ω₀²·x = 0,   x = value − target
/// where ω₀ = √stiffness and ζ = damping / (2·ω₀). The closed form is exactly frame-rate
/// independent (there is no accumulated integration error at different refresh rates), and the
/// small overshoot of ζ &lt; 1 is what makes the pill overshoot a hair before settling.
///
/// The top-centre "dynamic island" notification pattern was the inspiration for the pill (see
/// THIRD_PARTY_NOTICES.md); this class contains no code from that project. Pure logic → covered
/// by Yoinks.Tests/SpringTests.cs.
/// </summary>
public sealed class Spring
{
    private double _target;
    private double _fromValue;
    private double _fromVelocity;
    private double _elapsed;

    public Spring(
        double value,
        double stiffness = 300,
        double damping = 24,
        double restDistance = 0.005,
        double restVelocity = 0.05)
    {
        if (!(stiffness > 0) || !double.IsFinite(stiffness))
        {
            throw new ArgumentOutOfRangeException(nameof(stiffness), "Stiffness must be a positive number.");
        }

        if (!(damping > 0) || !double.IsFinite(damping))
        {
            throw new ArgumentOutOfRangeException(nameof(damping), "Damping must be a positive number.");
        }

        Stiffness = stiffness;
        Damping = damping;
        _restDistance = restDistance;
        _restVelocity = restVelocity;
        _target = value;
        _fromValue = value;
        _fromVelocity = 0;
        Value = value;
    }

    /// <summary>Current value of the animated quantity.</summary>
    public double Value { get; private set; }

    /// <summary>Current rate of change (units per second).</summary>
    public double Velocity { get; private set; }

    public double Stiffness { get; }

    public double Damping { get; }

    public double Target
    {
        get => _target;
        set
        {
            if (value.Equals(_target))
            {
                return;
            }

            // Start a new closed-form segment from wherever the motion is right now, so retargeting
            // mid-flight keeps position and velocity continuous (no jump, no energy reset).
            RebaseAtCurrentTime();
            _target = value;
            _elapsed = 0;
        }
    }

    private readonly double _restDistance;
    private readonly double _restVelocity;

    /// <summary>Stops the motion immediately at <paramref name="value"/> (both position and target).</summary>
    public void Snap(double value)
    {
        _target = value;
        _fromValue = value;
        _fromVelocity = 0;
        _elapsed = 0;
        Value = value;
        Velocity = 0;
    }

    /// <summary>
    /// Advances the motion by <paramref name="dt"/> seconds. Returns true while the spring is still
    /// moving, or false once it has settled (position and speed are then snapped exactly to target).
    /// </summary>
    public bool Advance(double dt)
    {
        if (dt <= 0 || !double.IsFinite(dt))
        {
            return !IsAtRest(Value, Velocity);
        }

        _elapsed += dt;
        Evaluate(out var value, out var velocity);
        Value = value;
        Velocity = velocity;

        if (IsAtRest(value, velocity))
        {
            Snap(_target);
            return false;
        }

        return true;
    }

    private bool IsAtRest(double value, double velocity) =>
        Math.Abs(value - _target) < _restDistance && Math.Abs(velocity) < _restVelocity;

    private void RebaseAtCurrentTime()
    {
        Evaluate(out var value, out var velocity);
        _fromValue = value;
        _fromVelocity = velocity;
    }

    /// <summary>
    /// Evaluates position and velocity at <paramref name="t"/> seconds after the current segment
    /// started. Uses the exact solution for an under-damped spring; if the damping ratio is at or
    /// above 1 (critically/over-damped), the critically-damped limit ζ=1 is used instead, which
    /// still approaches the target smoothly and monotonically.
    /// </summary>
    private void Evaluate(double t, out double value, out double velocity)
    {
        var displacement = _fromValue - _target;
        if (displacement == 0 && _fromVelocity == 0)
        {
            value = _target;
            velocity = 0;
            return;
        }

        var omega = Math.Sqrt(Stiffness);
        var zeta = Math.Min(Damping / (2.0 * omega), 1.0);
        var decay = Math.Exp(-zeta * omega * t);

        if (zeta >= 1.0 - 1e-9)
        {
            // Critically damped: x(t) = (A + B·t)·e^(−ω₀·t), A = x₀, B = v₀ + ω₀·x₀.
            var b = _fromVelocity + omega * displacement;
            value = _target + decay * (displacement + b * t);
            velocity = decay * (b - omega * (displacement + b * t));
            return;
        }

        var dampedOmega = omega * Math.Sqrt(1.0 - zeta * zeta);
        var cos = Math.Cos(dampedOmega * t);
        var sin = Math.Sin(dampedOmega * t);
        var bCoef = (_fromVelocity + zeta * omega * displacement) / dampedOmega;

        value = _target + decay * (displacement * cos + bCoef * sin);
        velocity = decay * (
            (-zeta * omega * displacement + bCoef * dampedOmega) * cos
            + (-displacement * dampedOmega - zeta * omega * bCoef) * sin);
    }

    /// <summary>Evaluates position and velocity at the current elapsed time.</summary>
    private void Evaluate(out double value, out double velocity) => Evaluate(_elapsed, out value, out velocity);
}
