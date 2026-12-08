using System;
using System.IO;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Rectangle = System.Drawing.Rectangle;

namespace PebbleDock;

public partial class DockWindow
{
    private int reservedZoom;
    private DockAppearance appearance = new();
    private AppearanceWindow? appearanceWindow;
    private DesktopPlacement? desktopPlacement;
    private bool backdropClosed, sampling, pendingSample;
    private int wallpaperRevision;
    private Rectangle lastSample;
    private int lastRevision = -1;

    private void LoadAppearance()
    {
        try { appearance = DockAppearance.Load(DockAppearance.SettingsPath); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SerializationException)
        {
            Loaded += (_, _) => Notify("无法读取外观设置，已使用默认值。", e.Message);
        }
        // This brush is mutable per window. Transparency affects the tint, leaving the icons fully legible.
        Shell.Background = Shell.Background.Clone();
        ApplyAppearance();
    }

    private void OpenAppearance()
    {
        if (appearanceWindow != null) { appearanceWindow.Activate(); return; }
        var work = SystemParameters.WorkArea;
        appearanceWindow = new AppearanceWindow(appearance, ApplyAppearance);
        const double edgeMargin = 12;
        appearanceWindow.Width = Math.Min(appearanceWindow.Width, Math.Max(1, work.Width - 2 * edgeMargin));
        appearanceWindow.Height = Math.Min(appearanceWindow.Height, Math.Max(1, work.Height - 2 * edgeMargin));
        appearanceWindow.Left = work.Left + (work.Width - appearanceWindow.Width) / 2;
        var dockTop = work.Bottom - Height + Shell.Margin.Top;
        appearanceWindow.Top = Math.Max(work.Top + edgeMargin, dockTop - edgeMargin - appearanceWindow.Height);
        appearanceWindow.Closed += (_, _) => appearanceWindow = null;
        appearanceWindow.Show();
        appearanceWindow.Activate();
    }

    private void ApplyAppearance()
    {
        AppPalette.Apply(appearance.Tint);
        ((SolidColorBrush)Shell.Background).Color = appearance.Tint;
        UpdateGlassOpacity(IsLoaded ? DockMotion.Duration(DockMotion.EnterMs, appearance.SpeedPercent) : 0);
        WallpaperBlur.Radius = appearance.Blur;
        Wallpaper.Visibility = appearance.Blur > 0 && appearance.Transparency > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (reservedZoom != appearance.ZoomPercent)
        {
            reservedZoom = appearance.ZoomPercent;
            PositionDock();
        }
        UpdateLens(lensIndex, lensFraction);
        ScheduleWallpaper();
    }

    private void UpdateGlassOpacity(double milliseconds)
    {
        var brush = Shell.Background;
        double idle = 1 - appearance.Transparency / 100.0;
        // A small lift on entry, held for the whole hover session. Both slider
        // endpoints stay exact, including when reversing a fade mid-animation.
        double target = frameExpanded ? idle + 0.16 * idle * (1 - idle) : idle;
        if (milliseconds > 0 && Math.Abs((double)brush.GetAnimationBaseValue(Brush.OpacityProperty) - target) < 0.0001)
            return;
        var fade = DockMotion.Transition(brush.Opacity, target, milliseconds);
        brush.Opacity = target;
        brush.BeginAnimation(Brush.OpacityProperty, fade);
    }

    private void ShellSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ClipWallpaper();
        // A shadow under translucent fill would gray the white glass. Cut the
        // rounded interior out of the shadow layer after the effect is rendered.
        var cutout = new GeometryGroup { FillRule = FillRule.EvenOdd };
        cutout.Children.Add(new RectangleGeometry(new Rect(Frame.RenderSize)));
        var shellBounds = new Rect(Shell.TranslatePoint(new Point(), ShadowLayer), e.NewSize);
        cutout.Children.Add(new RectangleGeometry(shellBounds, Shell.CornerRadius.TopLeft, Shell.CornerRadius.TopLeft));
        cutout.Freeze();
        ShadowLayer.Clip = cutout;
    }

    private void ClipWallpaper()
    {
        if (Glass == null || Shell == null) return;
        var x = (Glass.ActualWidth - Shell.ActualWidth) / 2;
        Glass.Clip = new RectangleGeometry(new Rect(x, 0, Shell.ActualWidth, Glass.ActualHeight), 22, 22);
    }

    private void GlassSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ClipWallpaper();
        Wallpaper.Width = e.NewSize.Width + 52;
        Wallpaper.Height = e.NewSize.Height + 52;
        ScheduleWallpaper();
    }

    private void PreferencesChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (Dispatcher.HasShutdownStarted) return;
        Dispatcher.BeginInvoke(new Action(() => { wallpaperRevision++; PositionDock(); }));
    }

    private void ScheduleWallpaper()
    {
        if (desktopPlacement == null || backdropClosed || pendingSample) return;
        pendingSample = true;
        Dispatcher.BeginInvoke(new Action(UpdateWallpaper), DispatcherPriority.ContextIdle);
    }

    private async void UpdateWallpaper()
    {
        pendingSample = false;
        if (backdropClosed || sampling || Wallpaper.Visibility != Visibility.Visible || Glass.ActualWidth <= 0) return;
        var start = Glass.PointToScreen(new Point(-26, -26));
        var end = Glass.PointToScreen(new Point(Glass.ActualWidth + 26, Glass.ActualHeight + 26));
        var region = Rectangle.FromLTRB((int)Math.Round(start.X), (int)Math.Round(start.Y), (int)Math.Round(end.X), (int)Math.Round(end.Y));
        if (region.Width <= 0 || region.Height <= 0 || (lastSample == region && lastRevision == wallpaperRevision)) return;
        lastSample = region;
        lastRevision = wallpaperRevision;
        sampling = true;
        try
        {
            var source = await Task.Run(() => DesktopWallpaper.Sample(region));
            if (!backdropClosed) Wallpaper.Source = source;
        }
        finally
        {
            sampling = false;
            // Coalesce resize/theme changes that arrived during the decode.
            ScheduleWallpaper();
        }
    }
}
