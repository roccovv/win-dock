using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace PebbleDock;

public partial class AppearanceWindow : Window
{
    private readonly DockAppearance appearance;
    private readonly Action apply;
    private readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private bool ready, dirty;
    private readonly string settingsPath;
    private readonly StartupShortcut startup;
    private bool startupEnabled;

    internal AppearanceWindow(DockAppearance appearance, Action apply, string? settingsPath = null, StartupShortcut? startup = null)
    {
        this.appearance = appearance;
        this.apply = apply;
        this.settingsPath = settingsPath ?? DockAppearance.SettingsPath;
        this.startup = startup ?? new StartupShortcut();
        InitializeComponent();
        VersionValue.Text = $"v{GitHubUpdates.CurrentVersion}";
        ShowValues();
        try { StartupSwitch.IsChecked = startupEnabled = this.startup.IsEnabled(); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            StartupSwitch.IsEnabled = false;
            StartupSwitch.ToolTip = "无法读取启动设置。\n" + e.Message;
        }
        saveTimer.Tick += (_, _) => Save();
    }

    private void StartupClicked(object sender, RoutedEventArgs e)
    {
        bool enabled = StartupSwitch.IsChecked == true;
        try
        {
            startup.SetEnabled(enabled);
            startupEnabled = enabled;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is COMException)
        {
            StartupSwitch.IsChecked = startupEnabled;
            MessageBox.Show(this, "无法更新自动启动设置。\n\n" + error.Message, "Pebble Dock",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ShowValues()
    {
        ready = false;
        ColorHex.Text = appearance.BackgroundColor;
        ColorHex.ClearValue(Control.BorderBrushProperty);
        ColorSwatch.Background = new SolidColorBrush(appearance.Tint);
        Transparency.Value = appearance.Transparency;
        Blur.Value = appearance.Blur;
        Zoom.Value = appearance.ZoomPercent;
        Speed.Value = appearance.SpeedPercent;
        ShowReadings();
        ready = true;
    }

    private void ColorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!ready) return;
        var color = DockAppearance.ParseColor(ColorHex.Text);
        if (color == null)
        {
            ColorHex.SetResourceReference(Control.BorderBrushProperty, "SettingsInvalid");
            return;
        }
        ColorHex.ClearValue(Control.BorderBrushProperty);
        if (appearance.Tint == color.Value) return;
        appearance.Tint = color.Value;
        ColorSwatch.Background = new SolidColorBrush(color.Value);
        ApplyAndScheduleSave();
    }

    private void NormalizeColorText(object sender, KeyboardFocusChangedEventArgs e) =>
        ColorHex.Text = appearance.BackgroundColor;

    private void ColorKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ColorHex.Text = appearance.BackgroundColor;
        ColorHex.SelectAll();
        e.Handled = true;
    }

    private void PickColor(object sender, RoutedEventArgs e)
    {
        var tint = appearance.Tint;
        using var dialog = new Forms.ColorDialog
        {
            FullOpen = true,
            Color = System.Drawing.Color.FromArgb(tint.R, tint.G, tint.B)
        };
        if (dialog.ShowDialog(new DialogOwner(this)) == Forms.DialogResult.OK)
        {
            var selected = dialog.Color;
            ColorHex.Text = $"#{selected.R:X2}{selected.G:X2}{selected.B:X2}";
        }
    }

    private void ShowReadings()
    {
        TransparencyValue.Text = $"{appearance.Transparency}%";
        BlurValue.Text = $"{appearance.Blur} DIP";
        ZoomValue.Text = $"{appearance.ZoomPercent / 100.0:0.##}×";
        SpeedValue.Text = $"{appearance.SpeedPercent / 100.0:0.##}×";
    }

    private void Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready) return;
        appearance.Transparency = (int)Math.Round(Transparency.Value);
        appearance.Blur = (int)Math.Round(Blur.Value);
        appearance.ZoomPercent = (int)Math.Round(Zoom.Value);
        appearance.SpeedPercent = (int)Math.Round(Speed.Value);
        ShowReadings();
        ApplyAndScheduleSave();
    }

    private void ApplyAndScheduleSave()
    {
        apply();
        dirty = true;
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void Save()
    {
        saveTimer.Stop();
        if (!dirty) return;
        try { DockLibrary.SaveJson(settingsPath, appearance); dirty = false; }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SerializationException)
        {
            MessageBox.Show(this, "无法保存外观设置。\n\n" + e.Message, "Pebble Dock", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Reset(object sender, RoutedEventArgs e)
    {
        appearance.CopyFrom(new DockAppearance());
        ShowValues();
        ApplyAndScheduleSave();
    }

    private void Finish(object sender, RoutedEventArgs e) => Close();
    protected override void OnClosing(CancelEventArgs e) { Save(); base.OnClosing(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnKeyDown(e);
    }
}
