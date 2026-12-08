using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PebbleDock;

public partial class DockWindow
{
    private readonly List<DockIconButton> motionItems = new();
    private readonly List<DockIconButton> animatingIcons = new();
    private long lastMotionTick;
    private int lensIndex = -1;
    private double lensFraction = 0.5;
    private double restingFrameWidth;
    private bool frameExpanded;

    private void TrackPointer(object sender, MouseEventArgs e)
    {
        if (movingPath != null || showingDropCue || e.LeftButton == MouseButtonState.Pressed) return;
        FollowPointer(e.GetPosition(this).X);
    }

    private void FollowPointer(double x)
    {
        if (motionItems.Count == 0) return;
        SetFrameExpanded(true);

        // Use window coordinates and settled slot boundaries. Animated hit targets can
        // change under a stationary cursor, especially beside the divider.
        int lastPin = motionItems.Count - 1;
        double menuEnd = SlotEdge(0, right: true);
        double scroll = BackButton.Visibility == Visibility.Visible ? ScrollButtonWidth : 0;
        double forwardStart = (Width + MenuButton.RestingWidth + DividerWidth + ScrollArea.MaxWidth) / 2;
        int index;
        if (lastPin == 0 || x < menuEnd + DividerWidth / 2) index = 0;
        else if (scroll > 0 && (x < menuEnd + DividerWidth + scroll || x >= forwardStart))
        {
            UpdateLens(-1, 0.5);
            return;
        }
        else
        {
            int low = 1, high = lastPin;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                if (x < SlotEdge(mid, right: true)) high = mid;
                else low = mid + 1;
            }
            index = low;
        }
        double left = SlotEdge(index, right: false);
        double width = SlotEdge(index, right: true) - left;
        UpdateLens(index, Math.Max(0, Math.Min(1, (x - left) / width)));
    }

    // At a boundary the two touching icons are fully enlarged. All other slots are at rest.
    private double SlotEdge(int index, bool right)
    {
        int other = index + (right ? 1 : -1);
        int lastPin = motionItems.Count - 1;
        double extra = appearance.ZoomPercent / 100.0 - 1;
        bool Enlarged(int i) => i == index || i == other;
        bool IsPin(int i) => i > 0 && i <= lastPin;
        double menu = MenuButton.RestingWidth + (Enlarged(0) ? MenuButton.ArtworkSize * extra : 0);
        double pinGrowth = PinSize * extra;
        double pins = paths.Count * PinWidth + ((IsPin(index) ? 1 : 0) + (IsPin(other) ? 1 : 0)) * pinGrowth;
        double viewport = Math.Min(ScrollArea.MaxWidth, Math.Max(ScrollArea.MinWidth, pins));
        double arrow = BackButton.Visibility == Visibility.Visible ? ScrollButtonWidth : 0;
        double row = menu + DividerWidth + viewport + 2 * arrow;
        double start = (Width - row) / 2;
        if (index == 0) return start + (right ? menu : 0);

        double before = (index - 1) * PinWidth + (!right && IsPin(other) ? pinGrowth : 0);
        double maxOffset = Math.Max(0, pins - viewport);
        // At the scroll limit WPF follows the animated extent. Project the end of
        // the settled extent instead, so hovering the last visible pin stays stable.
        bool atEnd = Viewport.ScrollableWidth > 0 && Viewport.ScrollableWidth - Viewport.HorizontalOffset < 0.5;
        double offset = atEnd ? maxOffset : Math.Min(Viewport.HorizontalOffset, maxOffset);
        return start + menu + DividerWidth + arrow + before - offset + (right ? PinWidth + pinGrowth : 0);
    }

    private void LeaveDock(object sender, MouseEventArgs e)
    {
        SetFrameExpanded(false);
        UpdateLens(-1, 0.5);
    }

    private void SetFrameExpanded(bool expanded, bool animate = true)
    {
        if (frameExpanded == expanded && animate) return;
        bool changed = frameExpanded != expanded;
        frameExpanded = expanded;
        double target = expanded ? Width : restingFrameWidth;
        double from = Frame.Width;
        Frame.Width = target;
        double duration = animate ? DockMotion.Duration(expanded ? DockMotion.EnterMs : DockMotion.LeaveMs, appearance.SpeedPercent) : 0;
        Frame.BeginAnimation(WidthProperty, DockMotion.Transition(from, target, duration));
        if (changed) UpdateGlassOpacity(duration);
        double growth = expanded ? PinSize * (appearance.ZoomPercent / 100.0 - 1) : 0;
        HoverSurface.Margin = new Thickness(12, Math.Min(65, 79 - growth), 12, 13);
    }

    private void ResetLens()
    {
        // An exit animation can still be running when an Explorer drag enters.
        StopMagnification();
        foreach (var button in motionItems) button.SnapMagnification(1);
        lensIndex = -1;
    }

    private void UpdateLens(int index, double fraction)
    {
        if (lensIndex >= 0)
        {
            for (int i = Math.Max(0, lensIndex - 1); i <= Math.Min(motionItems.Count - 1, lensIndex + 1); i++)
                if (index < 0 || Math.Abs(i - index) > 1) AimIcon(motionItems[i], 1);
        }
        lensIndex = index;
        lensFraction = fraction;
        if (index < 0 || index >= motionItems.Count) return;

        // Moving through the current slot transfers its neighbors' share of the extra width.
        double extra = appearance.ZoomPercent / 100.0 - 1;
        AimIcon(motionItems[index], 1 + extra);
        if (index > 0) AimIcon(motionItems[index - 1], 1 + extra * (1 - fraction));
        if (index + 1 < motionItems.Count) AimIcon(motionItems[index + 1], 1 + extra * fraction);
    }

    private void AimIcon(DockIconButton button, double scale)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            button.SnapMagnification(scale);
            return;
        }
        button.TargetMagnification = scale;
        if (button.Magnification == scale || animatingIcons.Contains(button)) return;
        if (animatingIcons.Count == 0)
        {
            lastMotionTick = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += AdvanceMagnification;
        }
        animatingIcons.Add(button);
    }

    private void AdvanceMagnification(object? sender, EventArgs e)
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = (now - lastMotionTick) * 1000.0 / Stopwatch.Frequency;
        lastMotionTick = now;
        double timeConstant = DockMotion.Duration(DockMotion.FollowTimeConstantMs, appearance.SpeedPercent);
        double step = timeConstant > 0 ? elapsed / timeConstant : double.PositiveInfinity;
        double decay = Math.Exp(-step);
        double carry = decay > 0 ? step * decay : 0;
        for (int i = animatingIcons.Count - 1; i >= 0; i--)
        {
            if (!animatingIcons[i].AdvanceMagnification(decay, carry)) animatingIcons.RemoveAt(i);
        }
        if (animatingIcons.Count == 0) StopMagnification();
    }

    private void StopMagnification()
    {
        CompositionTarget.Rendering -= AdvanceMagnification;
        animatingIcons.Clear();
    }
}
