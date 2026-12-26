using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;

namespace ClipCord
{
    // Independent reference window. Closing it never touches the hanging file.
    sealed class PinnedPhoto : Window
    {
        static readonly Dictionary<Guid, PinnedPhoto> open = new Dictionary<Guid, PinnedPhoto>();

        public static void ShowPhoto(Line line, Guid id)
        {
            var item = line.Find(id);
            if (item == null || item.IsNote || item.Falling) return;
            PinnedPhoto existing;
            if (open.TryGetValue(id, out existing)) { existing.Activate(); return; }
            var full = Thumbnails.Load(item.Path, 3000);
            if (full == null) { line.Prune(); return; }
            var win = new PinnedPhoto();
            win.Title = "ClipCord";
            win.ShowInTaskbar = false;
            win.ShowActivated = false;
            win.WindowStyle = WindowStyle.None;
            win.ResizeMode = ResizeMode.NoResize;
            win.Topmost = true;
            win.Background = new SolidColorBrush(Color.FromRgb(27,48,66));
            var screen = Screens.UnderPointer();
            var area = screen.WorkingArea;
            double scale = Screens.ScaleOf(screen);
            double initial = Math.Min(1, Math.Min(area.Width * 0.40 / full.PixelWidth, area.Height * 0.55 / full.PixelHeight));
            win.Width = Math.Max(72, full.PixelWidth * initial / scale + 4);
            win.Height = Math.Max(48, full.PixelHeight * initial / scale + 4);
            var root = new Grid();
            var photo = new Image { Source = full, Stretch = Stretch.Uniform, Margin = new Thickness(2),
                                    Cursor = Cursors.SizeAll };
            RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
            root.Children.Add(photo);
            var close = new Button { Content = "×", Width = 26, Height = 26, FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(5), ToolTip = Loc.L("Close pin", "Cerrar", "关闭贴图，保留原图") };
            root.Children.Add(close);
            close.Click += delegate { win.Close(); };
            root.MouseLeave += delegate { close.Visibility = Visibility.Hidden; };
            root.MouseEnter += delegate { close.Visibility = Visibility.Visible; };
            photo.MouseLeftButtonDown += (s,e) => { if (e.LeftButton == MouseButtonState.Pressed) win.DragMove(); };
            win.MouseWheel += (s,e) => {
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                    win.Opacity = Math.Max(.2, Math.Min(1, win.Opacity + (e.Delta > 0 ? .08 : -.08)));
                else
                {
                    double factor = e.Delta > 0 ? 1.12 : 1 / 1.12;
                    var here = Screens.UnderPointer();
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
                ImageLifetime.Retire(photo.Source as System.Windows.Media.Imaging.BitmapSource, true);
                photo.Source = null;
                open.Remove(id);
            };
            open.Add(id, win);
            win.Show();
            int w = (int)Math.Ceiling(win.Width * scale), h = (int)Math.Ceiling(win.Height * scale);
            Native.SetWindowPos(new WindowInteropHelper(win).Handle, Native.HWND_TOPMOST,
                area.Right - w - 18, area.Top + (area.Height-h)/2, w, h, Native.SWP_NOACTIVATE);
        }
    }
}
