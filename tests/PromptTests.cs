#if TEST_CORDSHELF
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace CordShelf
{
    static class PromptTests
    {
        delegate bool Callback(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, Callback callback, IntPtr data);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        public static void CancelBatch(Line line, LineWindow panel, Guid? cross = null)
        {
            int count = line.HangingPictures().Length;
            var owner = new WindowInteropHelper(panel).Handle;
            bool found = false, owned = false, topmost = false, no = false;
            using (var timer = new Forms.Timer { Interval = 80 })
            {
                var deadline = DateTime.UtcNow.AddSeconds(8);
                timer.Tick += delegate
                {
                    if (DateTime.UtcNow >= deadline) { Console.Error.WriteLine("Timed out waiting for test dialog"); Environment.Exit(2); }
                    // Only inspect dialogs on this isolated test thread.
                    EnumThreadWindows(GetCurrentThreadId(), delegate(IntPtr h, IntPtr unused)
                    {
                        var name = new StringBuilder(64);
                        Native.GetClassName(h, name, name.Capacity);
                        if (name.ToString() != "#32770" || !IsWindowVisible(h)) return true;
                        found = Gestures.MenuOpen;
                        owned = GetWindow(h, 4) == owner && !IsWindowEnabled(owner);
                        topmost = (Native.GetWindowLong(h, Native.GWL_EXSTYLE) & 8) != 0;
                        no = (SendMessage(h, 0x400, IntPtr.Zero, IntPtr.Zero).ToInt64() & 65535) == 7;
                        PostMessage(h, 0x111, new IntPtr(7), IntPtr.Zero); // WM_COMMAND / IDNO
                        return false;
                    }, IntPtr.Zero);
                };
                timer.Start();
                if (cross.HasValue) line.Cross(cross.Value);
                else line.RecycleVisible();
            }
            if (!found || !owned || !topmost || !no || !IsWindowEnabled(owner) ||
                count == 0 || count != line.HangingPictures().Length || Gestures.MenuOpen)
                throw new Exception("Recycle dialog: visible=" + found + " owner=" + owned +
                    " topmost=" + topmost + " defaultNo=" + no);
            Console.WriteLine("PASS owned topmost recycle prompt, No by default, all pictures retained. Line visible=" + panel.IsVisible);
        }
    }
}
#endif
