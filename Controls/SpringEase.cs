using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace DynamicIsland.Controls;

/// <summary>Damped spring curve, similar to the iPhone Dynamic Island animation.</summary>
public sealed class SpringEase : EasingFunctionBase
{
    public double Damping { get; set; } = 0.72;
    public double Frequency { get; set; } = 11;

    public SpringEase()
    {
        EasingMode = EasingMode.EaseIn; // use the curve exactly as defined below
    }

    protected override double EaseInCore(double t)
    {
        double z = Damping, w = Frequency, wd = w * Math.Sqrt(1 - z * z);
        return 1 - Math.Exp(-z * w * t) * (Math.Cos(wd * t) + z * w / wd * Math.Sin(wd * t));
    }

    protected override Freezable CreateInstanceCore() => new SpringEase { Damping = Damping, Frequency = Frequency };
}
