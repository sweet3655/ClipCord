using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace CordShelf
{
    static class PreviewTests
    {
        [STAThread]
        static int Main()
        {
            try
            {
                Screens.Init();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                MemoryTests.Run(); RouteTests.Run(); HoverPreviewTests.Run();
                RunWindowTests();
                RunPinTests();
                FileCardTests.Run();
                RecoveryTests.Run();
                ReviewTests.Run();
                Console.WriteLine("All preview tests passed.");
                app.Shutdown();
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
#if TEST_CORDSHELF
            finally
            {
                var path = Path.GetFullPath(Settings.Dir);
                Guid token;
                if (Path.GetDirectoryName(path).Equals(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(path).StartsWith("CordShelf-test-") &&
                    Guid.TryParseExact(Path.GetFileName(path).Substring("CordShelf-test-".Length), "N", out token) && Directory.Exists(path))
                {
                    try { Directory.Delete(path, true); }
                    catch (IOException ex) { Console.Error.WriteLine(ex.Message); }
                }
            }
#endif
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        internal static void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        static void Until(Func<bool> condition)
        {
            var until = DateTime.UtcNow.AddSeconds(4);
            while (!condition() && DateTime.UtcNow < until) Pump(20);
            Check(condition(), "Preview did not finish loading within four seconds.");
        }

        static Image FindImage(DependencyObject node)
        {
            var image = node as Image;
            if (image != null) return image;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var found = FindImage(VisualTreeHelper.GetChild(node, i));
                if (found != null) return found;
            }
            return null;
        }

        static ImagePreviewWindow VisiblePreview()
        {
            return Forms.Application.OpenForms.OfType<ImagePreviewWindow>().FirstOrDefault(w => w.Visible);
        }

        static int RenderAlpha(Window window)
        {
            var bitmap = new RenderTargetBitmap(40,40,96,96,PixelFormats.Pbgra32);
            bitmap.Render(window);
            var sample = new byte[4];
            bitmap.CopyPixels(new Int32Rect(25,25,1,1),sample,4,0);
            return sample[3];
        }

        static void RunPinTests()
        {
            var path = Path.Combine(Path.GetTempPath(), "cordshelf-pin-" + Guid.NewGuid() + ".png");
            using (var bitmap = new System.Drawing.Bitmap(3200, 1800))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                    graphics.Clear(System.Drawing.Color.Teal);
                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            var line = new Line();
            var item = new Pegged(path, Thumbnails.Load(path, 220));
            line.Items.Add(item);
            var card = new CardView(item, line, 500);
            line.HoverId = item.Id;
            card.Step(.016, 500, 1000);
            Check(card.ActionsWidth > 0, "First hover did not create the Copy and Open buttons.");
            line.CopiedId = item.Id;
            card.Step(.016, 500, 1000);
            PinnedPhoto.ShowPhoto(line, item.Id);
            var pin = Application.Current.Windows.OfType<PinnedPhoto>().Single();
            pin.Left = -15000;
            try
            {
                Pump(60);
                Check(((Grid)pin.Content).Children.OfType<Button>().Single().Visibility == Visibility.Hidden, "Pin close starts visible");
                var handle = new System.Windows.Interop.WindowInteropHelper(pin).Handle;
                for (int i=0; i<12; i++) pin.AdjustOpacity(-120);
                Pump(80);
                int alpha = RenderAlpha(pin);
                Check((Native.GetWindowLong(handle,Native.GWL_EXSTYLE) & Native.WS_EX_LAYERED) != 0 &&
                    pin.Opacity == .2 && Math.Abs(alpha-51)<=1, "Pin not layered or wrong rendered alpha "+alpha);
                for (int i=0; i<12; i++) pin.AdjustOpacity(120);
                Pump(80);
                Check(pin.Opacity == 1 && RenderAlpha(pin)==255,"Restoring opaque pin failed");
                Console.WriteLine("PASS initial close hidden, layered pin, rendered alpha "+alpha+" through 255.");
                var image = FindImage((DependencyObject)pin.Content);
                Func<int> width = () => ((BitmapSource)image.Source).PixelWidth;
                double dpi = VisualTreeHelper.GetDpi(pin).DpiScaleX;
                Until(() => Math.Abs(width() - Math.Min(3000, Math.Ceiling(Math.Min((pin.Width-4)*dpi,(pin.Height-4)*dpi*16/9)))) <= 2);
                int initial = width();
                Check(initial <= (pin.Width - 4) * dpi + 2 && initial <= 3000,
                    "Pin decoded pixels beyond the initial viewport.");
                pin.Width = 400 / dpi + 4;
                pin.Height = 225 / dpi + 4;
                Until(() => Math.Abs(width() - 400) <= 1);
                for (int i = 1; i <= 4; i++)
                {
                    pin.Width = (400 + i * 200) / dpi + 4;
                    pin.Height = (225 + i * 112.5) / dpi + 4;
                }
                Until(() => Math.Abs(width() - 1200) <= 1);
                Check(Thumbnails.Load(path, 0).PixelWidth == 3200, "Pin zoom modified the original.");
                var last = image.Source;
                File.Delete(path);
                pin.Width *= 1.25;
                pin.Height *= 1.25;
                Pump(500);
                Check(ReferenceEquals(last, image.Source), "Deleted file blanked the independent pin.");
                pin.Width *= .5;
                pin.Close();
                Pump(250);
                Check(image.Source == null, "Closed pin retained or reloaded its image.");
                Console.WriteLine("PASS pin display size, shrink, rapid zoom, unlocked original and pending resize on close.");
            }
            finally
            {
                if (pin.IsVisible) pin.Close();
                File.Delete(path);
            }
        }

        static void RunWindowTests()
        {
            string path = Path.Combine(Path.GetTempPath(), "pegline-preview-" + Guid.NewGuid() + ".png");
            using (var bitmap = new System.Drawing.Bitmap(1800, 1200))
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            {
                graphics.Clear(System.Drawing.Color.DarkSeaGreen);
                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            var owner = new Window { ShowActivated = false, Title = "CordShelf preview verification", Width = 240, Height = 100,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = false };
            var preview = new HoverPreview(owner);
            try
            {
                owner.Show();
                Pump(30);
                var foreground = Native.GetForegroundWindow();
                var screen = Forms.Screen.PrimaryScreen;
                var area = screen.WorkingArea;
                var anchor = new Rect(area.Left + area.Width / 2 - 80, area.Top + 50, 160, 100);
                var item = new Pegged(path, Thumbnails.Load(path, 480));
                var start = DateTime.UtcNow;
                preview.Update(item, anchor, screen, start);
                Pump(80);
                Check(VisiblePreview() == null, "A quick pass over a photo must not open a preview.");
                preview.Update(item, anchor, screen, start.AddSeconds(1));
                Until(() => VisiblePreview() != null);
                var window = VisiblePreview();
                Check(Native.GetForegroundWindow() == foreground, "Opening preview stole keyboard focus.");
                var bounds = window.Bounds;
                Check(area.Contains(bounds), "Preview escaped its monitor working area.");
                Check(bounds.Top >= anchor.Bottom, "Preview covers its hovered photo.");
                var source = window.Picture;
                Check(source != null && source.Width > item.Thumb.PixelWidth,
                    "Preview must decode the original, not enlarge the 480-pixel thumbnail.");
                Check(source.Width <= window.ClientSize.Width && source.Height <= window.ClientSize.Height,
                    "Preview clipped the decoded pixels.");
                int style = Native.GetWindowLong(window.Handle, Native.GWL_EXSTYLE);
                Check((style & Native.WS_EX_NOACTIVATE) != 0 && (style & Native.WS_EX_TRANSPARENT) != 0
                    && (style & Native.WS_EX_LAYERED) != 0,
                    "Preview must be non-activating and allow clicks to pass through.");
                using (var rendered = new System.Drawing.Bitmap(bounds.Width, bounds.Height))
                {
                    window.DrawToBitmap(rendered, window.ClientRectangle);
                    Check(rendered.GetPixel(bounds.Width / 2, bounds.Height / 2).ToArgb()
                        == System.Drawing.Color.DarkSeaGreen.ToArgb(), "Incorrect preview colour or blank window.");
                }
                using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                Console.WriteLine("PASS: real preview loads original, fits screen, preserves focus, passes clicks and releases file.");

                preview.Hide();
                Check(VisiblePreview() == null, "Leaving photo must hide preview immediately.");
                Check(window.IsDisposed && !window.IsHandleCreated && window.Picture == null,
                    "Hidden preview must dispose its window and release the image.");
                bool disposed = false;
                try { source.GetPixel(0, 0); } catch (ArgumentException) { disposed = true; }
                Check(disposed, "Decoded pixels must be released without waiting for a GC.");
                preview.Update(item, anchor, screen, start.AddSeconds(2));
                preview.Update(item, anchor, screen, start.AddSeconds(3));
                preview.Hide();
                Pump(150);
                Check(VisiblePreview() == null, "An async load completed after leaving and reopened preview.");
                Console.WriteLine("PASS: leave cancels pending decode and releases displayed image.");

                var target = new Border();
                Gestures.Attach(target, new CardView(item, null, 0), null);
                Gestures.Interacting += preview.Hide;
                try
                {
                    foreach (var button in new[] { MouseButton.Left, MouseButton.Right })
                    {
                        preview.Update(item, anchor, screen, start.AddSeconds(4));
                        preview.Update(item, anchor, screen, start.AddSeconds(5));
                        Until(() => VisiblePreview() != null);
                        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button)
                            { RoutedEvent = Mouse.PreviewMouseDownEvent });
                        Check(VisiblePreview() == null, "Mouse down must hide preview before click or context menu handling.");
                    }
                }
                finally { Gestures.Interacting -= preview.Hide; }
                Console.WriteLine("PASS: left and right mouse down dismiss preview synchronously.");

                File.WriteAllText(path, "not an image");
                preview.Update(item, anchor, screen, start.AddSeconds(6));
                preview.Update(item, anchor, screen, start.AddSeconds(7));
                Pump(200);
                Check(VisiblePreview() == null, "Unreadable image must not open a stale preview.");
                preview.Close();
                Pump(50);
                Check(VisiblePreview() == null, "Closing preview must cancel all work.");
                Console.WriteLine("PASS: invalid image and shutdown leave no preview.");
            }
            finally
            {
                preview.Close();
                owner.Close();
                File.Delete(path);
            }
        }
    }
}
