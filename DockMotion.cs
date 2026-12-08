using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace PebbleDock;

internal static class DockMotion
{
    public const double EnterMs = 190;
    public const double LeaveMs = 235;
    public const double FollowTimeConstantMs = 22;

    public static double Duration(double milliseconds, int speedPercent) =>
        SystemParameters.ClientAreaAnimation ? milliseconds * 100 / speedPercent : 0;

    public static KeySpline Ease { get; } = MakeSpline();

    private static KeySpline MakeSpline()
    {
        var spline = new KeySpline(0.30, 0, 0.24, 1);
        spline.Freeze();
        return spline;
    }

    public static DoubleAnimationUsingKeyFrames? Transition(double from, double to, double milliseconds)
    {
        if (milliseconds <= 0 || double.IsNaN(from) || Math.Abs(from - to) < 0.0001) return null;
        var end = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(milliseconds));
        return new DoubleAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop,
            KeyFrames =
            {
                new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                new SplineDoubleKeyFrame(to, end, Ease)
            }
        };
    }
}
