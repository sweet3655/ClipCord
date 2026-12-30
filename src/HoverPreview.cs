using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Imaging = System.Drawing.Imaging;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CordShelf
{
    /// The pointer must rest on the same photo before its original is decoded.
    /// A generation also prevents an old decode from reopening a hidden view.
    sealed class PreviewHoverState
    {
        Guid id;
        object revision;
        DateTime stamp, since;
        bool requested;
        public int Version { get; private set; }

        public bool Observe(Guid next, object thumb, DateTime writeTime, DateTime now)
        {
            if (next == Guid.Empty) { Reset(); return false; }
            if (id != next)
            {
                id = next;
                since = now;
                revision = thumb;
                stamp = writeTime;
                requested = false;
                Version++;
            }
            else if (!ReferenceEquals(revision, thumb) || stamp != writeTime)
            {
                revision = thumb;
                stamp = writeTime;
                requested = false;
                Version++;
            }
            if (requested || (now - since).TotalMilliseconds < 350) return false;
            requested = true;
            return true;
        }

        public bool IsCurrent(int version)
        {
            return id != Guid.Empty && requested && Version == version;
        }

        public void Reset()
        {
            if (id != Guid.Empty) Version++;
            id = Guid.Empty;
            revision = null;
            requested = false;
        }
    }

    static class PreviewLayout
    {
        public const double Inset = 6;

        static bool Positive(double value)
        {
            return value > 0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        public static bool Valid(Rect rect)
        {
            return !rect.IsEmpty && Positive(rect.Width) && Positive(rect.Height)
                && !double.IsNaN(rect.X) && !double.IsInfinity(rect.X)
                && !double.IsNaN(rect.Y) && !double.IsInfinity(rect.Y);
        }

        /// All arguments and the result are in device pixels; scale converts
        /// the visual margins and caps from WPF units to this monitor's pixels.
        public static Drawing.Rectangle Bounds(Size sourcePixels, Rect anchor, Rect workingArea, double scale)
        {
            if (!Positive(sourcePixels.Width) || !Positive(sourcePixels.Height)
                || !Valid(anchor) || !Valid(workingArea) || !Positive(scale)) return Drawing.Rectangle.Empty;

            double margin = 12 * scale, inset = Inset * scale, gap = 12 * scale;
            double left = Math.Ceiling(workingArea.Left + margin), right = Math.Floor(workingArea.Right - margin);
            double top = Math.Ceiling(workingArea.Top + margin), bottom = Math.Floor(workingArea.Bottom - margin);
            double below = Math.Max(top, Math.Ceiling(anchor.Bottom + gap));
            double above = Math.Min(bottom, Math.Floor(anchor.Top - gap));
            bool placeBelow = bottom - below > 2 * inset + 1;
            double availableHeight = placeBelow ? bottom - below : above - top;
            double maxWidth = Math.Min(900 * scale, right - left);
            double maxHeight = Math.Min(650 * scale, availableHeight);
            if (maxWidth <= 2 * inset + 1 || maxHeight <= 2 * inset + 1) return Drawing.Rectangle.Empty;

            double fit = Math.Min(1, Math.Min((maxWidth - 2 * inset) / sourcePixels.Width,
                                            (maxHeight - 2 * inset) / sourcePixels.Height));
            int width = (int)Math.Min(Math.Floor(maxWidth), Math.Ceiling(sourcePixels.Width * fit + 2 * inset));
            int height = (int)Math.Min(Math.Floor(maxHeight), Math.Ceiling(sourcePixels.Height * fit + 2 * inset));
            int x = (int)Math.Round(Math.Max(left, Math.Min(right - width, anchor.X + anchor.Width / 2 - width / 2.0)));
            int y = (int)(placeBelow ? below : above - height);
            return new Drawing.Rectangle(x, y, width, height);
        }
    }

    /// The original is decoded off the UI thread and held only while visible.
    sealed class HoverPreview
    {
        readonly Window owner;
        readonly PreviewHoverState state = new PreviewHoverState();

        ImagePreviewWindow window;
        Pegged current;
        Rect anchor, workingArea;
        double scale;
        string screenName;
        Drawing.Bitmap displayed;
        Size sourcePixels;
        bool closed;

        public HoverPreview(Window owner)
        {
            if (owner == null) throw new ArgumentNullException("owner");
            this.owner = owner;
            owner.Closed += OwnerClosed;
            owner.IsVisibleChanged += OwnerVisibilityChanged;
        }

        public void Update(Pegged item, Rect? card, Forms.Screen screen, DateTime now)
        {
            if (closed) return;
            if (!owner.IsVisible || item == null || item.Kind != CardKind.Picture || item.Thumb == null || item.Falling || item.Flying
                || !card.HasValue || !PreviewLayout.Valid(card.Value) || screen == null)
            {
                Hide();
                return;
            }
            var area = Screens.ToRect(screen.WorkingArea);
            double nextScale = Screens.ScaleOf(screen);
            if (screenName != screen.DeviceName || workingArea != area || Math.Abs(scale - nextScale) > 0.001) Hide();
            screenName = screen.DeviceName;
            workingArea = area;
            scale = nextScale;
            bool reposition = anchor != card.Value;
            anchor = card.Value;
            current = item;

            int previous = state.Version;
            bool load = state.Observe(item.Id, item.Thumb, item.LastWrite, now);
            if (state.Version != previous) ClearWindow();
            if (displayed != null && reposition) ShowImage(displayed, sourcePixels);
            if (load) Load(item, state.Version);
        }

        void Load(Pegged item, int version)
        {
            string path = item.Path;
            var revision = item.Thumb;
            DateTime stamp = item.LastWrite;
            var requestedAnchor = anchor;
            var requestedArea = workingArea;
            double requestedScale = scale;
            var dispatcher = owner.Dispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Drawing.Bitmap bitmap = null;
                Size pixels = Size.Empty;
                try
                {
                    pixels = Thumbnails.PixelSizeOf(path);
                    var bounds = PreviewLayout.Bounds(pixels, requestedAnchor, requestedArea, requestedScale);
                    if (!bounds.IsEmpty)
                    {
                        int decode = (int)Math.Ceiling(Math.Max(bounds.Width, bounds.Height) - 2 * PreviewLayout.Inset * requestedScale);
                        bitmap = DecodePreview(path, Math.Max(1, decode), pixels);
                    }
                }
                catch (Exception) { }
                if (bitmap == null) return;
                if (!File.Exists(path)) { bitmap.Dispose(); return; }
                if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) { bitmap.Dispose(); return; }
                try
                {
                    dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (closed || !owner.IsVisible || !state.IsCurrent(version) || current != item
                            || item.Falling || item.Flying || !ReferenceEquals(item.Thumb, revision)
                            || item.LastWrite != stamp)
                        {
                            bitmap.Dispose();
                            return;
                        }
                        displayed = bitmap;
                        sourcePixels = pixels;
                        ShowImage(bitmap, pixels);
                    }));
                }
                catch (InvalidOperationException) { bitmap.Dispose(); }
            });
        }

        // WIC scales while the source stream is open. Copy directly into a
        // disposable premultiplied surface so changing cards releases the
        // previous picture even when the next one is a different shape.
        static Drawing.Bitmap DecodePreview(string path, int edge, Size pixels)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var source = Thumbnails.Decode(file, edge, pixels, BitmapCacheOption.None);
                var converted = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
                int w = converted.PixelWidth, h = converted.PixelHeight;
                var format = Imaging.PixelFormat.Format32bppPArgb;
                var result = new Drawing.Bitmap(w, h, format);
                try
                {
                    var bits = result.LockBits(new Drawing.Rectangle(0, 0, w, h), Imaging.ImageLockMode.WriteOnly, format);
                    try { converted.CopyPixels(Int32Rect.Empty, bits.Scan0, checked(bits.Stride * h), bits.Stride); }
                    finally { result.UnlockBits(bits); }
                    return result;
                }
                catch { result.Dispose(); throw; }
            }
        }

        void ShowImage(Drawing.Bitmap bitmap, Size pixels)
        {
            var bounds = PreviewLayout.Bounds(pixels, anchor, workingArea, scale);
            if (bounds.IsEmpty) { ClearWindow(); return; }
            if (window == null) window = new ImagePreviewWindow(owner);
            window.ShowImage(bitmap, bounds, scale);
        }

        void ClearWindow()
        {
            if (window != null) { window.Dispose(); window = null; }
            if (displayed != null) { displayed.Dispose(); displayed = null; }
            sourcePixels = Size.Empty;
        }

        public void Hide()
        {
            state.Reset();
            current = null;
            ClearWindow();
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            Hide();
            owner.Closed -= OwnerClosed;
            owner.IsVisibleChanged -= OwnerVisibilityChanged;
        }

        void OwnerClosed(object sender, EventArgs e) { Close(); }
        void OwnerVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!owner.IsVisible) Hide();
        }
    }

    // A small non-activating layered window. Windows handles hit testing
    // through the whole surface, including over other applications.
    sealed class ImagePreviewWindow : Forms.Form
    {
        readonly IntPtr ownerHandle;
        Drawing.Size roundedSize;
        int diameter;
        internal Drawing.Bitmap Picture { get; private set; }

        public ImagePreviewWindow(Window owner)
        {
            ownerHandle = new WindowInteropHelper(owner).Handle;
            FormBorderStyle = Forms.FormBorderStyle.None;
            StartPosition = Forms.FormStartPosition.Manual;
            AutoScaleMode = Forms.AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Drawing.Color.FromArgb(248, 248, 248);
            Text = "CordShelf preview";
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override Forms.CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Parent = ownerHandle;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public void ShowImage(Drawing.Bitmap bitmap, Drawing.Rectangle bounds, double scale)
        {
            Picture = bitmap;
            if (Bounds != bounds) Bounds = bounds;
            int d = Math.Min(Math.Min(bounds.Width, bounds.Height), (int)Math.Round(2 * Frame.Radius * scale));
            if (d < 1) return;
            if (roundedSize != bounds.Size || diameter != d)
            {
                using (var path = new Drawing.Drawing2D.GraphicsPath())
                {
                    int x = bounds.Width - d, y = bounds.Height - d;
                    path.AddArc(0, 0, d, d, 180, 90);
                    path.AddArc(x, 0, d, d, 270, 90);
                    path.AddArc(x, y, d, d, 0, 90);
                    path.AddArc(0, y, d, d, 90, 90);
                    path.CloseFigure();
                    var region = new Drawing.Region(path);
                    try { Region = region; }
                    catch { if (Region != region) region.Dispose(); throw; }
                    roundedSize = bounds.Size;
                    diameter = d;
                }
            }
            if (!Visible)
            {
                if (!Native.SetLayeredWindowAttributes(Handle, 0, 255, Native.LWA_ALPHA)) return;
                Show();
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, bounds.X, bounds.Y,
                    bounds.Width, bounds.Height, Native.SWP_NOACTIVATE);
            }
        }

        protected override void OnPaint(Forms.PaintEventArgs e)
        {
            if (Picture != null) e.Graphics.DrawImageUnscaled(Picture,
                (ClientSize.Width - Picture.Width) / 2, (ClientSize.Height - Picture.Height) / 2);
        }

        protected override void Dispose(bool disposing)
        {
            Picture = null;
            base.Dispose(disposing);
        }

        protected override void WndProc(ref Forms.Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = new IntPtr(Native.MA_NOACTIVATE); return; }
            base.WndProc(ref m);
        }
    }
}
