using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CordShelf
{
    // WIC stores pixel buffers outside the managed heap. A large capture can
    // leave a tiny wrapper that the CLR otherwise need not collect for a while.
    // Track only weak references. No timer on an idle line, no working-set trim,
    // and no waits for finalizers in the UI process.
    static class ImageLifetime
    {
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly DispatcherTimer idle = new DispatcherTimer(DispatcherPriority.ApplicationIdle);
        static readonly List<WeakReference> retired = new List<WeakReference>();
        static long nextAllowed;
        static bool pending;
        const int QuietMs = 1400, SpacingMs = 5200;

        static ImageLifetime()
        {
            idle.Tick += delegate
            {
                idle.Stop();
                if (Gestures.IsDragging || Gestures.MenuOpen) { Arm(); return; }
                bool alive = retired.Exists(r => r.IsAlive);
                retired.Clear();
                pending = false;
                if (!alive) return; // A natural GC already reclaimed the images.
                nextAllowed = clock.ElapsedMilliseconds + SpacingMs;
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, false);
            };
        }

        static void Arm()
        {
            idle.Stop();
            idle.Interval = TimeSpan.FromMilliseconds(Math.Max(QuietMs, nextAllowed - clock.ElapsedMilliseconds));
            idle.Start();
        }

        public static void Retire(BitmapSource bitmap, bool removed = false)
        {
            if (bitmap == null) return;
            if (!removed && (long)bitmap.PixelWidth * bitmap.PixelHeight < 262144 && !pending) return;
            if (retired.Count == 16) retired.RemoveAt(0);
            retired.Add(new WeakReference(bitmap));
            pending = true;
            Arm();
        }

        public static void Defer()
        {
            if (pending) Arm();
        }
    }
}
