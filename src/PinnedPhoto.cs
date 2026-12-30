using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;

namespace CordShelf
{
    // Independent reference window. Closing it never touches the hanging file.
    sealed class PinnedPhoto : Window
    {
        static readonly Dictionary<Guid, PinnedPhoto> open = new Dictionary<Guid, PinnedPhoto>();
        const int MaxEdge = 3000;
        readonly DispatcherTimer resize = new DispatcherTimer(DispatcherPriority.Background)
            { Interval = TimeSpan.FromMilliseconds(180) };
        readonly Image photo = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(2),
                                          Cursor = Cursors.SizeAll };
        readonly string path;
        readonly DateTime stamp;
        readonly Size pixels;
        bool loading, closed;

        PinnedPhoto(string path, DateTime stamp, Size pixels)
        {
            this.path = path;
            this.stamp = stamp;
            this.pixels = pixels;
            resize.Tick += ResizeImage;
            SizeChanged += delegate { ScheduleResize(); };
            DpiChanged += delegate { ScheduleResize(); };
        }

        int TargetEdge(double dpi)
        {
            double fit = Math.Min(1, Math.Min((Width - 4) * dpi / pixels.Width, (Height - 4) * dpi / pixels.Height));
            return Math.Max(1, (int)Math.Ceiling(Math.Min(MaxEdge, Math.Max(pixels.Width, pixels.Height) * fit)));
        }

        void ScheduleResize()
        {
            if (closed || loading) return;
            resize.Stop();
            resize.Start();
        }

        // Coalesce wheel events. Keep the last good frame while decoding and
        // never replace a pin with a different revision of the file.
        async void ResizeImage(object sender, EventArgs e)
        {
            resize.Stop();
            if (closed || loading) return;
            int target = TargetEdge(VisualTreeHelper.GetDpi(this).DpiScaleX);
            var current = (BitmapSource)photo.Source;
            int edge = current == null ? 0 : Math.Max(current.PixelWidth, current.PixelHeight);
            if (target <= edge + 1 && target >= edge * .8) return;
            loading = true;
            var next = await Task.Run(() => Pegged.SafeWriteTime(path) == stamp
                ? Thumbnails.Load(path, target, pixels) : null);
            loading = false;
            if (closed || target != TargetEdge(VisualTreeHelper.GetDpi(this).DpiScaleX))
            {
                ImageLifetime.Retire(next);
                ScheduleResize();
                return;
            }
            if (next == null || Pegged.SafeWriteTime(path) != stamp)
            {
                ImageLifetime.Retire(next);
                return;
            }
            photo.Source = next;
            ImageLifetime.Retire(current, true);
        }

        internal void AdjustOpacity(int delta)
        {
            Opacity = Math.Round(Math.Max(.2, Math.Min(1, Opacity + (delta > 0 ? .08 : -.08))), 2);
        }

        public static void ShowPhoto(Line line, Guid id)
        {
            var item = line.Find(id);
            if (item == null || item.Kind != CardKind.Picture || item.Falling) return;
            PinnedPhoto existing;
            if (open.TryGetValue(id, out existing)) { existing.Activate(); return; }
            string path = item.Path;
            var stamp = Pegged.SafeWriteTime(path);
            var size = Thumbnails.PixelSizeOf(path);
            if (size.Width <= 0 || size.Height <= 0) { line.Prune(); return; }
            var win = new PinnedPhoto(path, stamp, size);
            win.Title = "CordShelf";
            win.ShowInTaskbar = false;
            win.ShowActivated = false;
            win.WindowStyle = WindowStyle.None;
            // WPF owns the layered surface. Set this before EnsureHandle.
            win.AllowsTransparency = true;
            win.ResizeMode = ResizeMode.NoResize;
            win.Topmost = true;
            win.Background = new SolidColorBrush(Color.FromRgb(27,48,66));
            var screen = Screens.UnderPointer();
            if (screen == null) { win.Close(); return; }
            var area = screen.WorkingArea;
            double scale = Screens.ScaleOf(screen);
            double initial = Math.Min(Math.Min(1, MaxEdge / Math.Max(size.Width, size.Height)),
                Math.Min(area.Width * .4 / size.Width, area.Height * .55 / size.Height));
            win.Width = Math.Max(72, size.Width * initial / scale + 4);
            win.Height = Math.Max(48, size.Height * initial / scale + 4);
            var root = new Grid();
            var photo = win.photo;
            photo.Source = item.Thumb;
            if (photo.Source == null) { win.Close(); line.Prune(); return; }
            RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
            root.Children.Add(photo);
            var close = new Button { Visibility = Visibility.Hidden, Content = "×", Width = 26, Height = 26, FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(5), ToolTip = Loc.L("Close pin", "Cerrar", "关闭贴图，保留原图") };
            root.Children.Add(close);
            close.Click += delegate { win.Close(); };
            root.MouseLeave += delegate { close.Visibility = Visibility.Hidden; };
            root.MouseEnter += delegate { close.Visibility = Visibility.Visible; };
            photo.MouseLeftButtonDown += (s,e) => { if (e.LeftButton == MouseButtonState.Pressed) win.DragMove(); };
            win.MouseWheel += (s,e) => {
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                    win.AdjustOpacity(e.Delta);
                else
                {
                    double factor = e.Delta > 0 ? 1.12 : 1 / 1.12;
                    var here = Screens.UnderPointer();
                    if (here == null) return;
                    double dpi = Screens.ScaleOf(here);
                    if (win.Width * factor < 45 || win.Height * factor < 35 ||
                        win.Width * factor > here.WorkingArea.Width / dpi || win.Height * factor > here.WorkingArea.Height / dpi) return;
                    var anchor = e.GetPosition(win);
                    win.Left += anchor.X * (1-factor);
                    win.Top += anchor.Y * (1-factor);
                    win.Width *= factor;
                    win.Height *= factor;
                }
            };
            win.KeyDown += (s,e) => { if (e.Key == Key.Escape) win.Close(); };
            win.Content = root;
            win.Closed += delegate
            {
                win.closed = true;
                win.resize.Stop();
                ImageLifetime.Retire(photo.Source as BitmapSource, true);
                photo.Source = null;
                open.Remove(id);
            };
            open.Add(id, win);
            int w = (int)Math.Ceiling(win.Width * scale), h = (int)Math.Ceiling(win.Height * scale);
            // Position the hidden HWND before the first frame and full decode.
            win.WindowStartupLocation = WindowStartupLocation.Manual;
            var handle = new WindowInteropHelper(win).EnsureHandle();
            Native.SetWindowPos(handle, Native.HWND_TOPMOST,
                area.Right - w - 18, area.Top + (area.Height-h)/2, w, h, Native.SWP_NOACTIVATE);
            win.Show();
            win.ScheduleResize();
        }
    }
}
