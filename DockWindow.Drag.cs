using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PebbleDock;

public partial class DockWindow
{
    private const string PinFormat = "PebbleDock.Pin";
    private Button? pressedPin;
    private Point pressPosition;
    private string? movingPath;
    private bool showingDropCue;
    private long lastEdgeScroll;

    private void StartTracking(object sender, MouseButtonEventArgs e)
    {
        pressedPin = (Button)sender;
        pressPosition = e.GetPosition(this);
    }

    private void TryStartDrag(object sender, MouseEventArgs e)
    {
        if (pressedPin != sender || e.LeftButton != MouseButtonState.Pressed || movingPath != null) return;
        var offset = e.GetPosition(this) - pressPosition;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var button = (Button)sender;
        pressedPin = null;
        movingPath = (string)button.Tag;
        ResetLens();
        button.ReleaseMouseCapture();
        button.Opacity = 0.5;
        try
        {
            DragDrop.DoDragDrop(button, new DataObject(PinFormat, movingPath), DragDropEffects.Move);
        }
        finally
        {
            button.Opacity = 1;
            movingPath = null;
            ClearDropCue();
        }
    }

    private DragDropEffects GetEffect(DragEventArgs e)
    {
        if (movingPath != null && e.Data.GetDataPresent(PinFormat, false))
            return e.AllowedEffects & DragDropEffects.Move;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return DragDropEffects.None;
        if ((e.AllowedEffects & DragDropEffects.Link) != 0) return DragDropEffects.Link;
        return e.AllowedEffects & DragDropEffects.Copy;
    }

    private int SlotAt(DragEventArgs e)
    {
        double x = e.GetPosition(Viewport).X;
        double contentX = Math.Max(0, Math.Min(x, Viewport.ActualWidth)) + Viewport.HorizontalOffset;
        return Math.Max(0, Math.Min(paths.Count, (int)Math.Floor(contentX / PinWidth + 0.5)));
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = GetEffect(e);
        e.Handled = true;
        if (e.Effects == DragDropEffects.None) { ClearDropCue(); return; }
        if (!showingDropCue)
        {
            showingDropCue = true;
            ResetLens();
            DockLayout.UpdateLayout();
            Shell.SetResourceReference(Border.BorderBrushProperty, "ThemeAccent");
        }
        double x = e.GetPosition(Viewport).X;
        var tick = System.Diagnostics.Stopwatch.GetTimestamp();
        if (Viewport.ScrollableWidth > 0 && tick - lastEdgeScroll > System.Diagnostics.Stopwatch.Frequency / 7)
        {
            if (x < 16) Viewport.ScrollToHorizontalOffset(Viewport.HorizontalOffset - PinWidth);
            else if (x > Viewport.ActualWidth - 16) Viewport.ScrollToHorizontalOffset(Viewport.HorizontalOffset + PinWidth);
            lastEdgeScroll = tick;
        }
        var markerX = SlotAt(e) * PinWidth - Viewport.HorizontalOffset - 1.5;
        Canvas.SetLeft(SlotMark, Math.Max(0, Math.Min(markerX, SlotLayer.ActualWidth - 3)));
        SlotMark.Visibility = Visibility.Visible;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Effects = GetEffect(e);
        e.Handled = true;
        ClearDropCue();
        if (e.Effects == DragDropEffects.None) return;
        int slot = SlotAt(e);
        if (movingPath != null && e.Effects == DragDropEffects.Move)
            Commit(DockLibrary.Move(paths, paths.IndexOf(movingPath), slot));
        else if (e.Data.GetData(DataFormats.FileDrop) is string[] dropped)
            Commit(DockLibrary.Insert(paths, dropped, slot));
    }

    private void OnDragLeave(object sender, DragEventArgs e) => ClearDropCue();

    private void ClearDropCue()
    {
        SlotMark.Visibility = Visibility.Collapsed;
        if (!showingDropCue) return;
        showingDropCue = false;
        Shell.SetResourceReference(Border.BorderBrushProperty, "DockRim");
    }
}
