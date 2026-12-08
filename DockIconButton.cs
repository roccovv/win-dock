using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PebbleDock;

public sealed class DockIconButton : Button
{
    public static readonly DependencyProperty MagnificationProperty = DependencyProperty.Register(
        nameof(Magnification), typeof(double), typeof(DockIconButton), new PropertyMetadata(1.0, OnScaleChanged));
    public static readonly DependencyProperty LiftProperty = DependencyProperty.Register(
        nameof(Lift), typeof(double), typeof(DockIconButton), new PropertyMetadata(0.0, OnLiftChanged));

    public double Magnification => (double)GetValue(MagnificationProperty);
    public double Lift => (double)GetValue(LiftProperty);
    private double artworkSize, restingWidth, filteredTarget = 1;
    internal double TargetMagnification { get; set; } = 1;
    internal double RestingWidth => restingWidth;
    internal double ArtworkSize => artworkSize;
    private readonly ScaleTransform scaleTransform = new();
    private readonly TranslateTransform bounceTransform = new();

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("Artwork") is FrameworkElement artwork)
            artwork.RenderTransform = new TransformGroup { Children = { scaleTransform, bounceTransform } };
    }

    private static void OnLiftChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((DockIconButton)d).bounceTransform.Y = (double)e.NewValue;

    internal void SetRestingSize(double size, double slotWidth)
    {
        artworkSize = size;
        restingWidth = slotWidth;
        Padding = new Thickness(0, 0, 0, (66 - size) / 2);
        ResizeSlot();
    }

    private static void OnScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((DockIconButton)d).ResizeSlot();

    private void ResizeSlot()
    {
        var extra = artworkSize * (Magnification - 1);
        scaleTransform.ScaleX = scaleTransform.ScaleY = Magnification;
        Width = restingWidth + extra;
        Height = 66 + extra;
    }

    internal void SnapMagnification(double scale)
    {
        TargetMagnification = filteredTarget = scale;
        SetValue(MagnificationProperty, scale);
    }

    internal bool AdvanceMagnification(double decay, double carry)
    {
        // Two stages keep the visible speed continuous when the pointer changes the target.
        double target = TargetMagnification;
        double pending = filteredTarget - target;
        double scale = target + (Magnification - target) * decay + pending * carry;
        filteredTarget = target + pending * decay;
        if (Math.Abs(scale - target) < 0.001 && Math.Abs(filteredTarget - target) < 0.001)
        {
            SnapMagnification(target);
            return false;
        }
        SetValue(MagnificationProperty, scale);
        return true;
    }

    internal void Bounce(int speed)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        double height = artworkSize * Magnification * (40.0 / 90);
        var animation = new DoubleAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop,
            SpeedRatio = speed / 100.0,
            KeyFrames =
            {
                new DiscreteDoubleKeyFrame(Lift, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                new SplineDoubleKeyFrame(-height, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(530)), DockMotion.Ease),
                new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1)), DockMotion.Ease)
            }
        };
        BeginAnimation(LiftProperty, animation);
    }
}
