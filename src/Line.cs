using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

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

        public Pegged(string path, BitmapSource thumb, CardKind kind, DateTime? stamp = null)
        {
            Kind = kind;
            Path = path;
            Thumb = thumb;
            if (!IsReference) LastWrite = stamp ?? SafeWriteTime(path);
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
        readonly HashSet<Guid> selected = new HashSet<Guid>();
        internal bool HasSelection { get { return selected.Count != 0; } }
        internal bool Selected(Guid id) { return selected.Contains(id); }
        internal void TogglePicture(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || item.Kind != CardKind.Picture || Gestures.MenuOpen || Gestures.IsDragging) return;
            if (!selected.Remove(id)) selected.Add(id);
            Notify();
        }
        internal void ClearSelection()
        {
            if (!HasSelection) return;
            selected.Clear();
            Notify();
        }
        public Guid CopiedId, DraggingId, PressedId, HoverId;
        /// Whether the line has slid down into view.
        public bool Revealed { get; private set; }
        public void SetActive(bool active)
        {
            Revealed = active;
            if (!active) ClearSelection();
            if (active)
            {
                if (LiveCount != 0 || deferred.Count != 0) editTimer.Start();
                nextRetry = DateTime.MinValue;
                retryCount = 0;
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
        public Action BeforeAdd;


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
            if (LiveCount == 0 && deferred.Count == 0) editTimer.Stop(); else if (Revealed) editTimer.Start();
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
            if (!HasRoom(0)) { ImageLifetime.Retire(thumb, true); return Guid.Empty; }
            Add(item, quietly);
            return item.Id;
        }

        // Only keep a path and a small rendered label. No directory enumeration,
        // content reads, file copies or shell thumbnail handlers.
        internal bool CanHangPath(string input)
        {
            var path = FileCard.Normalize(input);
            if (path == null || (!File.Exists(path) && !Directory.Exists(path))) return false;
            return !Items.Any(i => !i.Falling && i.IsReference && SamePath(i.Path, path));
        }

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
                if (existing != null && (existing.Id == PressedId || existing.Id == DraggingId ||
                    (existing.IsReference && existing.Exists))) continue;
                var item = FileCard.Create(path);
                if (item == null) continue;
                if (existing != null)
                {
                    // Replace in the same slot with a fresh id. The old card still
                    // retires normally, but there is no gap in the persisted order.
                    item.Spot = existing.Spot;
                    Items.Insert(Items.IndexOf(existing), item);
                    RemoveCard(existing.Id, true, true);
                    if (added == 0 && SoundOn) Sounds.Tink();
                }
                else
                {
                    if (!HasRoom(added)) break;
                    Add(item, added > 0);
                }
                added++;
            }
            return added;
        }

        bool HasRoom(int accepted)
        {
            if (BeforeAdd != null) BeforeAdd();
            int locked = Items.Count(i => !i.Falling && (i.Id == PressedId || i.Id == DraggingId));
            return accepted + locked < MaxItems;
        }

        void Add(Pegged item, bool quietly)
        {
            foreach (var d in deferred.Where(d => SamePath(d.Path, item.Path)).ToArray())
                RemoveDeferred(d);
            Items.Add(item);
            // A full line lets the oldest photo fall off the far end.
            while (LiveCount > MaxItems)
            {
                var oldest = Items.FirstOrDefault(i => !i.Falling && i.Id != DraggingId && i.Id != PressedId);
                if (oldest == null) break;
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
            RemoveCard(id, quietly, false);
        }

        void RemoveCard(Guid id, bool quietly, bool suspended)
        {
            var item = Find(id);
            if (item == null || item.Falling) return;
            if (!suspended && deferred.Count > 0)
                CloseGap(FullIndex(item));
            if (OnFall != null) OnFall(item);
            selected.Remove(id);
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

        internal bool CanClear { get { return (LiveCount > 0 || HasDeferred) && !Gestures.IsDragging &&
            DraggingId == Guid.Empty && PressedId == Guid.Empty; } }

        public void Clear()
        {
            if (!CanClear) return;
            if (Settings.CardsBlocked) clearedWhileBlocked = true;
            if (deferred.Count != 0) { deferred.Clear(); Save(); Notify(); }
            var live = Items.Where(i => !i.Falling).ToList();
            foreach (var i in live) clearing.Add(i.Id);
            for (int n = 0; n < live.Count; n++)
            {
                var item = live[n];
                bool quiet = n > 0;
                if (n == 0) { clearing.Remove(item.Id); Drop(item.Id, quiet); }
                else After(0.06 * n, delegate {
                    clearing.Remove(item.Id);
                    if (!Gestures.IsDragging && DraggingId != item.Id && PressedId != item.Id) Drop(item.Id, quiet);
                    else Save();
                });
            }
        }

        /// Photos whose file was deleted or moved away fall off by themselves.
        public void Prune()
        {
            // A path can vanish for a whole session. Keep its serialized row, not
            // a decoded image. Explicit Drop and successful Trash never defer it.
            foreach (var item in Items.Where(i => !i.Falling).ToArray())
            {
                CheckCard(item, false);
            }
            RetryDeferred();
        }

        int FullIndex(Pegged item)
        {
            int position = Items.TakeWhile(i => i != item).Count(i => !i.Falling);
            foreach (var row in deferred.OrderBy(d => d.Index))
                if (row.Index <= position) position++;
            return position;
        }

        void CloseGap(int index)
        {
            foreach (var d in deferred) if (d.Index > index) d.Index--;
        }

        void RemoveDeferred(Deferred d)
        {
            if (deferred.Remove(d)) CloseGap(d.Index);
        }

        readonly HashSet<Guid> checking = new HashSet<Guid>();
        void CheckCard(Pegged item, bool grace)
        {
            if (!Remote(item.Path)) { ApplyCheck(item, item.Exists, grace); return; }
            if (!checking.Add(item.Id)) return;
            Probe(item.Path, item.Kind == CardKind.Folder, !item.IsReference, item.LastWrite, result => {
                checking.Remove(item.Id);
                if (item.Falling || !Items.Contains(item)) return;
                ApplyCheck(item, result.Exists, grace);
                if (!result.Exists || item.Falling) return;
                var thumb = result.Thumbnail(item.Path);
                if (thumb == null) return;
                item.LastWrite = result.Stamp;
                ImageLifetime.Retire(item.Thumb, true);
                item.Thumb = thumb;
                Notify();
            });
        }

        void ApplyCheck(Pegged item, bool exists, bool grace)
        {
            if (exists) { item.MissingTicks = 0; return; }
            if (grace && ++item.MissingTicks < 2) return;
            if (clearing.Contains(item.Id) || item.Id == DraggingId || item.Id == PressedId) return;
            deferred.Add(new Deferred { Index = FullIndex(item), Row = Serialize(item), Path = item.Path });
            RemoveCard(item.Id, true, true);
        }

        void PruneSlowly()
        {
            foreach (var item in Items.Where(i => !i.Falling).ToArray())
            {
                CheckCard(item, true);
            }
            if (deferred.Count == 0) { retryCount = 0; nextRetry = DateTime.MinValue; }
            else if (DateTime.UtcNow >= nextRetry)
            {
                int before = deferred.Count;
                RetryDeferred();
                if (deferred.Count < before) retryCount = 0;
                nextRetry = DateTime.UtcNow.AddSeconds(retryCount < 2 ? 5 : retryCount < 5 ? 15 : 60);
                retryCount++;
            }
        }

        int retryCount;
        DateTime nextRetry;

        // Actions on one photo

        // A card can move to another monitor. Keep enough pixels for the
        // highest connected DPI, including a little headroom for the spring.
        static int CardPixels()
        {
            double scale = System.Windows.Forms.Screen.AllScreens.Select(screen => Screens.ScaleOf(screen)).DefaultIfEmpty(1.0).Max();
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
            var live = Items.Where(i => !i.Falling).ToList();
            int from = live.FindIndex(i => i.Id == id);
            if (from < 0 || width <= 0) return;
            double[] positions = DragRoute.Places(live, width, from, x);
            int slot = DragRoute.Slot(DragRoute.Places(live, width, -1, 0), from, x);
            var item = live[from];
            live.RemoveAt(from);
            live.Insert(slot, item);
            int j = 0;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Falling) continue;
                Items[i] = live[j];
                Items[i].Spot = positions[j++] / width;
            }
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
            if (item == null || item.Falling || item.Kind != CardKind.File) return;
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
            if (CopiedId == id) { CopiedId = Guid.Empty; Notify(); }
            if (!item.Exists) { Prune(); return; }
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
                    // Do not publish an invalid file list or raw PNG bytes on decode failure.
                    if (full == null)
                    {
                        if (!item.Exists) Prune();
                        else if (SoundOn) System.Media.SystemSounds.Beep.Play();
                        return;
                    }
                    data.SetImage(full);
                    ImageLifetime.Retire(full);
                    var png = PngData(item.Path, full);
                    if (png != null) data.SetData("PNG", new MemoryStream(png));
                    data.SetFileDropList(new StringCollection { item.Path });
                }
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

        internal static ProcessStartInfo FolderStart(string path)
        {
            // Quote the whole directory, including spaces. A drive root needs
            // a final dot to keep its trailing slash away from the quote.
            string target = path.EndsWith("\\", StringComparison.Ordinal) ? path + "." : path;
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            return new ProcessStartInfo(explorer, "\"" + target + "\"") { UseShellExecute = false };
        }

        public void Open(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || !item.Exists) { Prune(); return; }
            // Never execute an arbitrary dropped file on double click.
            if (item.Kind == CardKind.File) { Reveal(id); return; }
            try
            {
                if (item.Kind == CardKind.Folder) Process.Start(FolderStart(item.Path));
                else Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true });
            }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
        }

        /// Moves the file to the Recycle Bin and takes the photo off the line.
        public void Trash(Guid id) { TryTrash(id); }

        bool TryTrash(Guid id, bool playSound = true)
        {
            var item = Find(id);
            if (item == null || item.Falling || item.Kind == CardKind.Folder) return false;
            if (item.IsReference) { Drop(id); return false; }
            string leftover;
            try
            {
                leftover = SafeRecycle.Send(item.Path);
            }
            catch (Exception ex)
            {
                // Keep both the file and its card when recycling fails.
                Prompts.Show(DialogOwner, Loc.L(
                    "Check the original and recovery paths. Recycling could not be confirmed.",
                    "No se ha podido reciclar el archivo:",
                    "无法确认回收结果，请核对原路径及恢复位置。")
                    + Environment.NewLine + item.Path + Environment.NewLine + ex.Message,
                    "CordShelf", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
            Drop(id, true);
            if (item.IsNote) Notes.Forget(item.Path);
            if (leftover != null)
                Prompts.Show(DialogOwner, Loc.L("Recycled. A backup link is still in use. Verify the Recycle Bin before removing this link:",
                    "Reciclado. Verifica la papelera antes de quitar este enlace:",
                    "已移到回收站，但保护副本未清理。请先确认回收站内的文件，再手动处理此路径。")
                    + Environment.NewLine + leftover, "CordShelf", MessageBoxButton.OK, MessageBoxImage.Warning);
            if (playSound && SoundOn) Sounds.Rustle();
            return true;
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
            if (Gestures.MenuOpen || Gestures.IsDragging) return;
            Gestures.MenuOpen = true;
            try { RecycleSingle(id); }
            finally { Gestures.MenuOpen = false; }
        }

        void RecycleSingle(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || item.Kind == CardKind.Folder) return;
            if (item.IsReference) { Drop(id); return; }
            if (IsOwn(id)) { Trash(id); return; }
            string file = item.Path;
            var stamp = Pegged.SafeWriteTime(file);
            if (Prompts.Show(DialogOwner, Loc.L("Recycle this original file?", "¿Reciclar este archivo original?",
                "将这张原图移到回收站？只想从绳上移除可右键选择「取下」。") + Environment.NewLine + file,
                "CordShelf", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes &&
                Find(id) == item && !item.Falling && item.Path == file && Pegged.SafeWriteTime(file) == stamp) Trash(id);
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
        public bool CanSaveToDesktop(Guid id)
        {
            var item = Find(id);
            if (item == null || item.IsReference) return false;
            return IsOwn(id) || (item.Kind == CardKind.Picture &&
                String.Equals(Path.GetDirectoryName(item.Path), Path.Combine(Settings.PreviousLocalDir, "Screenshots"),
                              StringComparison.OrdinalIgnoreCase));
        }

        public void SaveToDesktop(Guid id)
        {
            var item = Find(id);
            if (item == null || item.Falling || !CanSaveToDesktop(id)) return;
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
                if (Remote(item.Path)) continue; // Handled by CheckCard on the same tick.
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
            return BatchPictures(false);
        }

        // Freeze both ids and file paths before showing the confirmation dialog.
        // Never enumerate a folder or include arrivals from the nested message loop.
        public void RecycleVisible() { RecycleBatch(HasSelection); }

        internal void Cross(Guid id)
        {
            if (Selected(id)) RecycleBatch(true);
            else RecycleOne(id);
        }

        internal Pegged[] BatchPictures(bool onlySelected)
        {
            return Items.Where(i => !i.Falling && i.Kind == CardKind.Picture &&
                (!onlySelected || Selected(i.Id)) && (Remote(i.Path) ? i.MissingTicks == 0 : i.Exists)).ToArray();
        }

        void RecycleBatch(bool onlySelected)
        {
            if (Gestures.MenuOpen || Gestures.IsDragging) return;
            // The toolbar uses cached availability for remote cards. Verify
            // the actual paths again when the user explicitly starts recycling.
            var batch = BatchPictures(onlySelected).Where(i => i.Exists)
                .Select(i => new { i.Id, i.Path, Stamp = Pegged.SafeWriteTime(i.Path) }).ToArray();
            if (batch.Length == 0) return;
            int outside = batch.Count(i => !InInbox(i.Path));
            Gestures.MenuOpen = true;
            Gestures.NotifyInteracting();
            try
            {
                string prompt = string.Format(onlySelected ? Loc.L(
                    "Recycle the {0} selected screenshots, including {1} external originals? Wait for uploads to finish.",
                    "¿Reciclar las {0} capturas seleccionadas, incluidos {1} originales externos? Espera a que terminen las subidas.",
                    "将选中的 {0} 张截图移到回收站？其中包含 {1} 张外部原图。\n\n请先等上传完成。未选中的截图会保留。") : Loc.L(
                    "Recycle {0} hanging pictures, including {1} originals outside CordShelf? Notes and other files stay. Wait for uploads to finish.",
                    "¿Mover {0} imágenes a la papelera, incluidos {1} originales externos? Espera a que terminen las subidas.",
                    "将绳上的 {0} 张截图移到回收站？其中包含 {1} 张来自系统截图文件夹等位置的原图。\n\n手动挂上的文件、文件夹和便签都会保留。请先等上传完成。"),
                    batch.Length, outside);
                if (Prompts.Show(DialogOwner, prompt, "CordShelf", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                        MessageBoxResult.No) != MessageBoxResult.Yes) return;
                bool recycled = false;
                foreach (var entry in batch)
                {
                    var item = Find(entry.Id);
                    if (item != null && item.Kind == CardKind.Picture && !item.Falling && item.Path == entry.Path &&
                        Pegged.SafeWriteTime(entry.Path) == entry.Stamp)
                    {
                        if (!TryTrash(entry.Id, false)) break;
                        recycled = true;
                    }
                }
                if (recycled && SoundOn) Sounds.Rustle();
            }
            finally { Gestures.MenuOpen = false; }
        }

        // Persistence

        sealed class Deferred
        {
            internal int Index;
            internal string Row, Path;
            internal int Missing;
            internal long NextConfirmation;
            internal bool Probing;
        }
        readonly List<Deferred> deferred = new List<Deferred>();
        readonly HashSet<Guid> clearing = new HashSet<Guid>();
        bool clearedWhileBlocked;
        internal bool HasDeferred { get { return deferred.Count > 0; } }

        static string Serialize(Pegged i)
        {
            return (i.IsReference ? "|" + i.Kind + "|" : "") + i.Path +
                (i.Spot.HasValue ? "|" + i.Spot.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "");
        }

        bool pendingSave;
        DispatcherTimer saveTimer;
        int saveAttempts;

        void Save()
        {
            saveAttempts = 0;
            pendingSave = true;
            RetrySave();
        }

        void RetrySave()
        {
            if (saveTimer != null) saveTimer.Stop();
            if (FlushPending() || saveAttempts >= 3) return;
            if (saveTimer == null)
            {
                saveTimer = new DispatcherTimer();
                saveTimer.Tick += delegate { RetrySave(); };
            }
            saveTimer.Interval = TimeSpan.FromSeconds(1 << saveAttempts++);
            saveTimer.Start();
        }

        internal bool FlushPending()
        {
            if (!pendingSave) return true;
            // If startup could not read the profile, merge its rows before the first
            // successful write. Never replace a locked profile with an empty snapshot.
            if (Settings.CardsBlocked)
            {
                var previous = Settings.Pegged;
                if (Settings.CardsBlocked) return false;
                if (clearedWhileBlocked) previous = new string[0];
                clearedWhileBlocked = false;
                var recovered = new List<Deferred>();
                foreach (var row in previous)
                {
                    string path = RowPath(row.Split('|'));
                    if (!String.IsNullOrWhiteSpace(path) &&
                        !Items.Any(i => SamePath(i.Path,path)) &&
                        !deferred.Any(d => SamePath(d.Path,path)) && !recovered.Any(d => SamePath(d.Path,path)))
                        recovered.Add(new Deferred { Index=recovered.Count, Row=row, Path=path });
                }
                foreach (var entry in deferred) entry.Index += recovered.Count;
                deferred.InsertRange(0, recovered);
            }
            var rows = Items.Where(i => !i.Falling && !clearing.Contains(i.Id)).Select(Serialize).ToList();
            foreach (var d in deferred.OrderBy(d => d.Index))
                rows.Insert(Math.Min(d.Index, rows.Count), d.Row);
            pendingSave = !Settings.StoreCards(rows);
            if (!pendingSave && saveTimer != null) saveTimer.Stop();
            return !pendingSave;
        }

        static string RowPath(string[] parts)
        {
            if (parts[0].Length != 0) return parts.Length <= 2 ? FileCard.Normalize(parts[0]) : null;
            if (parts.Length < 3 || parts.Length > 4 || (parts[1] != "File" && parts[1] != "Folder")) return null;
            return FileCard.Normalize(parts[2]);
        }

        static Pegged ParseRow(string row, out string path, FileProbe probe = null)
        {
            string[] parts = row.Split('|');
            bool manual = parts.Length >= 3 && parts[0].Length == 0;
            path = RowPath(parts);
            if (path == null) return null;
            if (probe == null && Remote(path)) return null;
            if (manual)
            {
                var reference = probe != null ? FileCard.Label(path, parts[1] == "Folder") : FileCard.Create(path);
                if (reference == null || reference.Kind.ToString() != parts[1]) return null;
                if (parts.Length == 4) RestoreSpot(reference, parts[3]);
                return reference;
            }
            if (probe == null && !File.Exists(path)) return null;
            var thumb = probe == null ? LoadThumb(path) : probe.Thumbnail(path);
            if (thumb == null) return null;
            var item = probe == null ? new Pegged(path, thumb) :
                new Pegged(path, thumb, Notes.IsNote(path) ? CardKind.Note : CardKind.Picture, probe.Stamp);
            if (parts.Length == 2) RestoreSpot(item, parts[1]);
            return item;
        }

        void Restore()
        {
            int index = 0;
            foreach (var row in Settings.Pegged)
            {
                string path;
                var item = ParseRow(row, out path);
                if (item != null) Items.Add(item);
                else if (path != null) deferred.Add(new Deferred { Index = index, Row = row, Path = path });
                else continue;
                index++;
            }
        }

        static bool Remote(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return false;
            if (path.StartsWith(@"\\") || path.StartsWith("//")) return true;
            try
            {
                var root = Path.GetPathRoot(path);
                if (String.IsNullOrEmpty(root)) return false;
                var type = new DriveInfo(root).DriveType;
                return type == DriveType.Network || type == DriveType.NoRootDirectory;
            }
            catch (Exception) { return false; }
        }

        // File I/O stays on the worker. Only frozen bitmaps or plain text
        // cross back to WPF, where we can safely read settings and draw notes.
        internal sealed class FileProbe
        {
            internal bool Exists;
            internal DateTime Stamp;
            internal BitmapSource Photo;
            internal string Text;
            internal BitmapSource Thumbnail(string path)
            {
                return Text == null ? Photo : Notes.Render(Text, Notes.ColorOf(path));
            }
        }

        internal static async void Probe(string path, bool folder, bool preview, DateTime? previous, Action<FileProbe> done)
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            int pixels = preview ? CardPixels() : 0;
            var result = await System.Threading.Tasks.Task.Run(() => {
                var info = new FileProbe { Exists = folder ? Directory.Exists(path) : File.Exists(path) };
                if (info.Exists && preview)
                {
                    info.Stamp = Pegged.SafeWriteTime(path);
                    if (info.Stamp != previous)
                    {
                        if (Notes.IsNote(path)) info.Text = Notes.ReadPrefix(path);
                        else info.Photo = Thumbnails.Load(path, pixels);
                    }
                }
                return info;
            }).ConfigureAwait(false);
            if (dispatcher.HasShutdownStarted) return;
            try { await dispatcher.InvokeAsync(() => done(result)); }
            catch (OperationCanceledException) { }
            catch (InvalidOperationException ex) { Trace.Write(ex.Message); }
        }

        // A missing ancestor on an online fixed disk is different from a
        // disconnected share, a mounted volume or an unreadable directory.
        internal static bool ConfirmedMissing(string path)
        {
            return ConfirmedUnavailable(path, null);
        }

        // A local file replaced by a directory (or vice versa) cannot be
        // restored as the original card kind. Respect the same grace period.
        static bool ConfirmedUnavailable(string path, bool? expectedFolder)
        {
            try
            {
                if (!Path.IsPathRooted(path) || path.StartsWith(@"\\") || path.StartsWith("//")) return false;
                string full = Path.GetFullPath(path);
                string root = Path.GetPathRoot(full);
                if (root.Length != 3 || root[1] != ':') return false;
                var drive = new DriveInfo(root);
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) return false;
                string current = root;
                FileAttributes attrs = FileAttributes.Directory;
                foreach (string part in full.Substring(root.Length).Split(Path.DirectorySeparatorChar))
                {
                    if (part.Length == 0) continue;
                    string child = Path.Combine(current, part);
                    try { attrs = File.GetAttributes(child); }
                    catch (FileNotFoundException) { return Directory.Exists(current); }
                    catch (DirectoryNotFoundException) { return Directory.Exists(current); }
                    if ((attrs & FileAttributes.ReparsePoint) != 0) return false;
                    current = child;
                }
                if (expectedFolder.HasValue)
                    return ((attrs & FileAttributes.Directory) != 0) != expectedFolder.Value;
            }
            catch (Exception) { }
            return false;
        }

        static readonly Stopwatch retryClock = Stopwatch.StartNew();
        internal void RetryDeferred() { RetryDeferred(retryClock.ElapsedMilliseconds); }

        void RestoreDeferred(Deferred d, Pegged item)
        {
            int slot = d.Index - deferred.Count(x => x.Index < d.Index);
            // Leave fading cards in the animation list, but exclude them from slots.
            int index = 0;
            while (index < Items.Count && slot > 0)
            {
                if (!Items[index].Falling) slot--;
                index++;
            }
            Items.Insert(index, item);
            deferred.Remove(d);
        }

        internal void RetryDeferred(long nowMs)
        {
            bool changed = false;
            foreach (var d in deferred.OrderBy(r => r.Index).ToArray())
            {
                if (Items.Any(i => SamePath(i.Path, d.Path))) continue;
                if (Remote(d.Path))
                {
                    if (LiveCount >= MaxItems || d.Probing || nowMs < d.NextConfirmation) continue;
                    d.NextConfirmation = nowMs + 15000;
                    d.Probing = true;
                    Probe(d.Path, d.Row.StartsWith("|Folder|", StringComparison.Ordinal),
                        !d.Row.StartsWith("|", StringComparison.Ordinal), null, result => {
                        d.Probing = false;
                        if (!result.Exists || !deferred.Contains(d) || LiveCount >= MaxItems ||
                            Items.Any(i => SamePath(i.Path, d.Path))) return;
                        string restoredPath;
                        var restored = ParseRow(d.Row, out restoredPath, result);
                        if (restored == null) return;
                        RestoreDeferred(d, restored);
                        Save();
                        Notify();
                    });
                    continue;
                }
                string path;
                // A full line must still expire confirmed missing paths without
                // decoding any waiting images until a slot is available.
                var item = LiveCount < MaxItems ? ParseRow(d.Row, out path) : null;
                if (item == null)
                {
                    // Scan bursts may restore a card immediately, but cannot
                    // advance its expiry faster than the normal retry schedule.
                    if (nowMs < d.NextConfirmation) continue;
                    if (!ConfirmedUnavailable(d.Path, d.Row.StartsWith("|Folder|", StringComparison.Ordinal))) d.Missing = 0;
                    else d.Missing++;
                    d.NextConfirmation = nowMs + (d.Missing <= 2 ? 5000 : 15000);
                    if (d.Missing >= 6)
                    {
                        RemoveDeferred(d);
                        changed = true;
                    }
                    continue;
                }
                RestoreDeferred(d, item);
                changed = true;
            }
            if (changed) { Save(); Notify(); }
        }

        static void RestoreSpot(Pegged item, string value)
        {
            double x;
            if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out x) && x >= 0 && x <= 1) item.Spot = x;
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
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
        /// compare every RGB pixel before folding duplicate captures.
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

        // Keep only an exact RGB fingerprint of a pre-edit image. A small
        // change (even a single pixel) can be an intentional second capture.
        internal sealed class Sample
        {
            readonly int width, height;
            readonly byte[] signature;

            Sample(BitmapSource source)
            {
                width = source.PixelWidth;
                height = source.PixelHeight;
                var converted = new FormatConvertedBitmap(source, System.Windows.Media.PixelFormats.Bgr24, null, 0);
                int stride = checked(width * 3), rows = Math.Max(1, 65536 / stride);
                byte[] buffer = new byte[stride * rows];
                using (var hash = System.Security.Cryptography.SHA256.Create())
                {
                    for (int y = 0; y < height; y += rows)
                    {
                        var strip = new Int32Rect(0, y, width, Math.Min(rows, height - y));
                        converted.CopyPixels(strip, buffer, stride, 0);
                        hash.TransformBlock(buffer, 0, strip.Height * stride, buffer, 0);
                    }
                    hash.TransformFinalBlock(buffer, 0, 0);
                    signature = hash.Hash;
                }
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
                return signature.SequenceEqual(other.signature);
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

            for (int y = 0; y < h; y += rows)
            {
                var strip = new Int32Rect(0, y, w, Math.Min(rows, h - y));
                left.CopyPixels(strip, pa, stride, 0);
                right.CopyPixels(strip, pb, stride, 0);
                for (int i = 0; i < strip.Height * stride; i += 4)
                {
                    if (pa[i] != pb[i] || pa[i+1] != pb[i+1] || pa[i+2] != pb[i+2]) return false;
                }
            }
            return true;
        }
    }
}
