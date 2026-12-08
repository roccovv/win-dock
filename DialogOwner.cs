using System;
using System.Windows;
using System.Windows.Interop;

namespace PebbleDock;

internal sealed class DialogOwner : System.Windows.Forms.IWin32Window
{
    public DialogOwner(Window window) => Handle = new WindowInteropHelper(window).Handle;
    public IntPtr Handle { get; }
}
