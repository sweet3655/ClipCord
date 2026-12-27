using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.VisualBasic.FileIO;

namespace CordShelf
{
    enum CardKind { Picture, Note, File, Folder }

    /// Manual file and folder cards are references, even for image files.
    class Pegged
    {
        static readonly Random rnd = new Random();

        public readonly Guid Id = Guid.NewGuid();
        public readonly string Path;
        public BitmapSource Thumb;
        public DateTime LastWrite;
        /// Every photo hangs a little crooked, like on a real line.
        public readonly double Tilt = rnd.NextDouble() * 5 - 2.5;
        public bool Falling;
        /// Still flying in from where it was captured; the card waits hidden.
        public bool Flying;
        public double? Spot;
        /// Seconds in a row the file has been missing, as the timer saw it.
        public int MissingTicks;

        public readonly CardKind Kind;
        public bool IsNote { get { return Kind == CardKind.Note; } }
        public bool IsReference { get { return Kind == CardKind.File || Kind == CardKind.Folder; } }
        public bool Exists { get { return Kind == CardKind.Folder ? Directory.Exists(Path) : File.Exists(Path); } }

        public Pegged(string path, BitmapSource thumb)
            : this(path, thumb, Notes.IsNote(path) ? CardKind.Note : CardKind.Picture) { }

        public Pegged(string path, BitmapSource thumb, CardKind kind)
        {
            Kind = kind;
            Path = path;
            Thumb = thumb;
            if (!IsReference) LastWrite = SafeWriteTime(path);
        }

        public static DateTime SafeWriteTime(string path)
        {
            try { return File.GetLastWriteTimeUtc(path); }
            catch (Exception) { return DateTime.MinValue; }
        }
    }

    /// The line itself: what hangs on it and what you can do with each item.
    /// The files never move. The line is only a view onto them.
    class Line
    {
        public readonly List<Pegged> Items = new List<Pegged>();
        public Guid CopiedId, DraggingId, PressedId, HoverId;
        /// Whether the line has slid down into view.
        public bool Revealed { get; private set; }
        public void SetActive(bool active)
        {
            Revealed = active;
            if (active)
            {
                if (LiveCount != 0) editTimer.Start();
                PruneSlowly();
                ReloadEdited();
            }
            else
            {

                editTimer.Stop();
            }
        }
        public int MaxItems = 8;

        /// Anything changed: items added, removed, landed or redrawn.
        public event Action Changed;
        /// Called just before a photo starts falling, so the fall can be drawn
        /// over the whole screen.
        public Action<Pegged> OnFall;


        readonly DispatcherTimer editTimer = new DispatcherTimer();


        public static readonly string InboxFolder = Path.Combine(Settings.LocalDir, "Screenshots");

        internal Window DialogOwner { get; set; }

        public Line()
        {
            Restore();
            // An image edited in Paint is saved over the original: the photo on
            // the line shows the new version.
            editTimer.Interval = TimeSpan.FromSeconds(5);
            editTimer.Tick += delegate { PruneSlowly(); ReloadEdited(); };
        }

        public bool SoundOn
        {
            get { return !Settings.Get("soundOff"); }
            set { Settings.Set("soundOff", !value); }
        }

        public int LiveCount { get { return Items.Count(i => !i.Falling); } }

        public Pegged Find(Guid id) { return Items.FirstOrDefault(i => i.Id == id); }

        void Notify() {
            if (LiveCount == 0) editTimer.Stop(); else if (Revealed) editTimer.Start();
            if (Changed != null) Changed();
        }

        static void After(double seconds, Action action)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += delegate { t.Stop(); action(); };
            t.Start();
        }

        // Hanging and dropping

        public Guid Hang(string path, bool quietly = false, bool flying = false)
        {
            if (Items.Any(i => SamePath(i.Path, path) && !i.Falling)) return Guid.Empty;
            var thumb = LoadThumb(path);
            if (thumb == null) return Guid.Empty;
            var item = new Pegged(path, thumb) { Flying = flying };
            Add(item, quietly);
            return item.Id;
        }

        // Only keep a path and a small rendered label. No directory enumeration,
        // content reads, file copies or shell thumbnail handlers.
        public int HangPaths(IEnumerable<string> paths)
        {
            int added = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string input in paths)
            {
                if (added >= MaxItems) break;
                var path = FileCard.Normalize(input);
                if (path == null || !seen.Add(path)) continue;
                var existing = Items.FirstOrDefault(i => !i.Falling && SamePath(i.Path, path));
                if (existing != null && existing.IsReference && existing.Exists) continue;
                var item = FileCard.Create(path);
                if (item == null) continue;
                if (existing != null)
                {
                    // A manually added screenshot must no longer be recyclable.
                    // Use a fresh id so even a pending batch cannot touch it.
                    item.Spot = existing.Spot;
                    Drop(existing.Id, true);
                }
                Add(item, added > 0);
                added++;
            }
            return added;
        }

        void Add(Pegged item, bool quietly)
        {
            Items.Add(item);
            // A full line lets the oldest photo fall off the far end.
            while (LiveCount > MaxItems)
            {
                var oldest = Items.First(i => !i.Falling && i.Id != DraggingId && i.Id != PressedId);
                Drop(oldest.Id, true);
            }
            Save();
            if (!quietly && SoundOn) Sounds.Tink();
            Notify();
        }

        /// The capture has reached the line: the real card takes over.
        public void Land(Guid id)
        {
            var item = Find(id);
            if (item == null) return;
            item.Flying = false;
            Notify();
        }

        public void Drop(Guid id, bool quietly = false)
        {
            var item = Find(id);
            if (item == null || item.Falling) return;
            if (OnFall != null) OnFall(item);
            item.Falling = true;
            Save();
            if (!quietly && SoundOn) Sounds.Pop();
            Notify();
            After(0.6, delegate
            {
                Items.Remove(item);
                Notify();
                ImageLifetime.Retire(item.Thumb, true);
                item.Thumb = null;
            });
        }

        public void Clear()
        {
            var live = Items.Where(i => !i.Falling).ToList();
            for (int n = 0; n < live.Count; n++)
            {
                var item = live[n];
                bool quiet = n > 0;
                if (n == 0) Drop(item.Id, quiet);
                else After(0.06 * n, delegate { Drop(item.Id, quiet); });
            }
        }

        /// Photos whose file was deleted or moved away fall off by themselves.
        public void Prune()
        {
            foreach (var item in Items.Where(i => !i.Falling && !i.Exists).ToList())
                Drop(item.Id, true);
        }

        /// The timer's version of Prune, for files outside the watched folder.
        /// An editor that saves by writing a temporary file and renaming it
        /// over the original leaves a moment with no file; only a file still
        /// missing a second later has really gone.
        void PruneSlowly()
        {
            foreach (var item in Items.Where(i => !i.Falling).ToList())
            {
                if (item.Exists) item.MissingTicks = 0;
                else if (++item.MissingTicks >= 2) Drop(item.Id, true);
            }
        }

        // Actions on one photo

        // A card can move to another monitor. Keep enough pixels for the
        // highest connected DPI, including a little headroom for the spring.
        static int CardPixels()
        {
            double scale = System.Windows.Forms.Screen.AllScreens.Max(screen => Screens.ScaleOf(screen));
            return Math.Min(336, (int)Math.Ceiling((Layout.CardWidth - 14) * 1.1 * scale));
        }

        static BitmapSource LoadThumb(string path)
        {
            return Notes.IsNote(path) ? Notes.Thumb(path) : Thumbnails.Load(path, CardPixels());
        }

        /// A note in another colour: saved with the note, redrawn at once.
        public void SetNoteColor(Guid id, int color)
        {
            var item = Find(id);
            if (item == null || !item.IsNote) return;
            Notes.SetColor(item.Path, color);
            var thumb = Notes.Thumb(item.Path);
            if (thumb != null)
            {
                ImageLifetime.Retire(item.Thumb, true);
                item.Thumb = thumb;
            }
            Notify();
        }

        // Preview never mutates Items, so Esc and a cancelled file drag are safe.
        public void MoveTo(Guid id, double x, double width)
        {
            int from = Items.FindIndex(i => i.Id == id && !i.Falling);
            if (from < 0 || width <= 0) return;
            double[] positions = DragRoute.Places(Items, width, from, x);
            int slot = DragRoute.Slot(DragRoute.Places(Items, width, -1, 0), from, x);
            var item = Items[from];
            Items.RemoveAt(from);
            Items.Insert(slot, item);
            for (int i = 0; i < Items.Count; i++) Items[i].Spot = positions[i] / width;
            Save();
            Notify();
        }

        public void CopyPath(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || !item.Exists) { Prune(); return; }
            try
            {
                var data = DragRoute.PathPayload(item.Path);
                PutOnClipboard(data);
                Copied(id);
            }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
        }

        public void CopyFile(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || !item.IsReference) return;
            if (!item.Exists) { Prune(); return; }
            try
            {
                var data = DragRoute.FilePayload(item.Path);
                PutOnClipboard(data);
                Copied(id);
            }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
        }

        public void Copy(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling) return;
            if (item.IsReference) { CopyPath(id); return; }
            try
            {
                var data = new DataObject();
                if (item.IsNote)
                {
                    // A note copies as its text, ready to paste anywhere.
                    string text = Notes.Read(item.Path);
                    if (text == null) throw new IOException();
                    data.SetText(text, TextDataFormat.UnicodeText);
                }
                else
                {
                    var full = Thumbnails.Load(item.Path, 0);
                    if (full != null) { data.SetImage(full); ImageLifetime.Retire(full); }
                    var png = PngData(item.Path, full);
                    if (png != null) data.SetData("PNG", new MemoryStream(png));
                    data.SetFileDropList(new StringCollection { item.Path });
                }
                ClipboardCatcher.IgnoreNext();
                PutOnClipboard(data);
            }
            catch (Exception)
            {
                System.Media.SystemSounds.Beep.Play();
                return;
            }
            Copied(id);
        }

        void Copied(Guid id)
        {
            CopiedId = id;
            Notify();
            After(1.2, delegate
            {
                if (CopiedId == id) { CopiedId = Guid.Empty; Notify(); }
            });
        }

        /// Puts the copy on the clipboard, then flushes it so it outlives
        /// CordShelf. Clipboard history and other watchers open the clipboard
        /// the moment it changes, so the flush often loses that race; the
        /// copy is already there by then, so the flush is simply tried again
        /// a little later instead of setting the clipboard again, which would
        /// only start the race over.
        static void PutOnClipboard(DataObject data)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Clipboard.SetDataObject(data, false);
                    break;
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    if (attempt >= 9) throw;
                    System.Threading.Thread.Sleep(50);
                }
            }
            FlushLater(data, 0);
        }

        static void FlushLater(DataObject data, int attempt)
        {
            try
            {
                if (Clipboard.IsCurrent(data)) Clipboard.Flush();
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                if (attempt < 10) After(0.1 * (attempt + 1), delegate { FlushLater(data, attempt + 1); });
            }
            ImageLifetime.Defer();
        }

        public void Open(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || !item.Exists) { Prune(); return; }
            // Never execute an arbitrary dropped file on double click.
            if (item.Kind == CardKind.File) { Reveal(id); return; }
            try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true }); }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
        }

        /// Moves the file to the Recycle Bin and takes the photo off the line.
        public void Trash(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling) return;
            if (item.IsReference) { Drop(id); return; }
            try
            {
                if (File.Exists(item.Path))
                    FileSystem.DeleteFile(item.Path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            }
            catch (Exception ex)
            {
                // Keep both the file and its card when recycling fails.
                Prompts.Show(DialogOwner, Loc.L(
                    "Windows could not recycle the file. It remains here:",
                    "No se ha podido reciclar el archivo:",
                    "未能移入回收站，文件保留在以下位置：")
                    + Environment.NewLine + item.Path + Environment.NewLine + ex.Message,
                    "CordShelf", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Drop(id, true);
            if (SoundOn) Sounds.Rustle();
        }

        public static bool InInbox(string path)
        {
            try
            {
                string dir = System.IO.Path.GetFullPath(InboxFolder).TrimEnd('\\') + "\\";
                return System.IO.Path.GetFullPath(path).StartsWith(dir, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        public void RecycleOne(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling) return;
            if (item.IsReference) { Drop(id); return; }
            if (IsOwn(id)) { Trash(id); return; }
            string file = item.Path;
            var stamp = Pegged.SafeWriteTime(file);
            if (Prompts.Show(DialogOwner, Loc.L("Recycle this original file?", "¿Reciclar este archivo original?",
                "将这张原图移到回收站？只想从绳上移除可右键选择「取下」。") + Environment.NewLine + file,
                "CordShelf", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes &&
                item.Path == file && Pegged.SafeWriteTime(file) == stamp) Trash(id);
        }

        public void Discard(Guid id)
        {
            if (IsOwn(id)) Trash(id); else Drop(id);
        }

        /// Files CordShelf made itself, caught screenshots and notes: discarding
        /// them sends them to the Recycle Bin instead of leaving them behind.
        public bool IsOwn(Guid id)
        {
            var item = Find(id);
            return item != null && !item.IsReference && (InInbox(item.Path) || item.IsNote);
        }

        /// Keep a caught screenshot by moving it to the Desktop.
        public void SaveToDesktop(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || !IsOwn(id)) return;
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            try
            {
                File.Move(item.Path, UniquePath(desktop, System.IO.Path.GetFileName(item.Path)));
                Drop(id, true);
            }
            catch (Exception)
            {
                System.Media.SystemSounds.Beep.Play();
            }
        }

        public static string UniquePath(string folder, string name)
        {
            string stem = System.IO.Path.GetFileNameWithoutExtension(name);
            string ext = System.IO.Path.GetExtension(name);
            string candidate = System.IO.Path.Combine(folder, name);
            for (int n = 2; File.Exists(candidate); n++)
                candidate = System.IO.Path.Combine(folder, stem + " " + n + ext);
            return candidate;
        }

        /// Long press: Windows has no system Markup sheet, so the photo opens
        /// in Paint. Saving there writes over the file and the line refreshes.
        public void Markup(Guid id)
        {
            var item = Find(id);
            if (item == null || item.IsReference || item.Falling) return;
            if (item.IsNote)
            {
                // Saving in Notepad redraws the note on the line.
                try { Process.Start("notepad.exe", "\"" + item.Path + "\""); }
                catch (Exception) { Open(id); }
                return;
            }
            try { Process.Start("mspaint.exe", "\"" + item.Path + "\""); }
            catch (Exception)
            {
                try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true, Verb = "edit" }); }
                catch (Exception) { Open(id); }
            }
        }

        public void Reveal(Guid id)
        {
            var item = Find(id);
            if (item == null) return;
            try { Process.Start("explorer.exe", "/select,\"" + item.Path + "\""); }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
        }

        void ReloadEdited()
        {
            bool changed = false;
            foreach (var item in Items.Where(i => !i.Falling && !i.IsReference))
            {
                var stamp = Pegged.SafeWriteTime(item.Path);
                if (stamp == item.LastWrite || stamp == DateTime.MinValue) continue;
                var thumb = LoadThumb(item.Path);
                if (thumb == null) continue;   // still being written, try next second
                item.LastWrite = stamp;
                ImageLifetime.Retire(item.Thumb, true);
                item.Thumb = thumb;
                changed = true;
            }
            if (changed) Notify();
        }

        public Pegged[] HangingPictures()
        {
            return Items.Where(i => !i.Falling && i.Kind == CardKind.Picture && i.Exists).ToArray();
        }

        // Freeze both ids and file paths before showing the confirmation dialog.
        // Never enumerate a folder or include arrivals from the nested message loop.
        public void RecycleVisible()
        {
            if (Gestures.MenuOpen || Gestures.IsDragging) return;
            var batch = HangingPictures().Select(i => new { i.Id, i.Path, Stamp = Pegged.SafeWriteTime(i.Path) }).ToArray();
            if (batch.Length == 0) return;
            int outside = batch.Count(i => !InInbox(i.Path));
            Gestures.MenuOpen = true;
            Gestures.NotifyInteracting();
            try
            {
                string prompt = string.Format(Loc.L(
                    "Recycle {0} hanging pictures, including {1} originals outside CordShelf? Notes and other files stay. Wait for uploads to finish.",
                    "¿Mover {0} imágenes a la papelera, incluidos {1} originales externos? Espera a que terminen las subidas.",
                    "将绳上的 {0} 张截图移到回收站？其中包含 {1} 张来自系统截图文件夹等位置的原图。\n\n手动挂上的文件、文件夹和便签都会保留。请先等上传完成。"),
                    batch.Length, outside);
                if (Prompts.Show(DialogOwner, prompt, "CordShelf", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                        MessageBoxResult.No) != MessageBoxResult.Yes) return;
                foreach (var entry in batch)
                {
                    var item = Find(entry.Id);
                    if (item != null && !item.Falling && item.Path == entry.Path &&
                        Pegged.SafeWriteTime(entry.Path) == entry.Stamp) Trash(entry.Id);
                }
            }
            finally { Gestures.MenuOpen = false; }
        }

        // Persistence

        void Save()
        {
            // The empty first field makes old versions skip references safely.
            Settings.Pegged = Items.Where(i => !i.Falling).Select(i =>
                (i.IsReference ? "|" + i.Kind + "|" : "") + i.Path +
                (i.Spot.HasValue ? "|" + i.Spot.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "")).ToArray();
        }

        void Restore()
        {
            // The line's real capacity is only known once it is on a screen;
            // bring everything back and let the next capture trim it.

            foreach (var row in Settings.Pegged)
            {
                string[] parts = row.Split('|');
                if (parts.Length >= 3 && parts[0].Length == 0)
                {
                    var reference = FileCard.Create(parts[2]);
                    if (reference == null || reference.Kind.ToString() != parts[1]) continue;
                    if (parts.Length == 4) RestoreSpot(reference, parts[3]);
                    Items.Add(reference);
                    continue;
                }
                string path = parts[0];
                if (!File.Exists(path)) continue;
                var thumb = LoadThumb(path);
                if (thumb == null) continue;
                var item = new Pegged(path, thumb);
                if (parts.Length == 2) RestoreSpot(item, parts[1]);
                Items.Add(item);
            }

        }

        static void RestoreSpot(Pegged item, string value)
        {
            double x;
            if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out x) && x >= 0 && x <= 1) item.Spot = x;
        }

        static bool SamePath(string a, string b)
        {
            return string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b),
                                 StringComparison.OrdinalIgnoreCase);
        }

        static byte[] PngData(string path, BitmapSource full)
        {
            try
            {
                if (System.IO.Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase))
                    return File.ReadAllBytes(path);
                if (full == null) return null;
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(full));
                var ms = new MemoryStream();
                enc.Save(ms);
                return ms.ToArray();
            }
            catch (Exception) { return null; }
        }
    }

    static class Thumbnails
    {
        /// Decodes an image without keeping the file open, so it can still be
        /// moved, dragged into a folder or deleted while it hangs. A maxPixels
        /// of 0 loads it at full size.
        public static BitmapSource Load(string path, int maxPixels)
        {
            return Load(path, maxPixels, maxPixels > 0 ? PixelSizeOf(path) : new Size(0, 0));
        }

        public static BitmapSource Load(string path, int maxPixels, Size size)
        {
            if (maxPixels > 0 && (size.Width <= 0 || size.Height <= 0)) return null;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (fs.Length == 0) return null;
                    var img = Decode(fs, maxPixels, size, BitmapCacheOption.OnLoad);
                    img.Freeze();
                    return img;
                }
            }
            catch (Exception) { return null; }
        }

        internal static BitmapImage Decode(Stream source, int maxPixels, Size size, BitmapCacheOption cache)
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = cache;
            img.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            img.StreamSource = source;
            if (maxPixels > 0 && (size.Width > maxPixels || size.Height > maxPixels))
            {
                if (size.Width >= size.Height) img.DecodePixelWidth = maxPixels;
                else img.DecodePixelHeight = maxPixels;
            }
            img.EndInit();
            return img;
        }

        public static Size PixelSizeOf(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var frame = BitmapFrame.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                    return new Size(frame.PixelWidth, frame.PixelHeight);
                }
            }
            catch (Exception) { return new Size(0, 0); }
        }

        /// Whether two image files hold the same picture. The clipboard copy
        /// and the file Windows saves can differ in encoding and alpha, so
        /// only colour counts, with a little slack for rounding; anything
        /// beyond 0.5% of pixels clearly different is another picture.
        // Bound managed scratch space even for 4K screenshots. Keep both streams
        // open only while decoding sequential strips, not for the card's lifetime.
        static FileStream ReadImage(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }

        static BitmapFrame ReadFrame(Stream source)
        {
            return BitmapFrame.Create(source, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
        }

        // Only for the 10-second window after annotating a snip. Keep the
        // dimensions and at most 48 KiB of RGB values, never a BitmapSource
        // whose decoder could keep the original file or pixel buffer alive.
        internal sealed class Sample
        {
            readonly int width, height;
            readonly byte[] rgb;

            Sample(BitmapSource source)
            {
                width = source.PixelWidth;
                height = source.PixelHeight;
                int w = Math.Min(width, 128), h = Math.Min(height, 128);
                if (w != width || h != height)
                    source = new TransformedBitmap(source,
                        new System.Windows.Media.ScaleTransform((double)w / width, (double)h / height));
                var converted = new FormatConvertedBitmap(source, System.Windows.Media.PixelFormats.Bgr24, null, 0);
                rgb = new byte[w * h * 3];
                converted.CopyPixels(rgb, w * 3, 0);
            }

            public static Sample Read(BitmapSource source)
            {
                try { return new Sample(source); }
                catch (Exception) { return null; }
            }

            public static Sample Read(string path)
            {
                try { using (var file = ReadImage(path)) return Read(ReadFrame(file)); }
                catch (Exception) { return null; }
            }

            public bool Matches(Sample other)
            {
                if (other == null || width != other.width || height != other.height) return false;
                int allowed = rgb.Length / (200 * 3);
                for (int i = 0; i < rgb.Length; i += 3)
                    if (Math.Abs(rgb[i] - other.rgb[i]) > 8 || Math.Abs(rgb[i+1] - other.rgb[i+1]) > 8
                        || Math.Abs(rgb[i+2] - other.rgb[i+2]) > 8)
                        if (--allowed < 0) return false;
                return true;
            }
        }

        public static bool SamePicture(string a, string b)
        {
            try
            {
                using (var left = ReadImage(a))
                using (var right = ReadImage(b))
                    return SamePixels(ReadFrame(left), ReadFrame(right));
            }
            catch (Exception) { return false; }
        }

        public static bool SamePicture(BitmapSource image, string path)
        {
            if (image == null) return false;
            try
            {
                using (var right = ReadImage(path)) return SamePixels(image, ReadFrame(right));
            }
            catch (Exception) { return false; }
        }

        static bool SamePixels(BitmapSource a, BitmapSource b)
        {
            int w = a.PixelWidth, h = a.PixelHeight;
            if (w != b.PixelWidth || h != b.PixelHeight) return false;
            var left = new FormatConvertedBitmap(a, System.Windows.Media.PixelFormats.Bgr32, null, 0);
            var right = new FormatConvertedBitmap(b, System.Windows.Media.PixelFormats.Bgr32, null, 0);
            int stride = checked(w * 4);
            int rows = Math.Max(1, 65536 / stride);
            byte[] pa = new byte[rows * stride], pb = new byte[rows * stride];
            long allowed = (long)w * h / 200, differing = 0;
            for (int y = 0; y < h; y += rows)
            {
                var strip = new Int32Rect(0, y, w, Math.Min(rows, h - y));
                left.CopyPixels(strip, pa, stride, 0);
                right.CopyPixels(strip, pb, stride, 0);
                for (int i = 0; i < strip.Height * stride; i += 4)
                {
                    if (Math.Abs(pa[i]-pb[i]) > 8 || Math.Abs(pa[i+1]-pb[i+1]) > 8 || Math.Abs(pa[i+2]-pb[i+2]) > 8)
                        if (++differing > allowed) return false;
                }
            }
            return true;
        }
    }
}
