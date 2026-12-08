using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Media;

namespace PebbleDock;

[DataContract]
internal sealed class DockAppearance
{
    public static string SettingsPath => Path.Combine(Path.GetDirectoryName(DockLibrary.UserSettings)!, "appearance.json");

    private static readonly Color DefaultTint = Colors.White;
    [DataMember] private int PresetVersion { get; set; } = 2;
    public Color Tint { get; set; } = DefaultTint;

    [DataMember]
    public string BackgroundColor
    {
        get => $"#{Tint.R:X2}{Tint.G:X2}{Tint.B:X2}";
        private set => Tint = ParseColor(value) ?? DefaultTint;
    }

    public static Color? ParseColor(string? text)
    {
        var hex = text?.Trim();
        if (hex != null && hex.StartsWith("#", StringComparison.Ordinal)) hex = hex.Substring(1);
        if (hex?.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            return null;
        return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    [DataMember] public int Transparency { get; set; } = 100;
    [DataMember] public int Blur { get; set; } = 4;
    [DataMember] public int ZoomPercent { get; set; } = 160;
    [DataMember] public int SpeedPercent { get; set; } = 100;

    // DataContractJsonSerializer skips initializers. Missing fields use the same defaults as a new Dock.
    [OnDeserializing]
    private void SetDefaults(StreamingContext context) => CopyFrom(new DockAppearance());

    public void CopyFrom(DockAppearance other)
    {
        Tint = other.Tint;
        Transparency = other.Transparency;
        Blur = other.Blur;
        ZoomPercent = other.ZoomPercent;
        SpeedPercent = other.SpeedPercent;
    }

    public static DockAppearance Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var settings = (DockAppearance?)new DataContractJsonSerializer(typeof(DockAppearance)).ReadObject(stream)
                ?? throw new InvalidDataException("外观设置为空。");
            // Only the complete previous preset follows the new default. A subsequently
            // saved custom theme with exactly these old values must also round-trip.
            if (settings.PresetVersion == 0 && settings.Tint == Color.FromRgb(0x28, 0x30, 0x34)
                && settings.Transparency == 35 && settings.Blur == 12 && settings.ZoomPercent == 160 && settings.SpeedPercent == 100)
                return new DockAppearance();
            settings.PresetVersion = Math.Max(2, settings.PresetVersion);
            settings.Transparency = Math.Max(0, Math.Min(100, settings.Transparency));
            settings.Blur = Math.Max(0, Math.Min(24, settings.Blur));
            settings.ZoomPercent = Math.Max(100, Math.Min(160, settings.ZoomPercent));
            settings.SpeedPercent = Math.Max(25, Math.Min(300, settings.SpeedPercent));
            return settings;
        }
        catch (FileNotFoundException) { return new DockAppearance(); }
        catch (DirectoryNotFoundException) { return new DockAppearance(); }
    }
}
