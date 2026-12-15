using Xunit;
using Yoinks.Core.Animation;

namespace Yoinks.Tests;

public class SpringTests
{
    [Fact]
    public void StartsAtValueAndReachesTarget()
    {
        var s = new Spring(56, restDistance: 0.05, restVelocity: 0.5);
        s.Target = 500;
        var moving = true;
        var frames = 0;
        while (moving && frames < 1000)
        {
            moving = s.Advance(1.0 / 60.0);
            frames++;
        }

        Assert.False(moving);
        Assert.Equal(500, s.Value);
        Assert.InRange(frames, 5, 90);
    }

    [Fact]
    public void IsFrameRateIndependent()
    {
        // The closed-form solution must give the same value at the same wall-clock moment no
        // matter how many frames it is sampled in.
        var a = new Spring(0, restDistance: 0.001, restVelocity: 0.01) { Target = 100 };
        var b = new Spring(0, restDistance: 0.001, restVelocity: 0.01) { Target = 100 };
        for (var i = 0; i < 12; i++) a.Advance(1.0 / 60.0);
        for (var i = 0; i < 6; i++) b.Advance(1.0 / 30.0);
        Assert.InRange(Math.Abs(a.Value - b.Value), 0, 0.05);
    }

    [Fact]
    public void UnderDampedSpringOvershootsSlightly()
    {
        var s = new Spring(0, stiffness: 200, damping: 18, restDistance: 0.01, restVelocity: 0.02) { Target = 100 };
        var max = 0.0;
        var moving = true;
        var frames = 0;
        while (moving && frames < 2000)
        {
            moving = s.Advance(1.0 / 60.0);
            max = Math.Max(max, s.Value);
            frames++;
        }

        Assert.True(max > 100.5, $"expected a small overshoot, max={max}");
        Assert.True(max < 125, $"overshoot should be tasteful, max={max}");
        Assert.Equal(100, s.Value);
    }

    [Fact]
    public void RetargetingMidFlightIsContinuous()
    {
        var s = new Spring(0, restDistance: 0.001, restVelocity: 0.01) { Target = 100 };
        for (var i = 0; i < 8; i++) s.Advance(1.0 / 60.0);
        var before = s.Value;
        s.Target = 20;
        var after = s.Value;
        Assert.Equal(before, after, 6);
        Assert.True(s.Advance(1.0 / 60.0));
        Assert.InRange(s.Value, 0, 100);
    }

    [Fact]
    public void SnapJumpsImmediately()
    {
        var s = new Spring(0);
        s.Target = 10;
        s.Snap(10);
        Assert.Equal(10, s.Value);
        Assert.Equal(0, s.Velocity);
        Assert.False(s.Advance(0.1));
    }

    [Fact]
    public void AlreadyAtTargetIsAtRest()
    {
        var s = new Spring(42);
        Assert.False(s.Advance(0.1));
    }
}
