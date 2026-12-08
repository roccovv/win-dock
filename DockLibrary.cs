using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;

namespace PebbleDock;

internal sealed class DockLibrary
{
    private readonly string settingsPath;
    private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

    public DockLibrary(string settingsPath) => this.settingsPath = settingsPath;

    public static string UserSettings => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PebbleDock", "pins.json");

    private static IEnumerable<KeyValuePair<string, string>> StarterApps()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        yield return new KeyValuePair<string, string>(Path.Combine(windows, "explorer.exe"), "文件资源管理器");
        var edge = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
            .Select(folder => Path.Combine(Environment.GetFolderPath(folder), @"Microsoft\Edge\Application\msedge.exe"))
            .FirstOrDefault(File.Exists);
        if (edge != null) yield return new KeyValuePair<string, string>(edge, "Microsoft Edge");
        yield return new KeyValuePair<string, string>(Path.Combine(system, "notepad.exe"), "记事本");
        yield return new KeyValuePair<string, string>(Path.Combine(system, "calc.exe"), "计算器");
    }

    private static readonly Dictionary<string, string> StarterNames = StarterApps()
        .ToDictionary(app => app.Key, app => app.Value, PathComparer);

    public static List<string> Defaults() => StarterApps().Select(app => app.Key).Where(File.Exists).ToList();

    public static string DisplayName(string path)
    {
        if (StarterNames.TryGetValue(path, out var name)) return name;
        var leaf = Path.GetFileName(path);
        if (string.IsNullOrEmpty(leaf)) return path;
        switch (Path.GetExtension(leaf).ToLowerInvariant())
        {
            case ".exe":
            case ".lnk":
            case ".url":
                return Directory.Exists(path) ? leaf : Path.GetFileNameWithoutExtension(leaf);
            default:
                return leaf;
        }
    }

    public List<string> Load()
    {
        try
        {
            using var stream = File.OpenRead(settingsPath);
            var paths = new DataContractJsonSerializer(typeof(string[])).ReadObject(stream) as string[];
            if (paths == null) throw new InvalidDataException("固定列表为空或格式错误。");
            return paths.Select(Normalize).OfType<string>().Distinct(PathComparer).ToList();
        }
        catch (FileNotFoundException) { return Defaults(); }
        catch (DirectoryNotFoundException) { return Defaults(); }
    }

    public void Save(IReadOnlyList<string> paths)
        => SaveJson(settingsPath, paths.ToArray());

    internal static void SaveJson<T>(string settingsPath, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        var temp = settingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
                stream.Flush(true);
            }
            if (File.Exists(settingsPath))
                File.Replace(temp, settingsPath, settingsPath + ".bak");
            else
                File.Move(temp, settingsPath);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public static List<string> Insert(IReadOnlyList<string> current, IEnumerable<string> paths, int index)
    {
        var seen = new HashSet<string>(current, PathComparer);
        var added = paths.Select(Normalize).OfType<string>()
            .Where(path => seen.Add(path) && (File.Exists(path) || Directory.Exists(path)));
        var result = current.ToList();
        result.InsertRange(Math.Max(0, Math.Min(index, result.Count)), added);
        return result;
    }

    // The insertion slot is measured before removing the dragged entry.
    public static List<string> Move(IReadOnlyList<string> current, int from, int slot)
    {
        var result = current.ToList();
        if (from < 0 || from >= result.Count) return result;
        slot = Math.Max(0, Math.Min(slot, result.Count));
        var path = result[from];
        result.RemoveAt(from);
        result.Insert(slot > from ? slot - 1 : slot, path);
        return result;
    }

    private static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            if (!Path.IsPathRooted(path)) return null;
            var full = Path.GetFullPath(path);
            var root = Path.GetPathRoot(full);
            return PathComparer.Equals(root, full) ? full : full.TrimEnd(Path.DirectorySeparatorChar);
        }
        catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is IOException)
        {
            return null;
        }
    }
}
