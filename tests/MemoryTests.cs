#if TEST_CORDSHELF
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using G = System.Drawing;

namespace CordShelf
{
    static class MemoryTests
    {
        static void Check(bool ok, string text) { if (!ok) throw new Exception(text); }

        static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        static void Write(string path, G.Color colour, int width)
        {
            using (var bitmap = new G.Bitmap(width, 1080))
            {
                using (var g = G.Graphics.FromImage(bitmap)) g.Clear(colour);
                bitmap.Save(path, G.Imaging.ImageFormat.Png);
            }
        }

        // Allow the stack frame to disappear before looking for live objects.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void HangAndRemove(Line line, LineWindow panel, string path, List<WeakReference> refs)
        {
            var id = line.Hang(path, true);
            var item = line.Find(id);
            var cards = (Dictionary<Guid, CardView>)typeof(LineWindow)
                .GetField("cards", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(panel);
            Check(item != null && cards.ContainsKey(id), "Test card missing");
            refs.Add(new WeakReference(item));
            refs.Add(new WeakReference(item.Thumb));
            refs.Add(new WeakReference(cards[id]));
            var full = Thumbnails.Load(path, 0);
            Check(full != null, "Missing decoded bitmap");
            refs.Add(new WeakReference(full));
            ImageLifetime.Retire(full);
            line.Drop(id, true);
        }

        static Thumbnails.Sample CheckSample(string path)
        {
            Write(path, G.Color.CadetBlue, 1920);
            var sample = Thumbnails.Sample.Read(Thumbnails.Load(path, 0));
            Check(sample != null && sample.Matches(Thumbnails.Sample.Read(path)), "Failed to identify a delayed copy");
            Write(path, G.Color.CadetBlue, 1919);
            Check(!sample.Matches(Thumbnails.Sample.Read(path)), "Different sizes matched");
            Write(path, G.Color.MediumOrchid, 1920);
            Check(!sample.Matches(Thumbnails.Sample.Read(path)), "Different colours matched");
            return sample;
        }

        public static void Run()
        {
            Directory.CreateDirectory(Line.InboxFolder);
            Settings.Set("soundOff", true);
            var line = new Line();
            var panel = new LineWindow(line);
            panel.Place(new G.Rectangle(-20000, -20000, 1920, 315));
            line.Changed += panel.Sync;
            string path = Path.Combine(Line.InboxFolder, "lifetime.png");
            var refs = new List<WeakReference>();
            try
            {
                var sample = CheckSample(path);
                for (int i = 0; i < 4; ++i) HangAndRemove(line, panel, path, refs);
                // No manual GC or process trimming in this test. Keep the line,
                // sample and window alive through the application's idle cleanup.
                var deadline = DateTime.UtcNow.AddSeconds(9);
                do { Pump(150); }
                while ((line.Items.Count != 0 || refs.Any(r => r.IsAlive)) && DateTime.UtcNow < deadline);
                Check(line.Items.Count == 0 && File.Exists(path), "Taking a card off the line touched its file");
                Check(!refs.Any(r => r.IsAlive), "Idle cleanup retained a removed card or image");
                GC.KeepAlive(sample);
                Console.WriteLine("PASS idle release of 4 originals, thumbnails, cards and items. Delayed image matching.");
            }
            finally
            {
                line.Changed -= panel.Sync;
                panel.Close();
                File.Delete(path);
            }
        }
    }
}
#endif
