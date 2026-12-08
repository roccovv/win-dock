using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace PebbleDock;

internal sealed class StartupShortcut
{
    private readonly string directory;
    private readonly string executable;

    public StartupShortcut() : this(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.DoNotVerify),
        typeof(App).Assembly.Location)
    {
    }

    internal StartupShortcut(string directory, string executable)
    {
        this.directory = directory;
        this.executable = executable;
    }

    private string ShortcutPath => string.IsNullOrEmpty(directory)
        ? throw new IOException("找不到当前用户的启动文件夹。")
        : Path.Combine(directory, "Pebble Dock.lnk");

    public bool IsEnabled()
    {
        try { return (File.GetAttributes(ShortcutPath) & FileAttributes.Directory) == 0; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    public void SetEnabled(bool enabled)
    {
        string path = ShortcutPath;
        if (!enabled)
        {
            try { File.Delete(path); }
            catch (DirectoryNotFoundException) { }
            return;
        }

        if (!File.Exists(executable)) throw new FileNotFoundException("找不到 Pebble Dock 程序文件。", executable);
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            SaveLink(temporary);
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private void SaveLink(string path)
    {
        var link = (IShellLink)new ShellLink();
        try
        {
            link.SetPath(executable);
            link.SetWorkingDirectory(Path.GetDirectoryName(executable)!);
            ((IPersistFile)link).Save(path, false);
        }
        finally { Marshal.ReleaseComObject(link); }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    // The unused entries retain the order of the native IShellLinkW methods.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath();
        void GetIDList();
        void SetIDList();
        void GetDescription();
        void SetDescription();
        void GetWorkingDirectory();
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments();
        void SetArguments();
        void GetHotkey();
        void SetHotkey();
        void GetShowCmd();
        void SetShowCmd();
        void GetIconLocation();
        void SetIconLocation();
        void SetRelativePath();
        void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
