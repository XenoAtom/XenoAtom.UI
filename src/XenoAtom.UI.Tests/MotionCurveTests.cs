// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class MotionCurveTests
{
    private const double Tolerance = .05;

    private static readonly TimeSpan s_eighth = TimeSpan.FromMilliseconds(250);
    private static readonly double[] s_bounces = [0, 1e-300, 1e-17, 1e-12, 1e-6, .01, .25, .3, .5, .9, .999];

    [TestMethod]
    public void Spring_HasTheExactValues()
    {
        // One second is one turn, so after 1 / (2 pi) seconds the exponent is -1.
        var curve = MotionCurve.Spring(100, 0, 0, default, TimeSpan.FromSeconds(1), 0, 1e-9);
        var time = Seconds(1 / Math.Tau);
        Assert.AreEqual(new MotionPoint(100, 0), curve.GetPoint(default));
        Assert.AreEqual(200 / Math.E, curve.GetPoint(time).Position, 1e-4);
        Assert.AreEqual(-100 * Math.Tau / Math.E, curve.GetPoint(time).Speed, 1e-3);
        Assert.AreEqual(100 * (1 + Math.Tau) * Math.Exp(-Math.Tau), curve.GetPoint(Seconds(1)).Position, 1e-9);

        // Half of the damping: after a half swing the sine is 0 and the cosine is -1.
        curve = MotionCurve.Spring(100, 0, 0, default, TimeSpan.FromSeconds(1), .5, 1e-9);
        var root = Math.Sqrt(.75);
        time = Seconds(.5 / root);
        Assert.AreEqual(-100 * Math.Exp(-Math.PI * .5 / root), curve.GetPoint(time).Position, 1e-4);
        Assert.AreEqual(0, curve.GetPoint(time).Speed, 1e-3);
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(0, 3000)]
    [DataRow(0, -3000)]
    [DataRow(.25, 0)]
    [DataRow(.25, 3000)]
    [DataRow(.8, -500)]
    public void Spring_IsWhatASimulationGives(double bounce, double speed)
    {
        // The equation of a damped spring, in small steps with the method of Runge and Kutta.
        var curve = MotionCurve.Spring(10, 200, speed, default, s_eighth, bounce, 1e-9);
        var frequency = Math.Tau / .25;
        const int steps = 5000;
        const double step = .5 / steps;
        var (way, push) = (10d - 200, speed);
        for (var i = 1; i <= steps; i++)
        {
            var (w1, p1) = (push, Pull(way, push));
            var (w2, p2) = (push + (step / 2 * p1), Pull(way + (step / 2 * w1), push + (step / 2 * p1)));
            var (w3, p3) = (push + (step / 2 * p2), Pull(way + (step / 2 * w2), push + (step / 2 * p2)));
            var (w4, p4) = (push + (step * p3), Pull(way + (step * w3), push + (step * p3)));
            (way, push) = (way + (step / 6 * (w1 + (2 * w2) + (2 * w3) + w4)), push + (step / 6 * (p1 + (2 * p2) + (2 * p3) + p4)));
            var point = curve.GetPoint(Seconds(i * step));
            Assert.AreEqual(200 + way, point.Position, 1e-3);
            Assert.AreEqual(push, point.Speed, 5e-2);
        }

        double Pull(double way, double push) => (-2 * (1 - bounce) * frequency * push) - (frequency * frequency * way);
    }

    [TestMethod]
    public void Spring_FitsTheNumbersOfTimbre()
    {
        // "easing.bounce goes 4.6 % too far", and without a bounce 98.6 % of the way are done in the time.
        var bounce = MotionCurve.Spring(0, 100, 0, default, s_eighth, .3, Tolerance);
        Assert.AreEqual(104.6, GetTimes(bounce).Max(time => bounce.GetPoint(time).Position), .05);
        var calm = MotionCurve.Spring(0, 100, 0, default, s_eighth, 0, Tolerance);
        Assert.AreEqual(98.6, calm.GetPoint(s_eighth).Position, .05);
        Assert.IsLessThanOrEqualTo(100, GetTimes(calm).Max(time => calm.GetPoint(time).Position));
    }

    [TestMethod]
    public void Spring_WithAVerySmallBounce_IsLikeOneWithout()
    {
        var expected = MotionCurve.Spring(0, 300, 1000, default, s_eighth, 0, Tolerance);
        foreach (var bounce in (double[])[double.Epsilon, 1e-300, 1e-17, 1e-12])
        {
            var curve = MotionCurve.Spring(0, 300, 1000, default, s_eighth, bounce, Tolerance);
            foreach (var time in GetTimes(expected))
            {
                Assert.AreEqual(expected.GetPoint(time).Position, curve.GetPoint(time).Position, 1e-6);
                Assert.AreEqual(expected.GetPoint(time).Speed, curve.GetPoint(time).Speed, 1e-4);
            }
        }
    }

    [TestMethod]
    public void Spring_IsWithinTheTolerance_FromItsEndOn()
    {
        foreach (var bounce in s_bounces)
        {
            foreach (var speed in (double[])[0, 1e-3, -40, 5000, -100_000])
            {
                foreach (var way in (double[])[0, 1e-3, .04, 1, -300, 1e6])
                {
                    var curve = MotionCurve.Spring(way, 0, speed, default, s_eighth, bounce, Tolerance);
                    var exact = MotionCurve.Spring(way, 0, speed, default, s_eighth, bounce, 1e-200);
                    for (var i = 0; i < 400; i++)
                    {
                        // Also far behind it: a spring with a bounce comes back many times.
                        var time = new TimeSpan((long)(curve.End.Ticks * (1 + (i / 100d))) + (i * TimeSpan.TicksPerMillisecond));
                        Assert.AreEqual(new MotionPoint(0, 0), curve.GetPoint(time));
                        Assert.IsLessThanOrEqualTo(Tolerance * (1 + 1e-9), Math.Abs(exact.GetPoint(time).Position), $"bounce {bounce}, speed {speed}, way {way}, {time} after {curve.End}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void Spring_DoesNotGoOnForLong()
    {
        // 300 units with an accuracy that nobody sees: less than twice its time, and one that is there already does not start.
        Assert.IsLessThan(s_eighth * 2, MotionCurve.Spring(0, 300, 0, default, s_eighth, 0, Tolerance).End);
        Assert.AreEqual(TimeSpan.Zero, MotionCurve.Spring(300, 300, 0, default, s_eighth, 0, Tolerance).End);
        Assert.AreEqual(TimeSpan.Zero, MotionCurve.Spring(300.01, 300, 0, default, s_eighth, 0, Tolerance).End);
    }

    [TestMethod]
    public void Ease_TakesItsTimeAndIsSoft()
    {
        var curve = MotionCurve.Ease(0, 100, 0, TimeSpan.FromSeconds(1), s_eighth);
        Assert.AreEqual(new MotionPoint(0, 0), curve.GetPoint(TimeSpan.FromSeconds(1)));
        Assert.AreEqual(15.625, curve.GetPoint(TimeSpan.FromSeconds(1) + (s_eighth / 4)).Position, 1e-9);
        Assert.AreEqual(new MotionPoint(50, 600), Round(curve.GetPoint(TimeSpan.FromSeconds(1) + (s_eighth / 2))));
        Assert.AreEqual(TimeSpan.FromSeconds(1.25), curve.End);
        Assert.AreEqual(0, curve.GetPoint(curve.End - new TimeSpan(1)).Speed, 1e-3);
        Assert.AreEqual(new MotionPoint(100, 0), curve.GetPoint(curve.End));
    }

    [TestMethod]
    public void Linear_HasOneSpeed()
    {
        var curve = MotionCurve.Linear(1, 0, default, s_eighth);
        Assert.AreEqual(new MotionPoint(1, -4), Round(curve.GetPoint(default)));
        Assert.AreEqual(new MotionPoint(.25, -4), Round(curve.GetPoint(s_eighth * .75)));
        Assert.AreEqual(new MotionPoint(0, 0), curve.GetPoint(s_eighth));
    }

    [TestMethod]
    public void NewTarget_StartsWithThePlaceAndTheSpeedOfNow()
    {
        // 20 times on the way, and each time from the way before.
        foreach (var bounce in s_bounces)
        {
            Run((from, target, start) => MotionCurve.Spring(from.Position, target, from.Speed, start, s_eighth, bounce, Tolerance));
        }

        Run(static (from, target, start) => MotionCurve.Ease(from.Position, target, from.Speed, start, s_eighth));

        static void Run(Func<MotionPoint, double, TimeSpan, MotionCurve> create)
        {
            var time = TimeSpan.FromHours(3);
            var curve = create(new MotionPoint(0, 0), 200, time);
            for (var i = 0; i < 20; i++)
            {
                time += TimeSpan.FromMilliseconds(7 + (i * 5));
                var before = curve.GetPoint(time);
                curve = create(before, i % 2 == 0 ? -100 : 200 + i, time);
                var after = curve.GetPoint(time);
                Assert.AreEqual(before.Position, after.Position, 1e-9);
                Assert.AreEqual(before.Speed, after.Speed, 1e-6 * Math.Max(1, Math.Abs(before.Speed)));

                // And from there it goes on with this speed.
                var step = TimeSpan.FromMicroseconds(1);
                Assert.AreEqual(before.Position + (before.Speed * 1e-6), curve.GetPoint(time + step).Position, 1e-5);
            }
        }
    }

    [TestMethod]
    public void Numbers_AreTheSameAfterManyYears()
    {
        var start = TimeSpan.FromDays(365 * 1000) + new TimeSpan(7);
        foreach (var bounce in s_bounces)
        {
            var now = MotionCurve.Spring(3, 700, 90, default, s_eighth, bounce, Tolerance);
            var later = MotionCurve.Spring(3, 700, 90, start, s_eighth, bounce, Tolerance);
            Assert.AreEqual(start + now.End, later.End);
            foreach (var time in GetTimes(now))
            {
                Assert.AreEqual(now.GetPoint(time), later.GetPoint(start + time));
            }
        }
    }

    [TestMethod]
    public void NoInput_GivesANumberThatIsNone()
    {
        double[] numbers = [0, double.Epsilon, 1e-9, .1, 1, 1e4, 1e100, 1e300, double.MaxValue];
        double[] signed = [.. numbers, .. numbers.Select(static number => -number)];
        TimeSpan[] durations = [TimeSpan.Zero, new(1), TimeSpan.FromMilliseconds(1), s_eighth, TimeSpan.FromDays(1000), TimeSpan.MaxValue];
        TimeSpan[] starts = [TimeSpan.MinValue, default, TimeSpan.FromDays(10_000), TimeSpan.MaxValue];
        TimeSpan[] times = [TimeSpan.MinValue, default, new(1), TimeSpan.FromMilliseconds(100), TimeSpan.FromDays(10_000), TimeSpan.MaxValue];
        foreach (var duration in durations)
        {
            foreach (var start in starts)
            {
                foreach (var from in signed)
                {
                    foreach (var speed in signed)
                    {
                        Check(MotionCurve.Ease(from, 1, speed, start, duration));
                        Check(MotionCurve.Linear(from, speed, start, duration));
                        foreach (var bounce in s_bounces)
                        {
                            Check(MotionCurve.Spring(from, -7, speed, start, duration, bounce, Tolerance));
                        }
                    }
                }
            }
        }

        void Check(in MotionCurve curve)
        {
            Assert.IsGreaterThanOrEqualTo(curve.Start, curve.End);
            foreach (var time in times)
            {
                var point = curve.GetPoint(time);
                if (!double.IsFinite(point.Position) || !double.IsFinite(point.Speed))
                {
                    Assert.Fail($"{curve} is {point} at {time}.");
                }
            }
        }
    }

    [TestMethod]
    public void BadNumbers_AreRefused()
    {
        foreach (var bad in (double[])[double.NaN, double.PositiveInfinity, double.NegativeInfinity])
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Rest(bad));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Spring(bad, 0, 0, default, s_eighth, 0, Tolerance));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Spring(0, bad, 0, default, s_eighth, 0, Tolerance));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Spring(0, 0, bad, default, s_eighth, 0, Tolerance));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Spring(0, 0, 0, default, s_eighth, bad, Tolerance));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Spring(0, 0, 0, default, s_eighth, 0, bad));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Linear(0, bad, default, s_eighth));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Motion.Eighth.GetDuration(bad));
        }

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Spring(0, 0, 0, default, s_eighth, 1, Tolerance));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MotionCurve.Ease(0, 0, 0, default, new TimeSpan(-1)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Motion(new TimeSpan(-1)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Motion(s_eighth, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Motion.Eighth.GetDuration(0));
    }

    [TestMethod]
    public void Default_Rests()
    {
        Assert.AreEqual(new MotionPoint(0, 0), default(MotionCurve).GetPoint(TimeSpan.FromSeconds(1)));
        Assert.AreEqual(new MotionPoint(5, 0), MotionCurve.Rest(5).GetPoint(default));
        Assert.AreEqual(new MotionPoint(5, 0), MotionCurve.Spring(0, 5, 100, default, TimeSpan.Zero, 0, Tolerance).GetPoint(default));
    }

    [TestMethod]
    public void Motion_FollowsTheTempo()
    {
        Assert.AreEqual(TimeSpan.FromMilliseconds(250), Motion.Eighth.GetDuration(120));
        Assert.AreEqual(TimeSpan.FromMilliseconds(500), Motion.Eighth.GetDuration(60));
        Assert.AreEqual(Motion.Quarter.GetDuration(144), Motion.Eighth.GetDuration(72));
        Assert.AreEqual(Motion.None, default);
        Assert.AreEqual(TimeSpan.Zero, Motion.None.GetDuration(120));
        Assert.AreEqual(Motion.Eighth, new Motion(TimeSpan.FromMilliseconds(250)));
    }

    private static TimeSpan Seconds(double seconds) => new((long)Math.Round(seconds * TimeSpan.TicksPerSecond));

    private static IEnumerable<TimeSpan> GetTimes(MotionCurve curve)
    {
        for (var i = 0; i <= 1000; i++)
        {
            yield return curve.End * (i / 1000d);
        }
    }

    private static MotionPoint Round(MotionPoint point) => new(Math.Round(point.Position, 9), Math.Round(point.Speed, 6));
}
