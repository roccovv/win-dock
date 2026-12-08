using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace PebbleDock;

internal sealed class DesktopPlacement
{
    private readonly HwndSource source;
    private IntPtr host;
    private const int Style = -16, ExStyle = -20;
    private const int Child = 0x40000000, Popup = unchecked((int)0x80000000);
    private const uint NoSize = 1, NoActivate = 0x10, FrameChanged = 0x20;

    public DesktopPlacement(HwndSource source)
    {
        this.source = source;
        var hwnd = source.Handle;
        SetWindowLong(hwnd, ExStyle, GetWindowLong(hwnd, ExStyle) | 0x80); // WS_EX_TOOLWINDOW
    }

    public void Place(Point screenPosition)
    {
        if (source.IsDisposed || source.CompositionTarget == null) return;
        var hwnd = source.Handle;
        if (host == IntPtr.Zero || GetParent(hwnd) != host)
        {
            host = FindDesktopHost();
            if (host != IntPtr.Zero)
            {
                var style = GetWindowLong(hwnd, Style);
                SetWindowLong(hwnd, Style, (style & ~Popup) | Child);
                SetParent(hwnd, host);
                if (GetParent(hwnd) != host)
                {
                    SetWindowLong(hwnd, Style, style);
                    host = IntPtr.Zero;
                }
            }
        }
        var pixels = source.CompositionTarget.TransformToDevice.Transform(screenPosition);
        var point = new NativePoint { X = (int)Math.Round(pixels.X), Y = (int)Math.Round(pixels.Y) };
        if (host != IntPtr.Zero) ScreenToClient(host, ref point);
        // Top sibling among desktop children, or a bottom-level tool window if Explorer is unavailable.
        SetWindowPos(hwnd, host == IntPtr.Zero ? new IntPtr(1) : IntPtr.Zero, point.X, point.Y, 0, 0,
            NoActivate | NoSize | FrameChanged);
    }

    private static IntPtr FindDesktopHost()
    {
        var shell = GetShellWindow();
        if (shell == IntPtr.Zero) return IntPtr.Zero;
        GetWindowThreadProcessId(shell, out var shellProcess);
        IntPtr found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid != shellProcess) return true;
            var name = new StringBuilder(64);
            GetClassName(hwnd, name, name.Capacity);
            if (name.ToString() != "Progman" && name.ToString() != "WorkerW") return true;
            if (FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero) return true;
            found = hwnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    private delegate bool EnumProc(IntPtr hwnd, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string? title);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr hwnd, IntPtr parent);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hwnd, ref NativePoint point);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
}
