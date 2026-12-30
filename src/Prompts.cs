using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CordShelf
{
    // Clicking the line intentionally does not activate it. Give the prompt
    // its own foreground request, without activating the transparent strip.
    static class Prompts
    {
        const uint MB_TOPMOST = 0x40000;
        const uint MB_SETFOREGROUND = 0x10000;
        const uint MB_DEFBUTTON2 = 0x100;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int MessageBoxW(IntPtr owner, string text, string title, uint style);

        internal static MessageBoxResult Show(Window owner, string text, string title,
            MessageBoxButton buttons, MessageBoxImage icon, MessageBoxResult defaultButton = MessageBoxResult.None)
        {
            if (owner == null || owner.Dispatcher.HasShutdownStarted) return MessageBoxResult.None;
            var handle = new WindowInteropHelper(owner).Handle;
            if (handle == IntPtr.Zero) return MessageBoxResult.None;

            // The WPF buttons, icons and results here have the Win32 values.
            uint style = (uint)buttons | (uint)icon | MB_TOPMOST | MB_SETFOREGROUND;
            if (buttons == MessageBoxButton.YesNo && defaultButton == MessageBoxResult.No)
                style |= MB_DEFBUTTON2;
            bool previous = Gestures.MenuOpen;
            Gestures.MenuOpen = true;
            try
            {
                Gestures.NotifyInteracting();
                return (MessageBoxResult)MessageBoxW(handle, text, title, style);
            }
            finally { Gestures.MenuOpen = previous; }
        }
    }
}
