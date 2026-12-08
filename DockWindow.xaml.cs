using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace PebbleDock;

public partial class DockWindow : Window
{
    private const double PinWidth = 56;
    private const double PinSize = 40;
    private const double DividerWidth = 13;
    private const double ScrollButtonWidth = 24;
    private readonly DockLibrary library = new(DockLibrary.UserSettings);
    private readonly ShellIcons icons = new();
    private List<string> paths = new();


    public DockWindow()
    {
        InitializeComponent();
        MenuButton.SetRestingSize(34, 48);
        LoadAppearance();
        ContextMenu = MakeDockMenu();
        try { paths = library.Load(); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SerializationException)
        {
            paths = DockLibrary.Defaults();
            Loaded += (_, _) => Notify("无法读取固定列表，已显示初始应用。", e.Message);
        }
        RenderPins();
        PositionDock();
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            desktopPlacement = new DesktopPlacement(HwndSource.FromHwnd(hwnd));
            PositionDock();
        };
        Loaded += (_, _) => PositionDock();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(new Action(PositionDock));
        SystemEvents.UserPreferenceChanged += PreferencesChanged;
        SystemParameters.StaticPropertyChanged += SystemPropertyChanged;
        SystemEvents.DisplaySettingsChanged += DisplayChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        StopMagnification();
        SystemEvents.UserPreferenceChanged -= PreferencesChanged;
        backdropClosed = true;
        appearanceWindow?.Close();
        SystemParameters.StaticPropertyChanged -= SystemPropertyChanged;
        SystemEvents.DisplaySettingsChanged -= DisplayChanged;
        icons.Dispose();
        base.OnClosed(e);
    }

    private void SystemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea)) DisplayChanged(sender, EventArgs.Empty);
    }

    private void DisplayChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(new Action(PositionDock));
    }

    private void PositionDock()
    {
        var work = SystemParameters.WorkArea;
        double chrome = 40 + MenuButton.RestingWidth + DividerWidth;
        var spread = Math.Ceiling(2 * PinSize * (appearance.ZoomPercent / 100.0 - 1));
        var desired = chrome + Math.Max(ScrollArea.MinWidth, paths.Count * PinWidth) + spread;
        Width = Math.Min(desired, Math.Max(1, work.Width - 8));
        var overflow = desired > Width ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Visibility = ForwardButton.Visibility = overflow;
        ScrollArea.MaxWidth = overflow == Visibility.Visible
            ? Math.Max(ScrollArea.MinWidth, Width - chrome - 2 * ScrollButtonWidth - spread) : double.PositiveInfinity;
        restingFrameWidth = Math.Max(1, Width - spread);
        SetFrameExpanded(frameExpanded, animate: false);
        var position = new Point(work.Left + (work.Width - Width) / 2, work.Bottom - Height);
        if (desktopPlacement == null)
        {
            Left = position.X;
            Top = position.Y;
        }
        else
        {
            desktopPlacement.Place(position);
            ScheduleWallpaper();
        }
    }

    private bool Commit(List<string> next)
    {
        if (paths.SequenceEqual(next, StringComparer.OrdinalIgnoreCase)) return false;
        try { library.Save(next); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SerializationException)
        {
            Notify("无法保存固定列表。", e.Message);
            return false;
        }
        foreach (var removed in paths.Except(next, StringComparer.OrdinalIgnoreCase)) icons.Forget(removed);
        paths = next;
        RenderPins();
        PositionDock();
        return true;
    }

    private void RenderPins()
    {
        ResetLens();
        motionItems.Clear();
        motionItems.Add(MenuButton);
        Pins.Children.Clear();
        EmptyHint.Visibility = paths.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (string path in paths)
        {
            var image = new Image
            {
                Width = PinSize, Height = PinSize,
                Source = (ImageSource)FindResource("FallbackIcon")
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var name = DockLibrary.DisplayName(path);
            var button = new DockIconButton
            {
                Tag = path,
                Content = image, ToolTip = name, ContextMenu = MakePinMenu(path)
            };
            button.SetRestingSize(PinSize, PinWidth);
            motionItems.Add(button);
            AutomationProperties.SetName(button, name);
            button.Click += (_, _) => Launch(path);
            button.PreviewMouseLeftButtonDown += StartTracking;
            button.PreviewMouseMove += TryStartDrag;
            button.PreviewMouseLeftButtonUp += (_, _) => pressedPin = null;
            Pins.Children.Add(button);
            SetIcon(image, path);
        }
    }

    private async void SetIcon(Image image, string path)
    {
        var source = await icons.GetAsync(path).ConfigureAwait(false);
        if (source != null && !image.Dispatcher.HasShutdownStarted)
            _ = image.Dispatcher.BeginInvoke(new Action(() => image.Source = source));
    }

    private void Launch(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            Notify("找不到这个项目。", path + "\n\n可以在图标上右键移除，再拖入新位置。");
            return;
        }
        try
        {
            var start = new ProcessStartInfo(path) { UseShellExecute = true };
            if (string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
                start.WorkingDirectory = Path.GetDirectoryName(path);
            using var process = Process.Start(start);
            var extension = Path.GetExtension(path);
            if (string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var index = paths.IndexOf(path);
                if (index >= 0) ((DockIconButton)Pins.Children[index]).Bounce(appearance.SpeedPercent);
            }
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { } // User cancelled the shell operation.
        catch (Exception e) when (e is Win32Exception || e is InvalidOperationException || e is IOException || e is UnauthorizedAccessException)
        {
            Notify("无法打开这个项目。", e.Message);
        }
    }

    private void Notify(string title, string detail) =>
        MessageBox.Show(this, title + "\n\n" + detail, "Pebble Dock", MessageBoxButton.OK, MessageBoxImage.Information);

    private void ScrollBack(object sender, RoutedEventArgs e) => Viewport.ScrollToHorizontalOffset(Viewport.HorizontalOffset - PinWidth * 3);
    private void ScrollForward(object sender, RoutedEventArgs e) => Viewport.ScrollToHorizontalOffset(Viewport.HorizontalOffset + PinWidth * 3);
    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        Viewport.ScrollToHorizontalOffset(Viewport.HorizontalOffset - Math.Sign(e.Delta) * PinWidth * 2);
        e.Handled = true;
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Left && e.Key != Key.Right) return;
        var current = Keyboard.FocusedElement as UIElement;
        if (current != null) e.Handled = current.MoveFocus(new TraversalRequest(
            e.Key == Key.Left ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
    }

}
