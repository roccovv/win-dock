using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PebbleDock;

// Shell extensions can take time to resolve shortcuts. Keep all shell work off the UI thread.
internal sealed class ShellIcons : IDisposable
{
    private readonly BlockingCollection<Action> jobs = new();
    private readonly Dictionary<string, Task<ImageSource?>> cache = new(StringComparer.OrdinalIgnoreCase);

    public ShellIcons()
    {
        var thread = new Thread(() =>
        {
            foreach (var job in jobs.GetConsumingEnumerable()) job();
        }) { IsBackground = true, Name = "Pebble shell icons" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public Task<ImageSource?> GetAsync(string path)
    {
        if (cache.TryGetValue(path, out var existing)) return existing;
        var source = new TaskCompletionSource<ImageSource?>(TaskCreationOptions.RunContinuationsAsynchronously);
        cache[path] = source.Task;
        jobs.Add(() =>
        {
            try { source.SetResult(ReadIcon(path)); }
            catch (Exception) { source.SetResult(null); } // An icon provider may fail independently of the file.
        });
        return source.Task;
    }

    public void Forget(string path) => cache.Remove(path);
    public void Dispose() => jobs.CompleteAdding();

    private static ImageSource? ReadIcon(string path)
    {
        var info = new ShellFileInfo();
        int size = Marshal.SizeOf(info);
        IntPtr icon = IntPtr.Zero;
        IImageList? list = null;
        try
        {
            const uint systemIconIndex = 0x4000;
            if (SHGetFileInfo(path, 0, ref info, size, systemIconIndex) != IntPtr.Zero)
            {
                var iid = typeof(IImageList).GUID;
                const int extraLarge = 2; // 48 px system image list.
                if (SHGetImageList(extraLarge, ref iid, out list) == 0)
                    list.GetIcon(info.IconIndex, 1, out icon);
            }
            if (icon == IntPtr.Zero)
            {
                const uint largeIcon = 0x100;
                SHGetFileInfo(path, 0, ref info, size, largeIcon);
                icon = info.Icon;
            }
            if (icon == IntPtr.Zero) return null;
            var image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally
        {
            if (icon != IntPtr.Zero) DestroyIcon(icon);
            if (list != null) Marshal.ReleaseComObject(list);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    // Only GetIcon is invoked. The preceding entries preserve the native IImageList vtable order.
    [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageList
    {
        void Add(); void ReplaceIcon(); void SetOverlayImage(); void Replace(); void AddMasked();
        void Draw(); void Remove();
        [PreserveSig] int GetIcon(int index, uint flags, out IntPtr icon);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref ShellFileInfo info, int size, uint flags);
    [DllImport("shell32.dll", EntryPoint = "#727")]
    private static extern int SHGetImageList(int id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IImageList list);
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
