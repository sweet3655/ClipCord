using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CordShelf
{
    /// Watches the folder Windows saves screenshots to and reports new ones.
    /// CordShelf never takes screenshots itself: you keep Win+PrtScn, the
    /// Snipping Tool or anything else, and the line just picks them up.
    class ScreenshotWatcher
    {
        public readonly string Folder;
        readonly Func<string,bool> onNew;
        readonly Action onChange;
        internal Action<string> NotReady;
        internal Action<HashSet<string>> Snapshot;
        readonly HashSet<string> known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly DispatcherTimer pending = new DispatcherTimer();
        FileSystemWatcher fsw;
        /// Anything created after the app launched counts as new, even if it
        /// landed before the watcher was ready.
        readonly DateTime launch = DateTime.UtcNow;

        static readonly HashSet<string> imageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };
        static readonly HashSet<string> excluded = new HashSet<string> { "thumbs.db", "desktop.ini", ".ds_store" };

        public ScreenshotWatcher(string folder, Func<string,bool> onNew, Action onChange)
        {
            Folder = folder;
            this.onNew = onNew;
            this.onChange = onChange;
            // A screenshot is written to a temp name and renamed, or written
            // in several chunks; give it a moment.
            pending.Interval = TimeSpan.FromSeconds(0.25);
            pending.Tick += delegate { pending.Stop(); Scan(); };
        }

        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        readonly Dictionary<string, int> attempts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        bool stopped, scanning, rescan;
        int failures;
        internal int Scans { get; private set; }

        public void Start()
        {
            stopped = false;
            Scan();
        }

        void Reconnect()
        {
            var old = fsw;
            fsw = null;
            if (old != null) old.Dispose();
            Later(Math.Min(15000, 1000 << Math.Min(failures++, 5)));
        }

        public void Stop()
        {
            stopped = true;
            pending.Stop();
            if (fsw != null) { fsw.Dispose(); fsw = null; }
        }

        void Later(int ms)
        {
            if (stopped) return;
            pending.Stop();
            pending.Interval = TimeSpan.FromMilliseconds(ms);
            pending.Start();
        }

        void Post(Action action)
        {
            if (dispatcher.HasShutdownStarted) return;
            try { dispatcher.BeginInvoke(action); }
            catch (InvalidOperationException) { if (!dispatcher.HasShutdownStarted) throw; }
        }

        void Changed(object sender, FileSystemEventArgs e)
        {
            Post(delegate {
                if (stopped || sender != fsw) return;
                attempts.Remove(e.FullPath);
                Later(250);
            });
        }

        void Error(object sender, ErrorEventArgs e)
        {
            Post(delegate {
                if (!stopped && sender == fsw) Reconnect();
            });
        }

        // Drain may finish while the scan worker is reading known. Only apply
        // the invalidation once the worker has handed the snapshot back.
        readonly HashSet<string> retryQueued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal void RetryQueued(string path)
        {
            if (stopped) return;
            retryQueued.Add(path);
            Later(250);
        }

        internal void Scan()
        {
            if (stopped) return;
            if (scanning) { rescan = true; return; }
            Scans++;
            // Only publish a complete snapshot. An inaccessible directory is not empty.
            rescan = false;
            try
            {
                if (fsw == null)
                {
                    fsw = new FileSystemWatcher(Folder) { InternalBufferSize=16384, NotifyFilter = NotifyFilters.FileName |
                        NotifyFilters.CreationTime | NotifyFilters.LastWrite | NotifyFilters.Size };
                    fsw.Created += Changed;
                    fsw.Changed += Changed;
                    fsw.Deleted += Changed;
                    fsw.Renamed += Changed;
                    fsw.Error += Error;
                    fsw.EnableRaisingEvents = true;
                    attempts.Clear();
                }
            }
            catch (Exception ex) { Trace.Write(ex.Message); Reconnect(); return; }
            var source = fsw;
            var exhausted = new HashSet<string>(attempts.Where(a => a.Value >= 5).Select(a => a.Key), StringComparer.OrdinalIgnoreCase);
            scanning = true;
            // Only this worker reads known while scanning. ApplySnapshot is its only writer.
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                var files = new List<FileInfo>();
                var ready = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool complete = false;
                try
                {
                    foreach (var f in new DirectoryInfo(Folder).EnumerateFiles())
                    {
                        if (!imageExtensions.Contains(f.Extension) || excluded.Contains(f.Name.ToLowerInvariant())) continue;
                        if ((int)f.Attributes == -1) throw new IOException("Incomplete screenshot snapshot");
                        if ((f.Attributes & FileAttributes.Hidden) != 0) continue;
                        files.Add(f);
                        if (f.CreationTimeUtc >= launch && !known.Contains(f.FullName) &&
                            !exhausted.Contains(f.FullName) && Readable(f.FullName)) ready.Add(f.FullName);
                    }
                    files.Sort((a,b) => a.CreationTimeUtc.CompareTo(b.CreationTimeUtc));
                    complete = true;
                }
                catch (Exception ex) { Trace.Write(ex.Message); }
                Post(delegate {
                    scanning = false;
                    if (stopped) return;
                    if (source != fsw) { if (rescan) Later(250); return; }
                    if (!complete) { Reconnect(); return; }
                    ApplySnapshot(files, ready);
                    if (rescan) Later(250);
                });
            });
        }

        void ApplySnapshot(List<FileInfo> files, HashSet<string> ready)
        {
            failures = 0;
            var paths = new HashSet<string>(files.Select(f => f.FullName), StringComparer.OrdinalIgnoreCase);
            if (retryQueued.Count != 0)
            {
                known.ExceptWith(retryQueued);
                retryQueued.Clear();
            }
            known.IntersectWith(paths);
            if (Snapshot != null) Snapshot(paths);
            foreach (string stale in attempts.Keys.Where(p => !paths.Contains(p)).ToArray()) attempts.Remove(stale);
            int retry = Int32.MaxValue;
            foreach (var file in files)
            {
                string path = file.FullName;
                if (known.Contains(path)) continue;
                if (file.CreationTimeUtc < launch) { known.Add(path); continue; }
                int n;
                attempts.TryGetValue(path, out n);
                if (n >= 5) continue; // a new notification re-enables the path
                try
                {
                    if (!ready.Contains(path))
                    {
                        if (NotReady != null) NotReady(path);
                    }
                    else if (onNew(path))
                    {
                        known.Add(path);
                        attempts.Remove(path);
                        continue;
                    }
                }
                catch (Exception ex) { Trace.Write(ex.Message); }
                attempts[path] = n + 1;
                if (n < 4) retry = Math.Min(retry, 350 << n);
            }
            onChange();
            if (!pending.IsEnabled && retry != Int32.MaxValue) Later(retry);
        }

        static bool Readable(string f)
        {
            try
            {
                using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read)) return s.Length > 0;
            }
            catch (Exception) { return false; }
        }
    }

    /// Catching mode: the Snipping Tool (Win+Shift+S) and PrtScn put the
    /// capture on the clipboard. CordShelf saves each one into its own folder
    /// and hangs it at once, so it never needs saving by hand and the
    /// Desktop only gets what you keep. Also listens for the global shortcuts.
    class ClipboardCatcher
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint GetClipboardSequenceNumber();
        uint pendingSequence, consumedSequence, trustedSequence;
        bool reading;
        readonly DispatcherTimer cancel = new DispatcherTimer();
        bool watchingEscape;

        // Snipping Tool owns keyboard focus. Subscribe only during a requested
        // snip and leave normal key delivery (including Escape) untouched.
        [StructLayout(LayoutKind.Sequential)]
        struct Device { public ushort page, usage; public uint flags; public IntPtr target; }
        [StructLayout(LayoutKind.Sequential)]
        struct Header { public uint type, size; public IntPtr device, param; }
        [StructLayout(LayoutKind.Sequential)]
        struct KeyPacket
        {
            public Header header;
            public ushort scan, flags, reserved, key;
            public uint message, extra;
        }
        [DllImport("user32.dll")]
        static extern bool RegisterRawInputDevices(ref Device device, uint count, uint size);
        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr input, uint command, out KeyPacket packet, ref uint size, uint headerSize);

        bool WatchEscape(bool enable)
        {
            var device = new Device { page = 1, usage = 6, flags = enable ? 0x100u : 1u,
                target = enable ? window.Handle : IntPtr.Zero };
            return RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(typeof(Device)));
        }

        internal void CheckEscape(ushort key, ushort flags)
        {
            if (editArmed && key == 0x1b && (flags & 1) == 0) Disarm();
        }

        void CheckInput(IntPtr input)
        {
            KeyPacket data;
            uint size = (uint)Marshal.SizeOf(typeof(KeyPacket));
            uint read = GetRawInputData(input, 0x10000003, out data, ref size, (uint)Marshal.SizeOf(typeof(Header)));
            if (read == (uint)Marshal.SizeOf(typeof(KeyPacket)) && data.header.type == 1)
                CheckEscape(data.key, data.flags);
        }

        readonly HwndSource window;
        readonly Action<string, Rect?, bool> onCapture;

        readonly DispatcherTimer settle = new DispatcherTimer();
        IntPtr foregroundAtCapture;
        public bool Enabled { get; set; }
        internal Action UnverifiedCapture;
        internal Action EditorCancelled;
        internal Action<BitmapSource> VerifiedCancellation;
        internal Func<BitmapSource, bool> IgnoreClipboard;
        public const int HotKeyId = 0x5045;
        /// The shortcuts you can choose: one starts a screenshot, one hangs
        /// the copied text as a note.
        public const int SnipKeyId = 0x5046, NoteKeyId = 0x5047;
        readonly Dictionary<int, Action> keyActions = new Dictionary<int, Action>();
        readonly Dictionary<int, Shortcut> keys = new Dictionary<int, Shortcut>();
        readonly HashSet<int> held = new HashSet<int>();
        /// A screenshot you asked for is caught even with catching off.
        DateTime armedUntil = DateTime.MinValue;
        bool editArmed;

        internal static bool SnippingOwner(string name)
        {
            return String.Equals(name, "SnippingTool", StringComparison.OrdinalIgnoreCase) ||
                   String.Equals(name, "ScreenClippingHost", StringComparison.OrdinalIgnoreCase) ||
                   String.Equals(name, "ScreenSketch", StringComparison.OrdinalIgnoreCase);
        }

        static bool FromSnippingTool()
        {
            uint pid;
            Native.GetWindowThreadProcessId(Native.GetClipboardOwner(), out pid);
            if (pid == 0) return false;
            try { using (var p = Process.GetProcessById((int)pid)) return SnippingOwner(p.ProcessName); }
            catch (Exception) { return false; }
        }

        void RejectRevision(uint sequence)
        {
            // The replacement cannot identify the original. Never hand its
            // bitmap to the cancellation matcher, even if both look alike.
            settle.Stop();
            pendingSequence = 0;
            consumedSequence = sequence;
            Disarm(true);
            if (UnverifiedCapture != null) UnverifiedCapture();
        }

        void Disarm(bool delivered = false)
        {
            bool notify = editArmed && !delivered;
            uint cancelled = notify ? pendingSequence : 0;
            bool hadTrustedSource = trustedSequence != 0;
            bool verified = cancelled != 0 && cancelled == trustedSequence;
            if (notify)
            {
                settle.Stop();
                pendingSequence = 0;
                if (cancelled != 0) consumedSequence = cancelled;
            }
            cancel.Stop();
            if (watchingEscape) { WatchEscape(false); watchingEscape = false; }
            trustedSequence = 0;
            editArmed = false;
            armedUntil = DateTime.MinValue;
            if (!notify) return;
            // A trusted revision is useful only for matching Windows' auto-save.
            // Never send it down the ordinary capture or persistence path.
            if (verified && !reading && VerifiedCancellation != null)
            {
                BitmapSource image = null;
                try
                {
                    if (cancelled == GetClipboardSequenceNumber() && !OwnedByUs())
                    {
                        var data = Clipboard.GetDataObject();
                        if (data != null) image = ReadPicture(data, Clipboard.GetImage);
                        if (image != null && cancelled == GetClipboardSequenceNumber() && !OwnedByUs())
                        {
                            VerifiedCancellation(Opaque(image));
                            return;
                        }
                    }
                }
                catch (Exception ex) { Trace.Write(ex.Message); }
                finally { ImageLifetime.Retire(image); }
            }
            if (hadTrustedSource && UnverifiedCapture != null) UnverifiedCapture();
            else if (EditorCancelled != null) EditorCancelled();
        }

        public ClipboardCatcher(Action<string, Rect?, bool> onCapture, Action onHotKey, Action onSnipKey, Action onNoteKey)
        {
            this.onCapture = onCapture;
            keyActions[HotKeyId] = onHotKey;
            keyActions[SnipKeyId] = onSnipKey;
            keyActions[NoteKeyId] = onNoteKey;
            var p = new HwndSourceParameters("CordShelfMessages") { ParentWindow = Native.HWND_MESSAGE, Width = 0, Height = 0 };
            window = new HwndSource(p);
            window.AddHook(WndProc);
            Native.AddClipboardFormatListener(window.Handle);
            cancel.Tick += delegate {
                if (watchingEscape || DateTime.UtcNow >= armedUntil || (Native.GetAsyncKeyState(0x1b) & 0x8000) != 0)
                    Disarm();
            };
            // The tool may write several formats in a row; read once it settles.
            settle.Interval = TimeSpan.FromSeconds(0.15);
            settle.Tick += delegate { settle.Stop(); Read(); };
        }

        public void Dispose()
        {
            settle.Stop();
            Disarm(true);
            Native.RemoveClipboardFormatListener(window.Handle);

            foreach (int id in keyActions.Keys) Native.UnregisterHotKey(window.Handle, id);
            window.Dispose();
        }

        /// The shortcut chosen for one of the keys, null for none.
        public Shortcut KeyOf(int id)
        {
            Shortcut key;
            return keys.TryGetValue(id, out key) ? key : null;
        }

        /// Whether that shortcut is actually ours, not held by another app.
        public bool Holds(int id) { return held.Contains(id); }

        /// Takes over a new shortcut, or none. False when another app already
        /// holds that combination.
        public bool SetKey(int id, Shortcut key)
        {
            Native.UnregisterHotKey(window.Handle, id);
            keys[id] = key;
            held.Remove(id);
            if (key == null) return true;
            if (!Native.RegisterHotKey(window.Handle, id, key.Mods | Native.MOD_NOREPEAT, key.Vk)) return false;
            held.Add(id);
            return true;
        }

        /// Lets go of a shortcut while a new one is being pressed, so the old
        /// one reaches the dialog instead of doing its job.
        public void SuspendKey(int id)
        {
            Native.UnregisterHotKey(window.Handle, id);
            held.Remove(id);
        }

        /// The dedicated CordShelf shortcut is deliberately different from
        /// ordinary clipboard capture: it opens the in-app markup sheet first.
        public void ArmForEditor()
        {
            pendingSequence = 0;
            trustedSequence = 0;
            armedUntil = DateTime.UtcNow.AddSeconds(60);
            settle.Stop();
            watchingEscape = WatchEscape(true);
            cancel.Interval = watchingEscape ? TimeSpan.FromSeconds(60) : TimeSpan.FromMilliseconds(45);
            cancel.Start();
            editArmed = true;
        }

        // Returns false if the current edit lost its source. Stop before the
        // debounce timer can deliver the replacement as an ordinary capture.
        internal bool CheckRevision(uint sequence, bool verified, bool hasOwner)
        {
            if (!editArmed || sequence == trustedSequence) return true;
            if (verified) trustedSequence = sequence;
            else if (trustedSequence != 0 || (!Enabled && hasOwner))
            {
                RejectRevision(sequence);
                return false;
            }
            return true;
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x00ff && watchingEscape && editArmed) CheckInput(l);
            if (msg == Native.WM_HOTKEY && keyActions.ContainsKey(w.ToInt32()))
            {
                if (!Gestures.MenuOpen) keyActions[w.ToInt32()]();
                handled = true;
            }
            else if (msg == Native.WM_CLIPBOARDUPDATE)
            {
                settle.Stop();
                if (OwnedByUs()) return IntPtr.Zero;
                uint sequence = GetClipboardSequenceNumber();
                // Keep provenance only for the verified clipboard revision, even if its owner exits.
                if (editArmed && sequence != trustedSequence)
                {
                    bool verified = FromSnippingTool() && sequence == GetClipboardSequenceNumber();
                    if (!CheckRevision(sequence, verified, Native.GetClipboardOwner() != IntPtr.Zero)) return IntPtr.Zero;
                }
                if (!Enabled && !editArmed) return IntPtr.Zero;
                pendingSequence = sequence;
                foregroundAtCapture = Native.GetForegroundWindow();
                settle.Start();
            }
            return IntPtr.Zero;
        }


        /// A 32 bit bitmap read from the clipboard often carries an alpha
        /// channel that is all zero, which would hang an invisible photo.
        static BitmapSource Opaque(BitmapSource image)
        {
            if (image.Format != System.Windows.Media.PixelFormats.Bgra32 && image.Format != System.Windows.Media.PixelFormats.Pbgra32)
                return image;
            int stride = image.PixelWidth * 4;
            int rows = Math.Max(1, 65536 / stride);
            var px = new byte[stride * rows];
            for (int y = 0; y < image.PixelHeight; y += rows)
            {
                var strip = new Int32Rect(0, y, image.PixelWidth, Math.Min(rows, image.PixelHeight - y));
                image.CopyPixels(strip, px, stride, 0);
                for (int i = 3; i < stride * strip.Height; i += 4)
                    if (px[i] != 0) return image;
            }
            var opaque = new FormatConvertedBitmap(image, System.Windows.Media.PixelFormats.Bgr32, null, 0);
            opaque.Freeze();
            return opaque;
        }

        static bool OwnedByUs()
        {
            IntPtr owner = Native.GetClipboardOwner();
            if (owner == IntPtr.Zero) return false;
            uint pid;
            Native.GetWindowThreadProcessId(owner, out pid);
            using (var p = Process.GetCurrentProcess()) return pid == (uint)p.Id;
        }

        internal static bool Fresh(uint pending, uint consumed, uint current, bool own)
        {
            return !own && pending != 0 && pending != consumed && pending == current;
        }

        void Read()
        {
            if (reading) { settle.Start(); return; }
            uint sequence = pendingSequence;
            if (!Fresh(sequence, consumedSequence, GetClipboardSequenceNumber(), OwnedByUs())) return;
            ImageLifetime.Defer();
            bool edit;
            Rect? from;
            string path;
            reading = true;
            try { path = SaveClipboard(sequence, foregroundAtCapture, out edit, out from); }
            finally { reading = false; }
            if (path == null) return;
            try { onCapture(path, from, edit); }
            catch (Exception ex) { Trace.Write(ex.Message); }
        }

        internal static BitmapSource ReadPicture(IDataObject data, Func<BitmapSource> fallback)
        {
            if (data.GetDataPresent("PNG"))
            {
                try
                {
                    using (var stream = data.GetData("PNG") as MemoryStream)
                    {
                        if (stream != null)
                        {
                            stream.Position = 0;
                            return BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat,
                                BitmapCacheOption.OnLoad).Frames[0];
                        }
                    }
                }
                catch (Exception ex) { Trace.Write(ex.Message); }
            }
            return data.GetDataPresent(DataFormats.Bitmap) ? fallback() : null;
        }

        internal static bool StillCurrent(uint expected, uint pending, uint consumed, uint current, bool own)
        {
            return expected == pending && Fresh(expected, consumed, current, own);
        }

        string SaveClipboard(uint sequence, IntPtr foreground, out bool edit, out Rect? from)
        {
            edit = false;
            from = null;
            BitmapSource image = null;
            try
            {
                for (int attempt = 0; attempt < 4 && image == null; attempt++)
                {
                    try
                    {
                        var data = Clipboard.GetDataObject();
                        if (data == null) return null;
                        // Only a bare image is a screenshot. A picture copied in a
                        // browser or a document comes with HTML, text or a file.
                        if (data.GetDataPresent(DataFormats.Html) || data.GetDataPresent(DataFormats.UnicodeText)
                            || data.GetDataPresent(DataFormats.FileDrop) || data.GetDataPresent(DataFormats.Rtf))
                            return null;
                        image = ReadPicture(data, Clipboard.GetImage);
                        if (image == null) return null;
                    }
                    catch (System.Runtime.InteropServices.COMException)
                    {
                        System.Threading.Thread.Sleep(40);   // someone else holds the clipboard
                    }
                    catch (Exception) { return null; }
                }
                if (image == null) return null;
                Trace.Write("clipboard image " + image.PixelWidth + "x" + image.PixelHeight + " " + image.Format);
                image = Opaque(image);
                // Never persist a clipboard replacement received during retries.
                if (!StillCurrent(sequence, pendingSequence, consumedSequence, GetClipboardSequenceNumber(), OwnedByUs())) return null;
                edit = editArmed && DateTime.UtcNow < armedUntil && (trustedSequence == sequence || FromSnippingTool());
                // An enabled clipboard manager may replace the trusted revision
                // before the debounce interval elapses. Never downgrade a pending
                // edit to an ordinary upload candidate in that case.
                if (editArmed && !edit)
                {
                    RejectRevision(sequence);
                    return null;
                }
                if (!edit && !Enabled) return null;
                // A clipboard manager can republish an unmarked snip under a
                // new sequence while the editor is open. Reject before writing.
                if (!edit && IgnoreClipboard != null && IgnoreClipboard(image))
                {
                    consumedSequence = sequence;
                    return null;
                }
                if (!StillCurrent(sequence, pendingSequence, consumedSequence, GetClipboardSequenceNumber(), OwnedByUs())) return null;
                Trace.Write("clipboard sequence=" + sequence + " editor=" + edit);
                Directory.CreateDirectory(Line.InboxFolder);
                string name = Loc.L("Screenshot", "Captura", "截图") + " " + DateTime.Now.ToString("yyyy-MM-dd HHmmss") + ".png";
                string path = Line.UniquePath(Line.InboxFolder, name);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(image));
                Settings.Commit(path, stream => enc.Save(stream), false, true);
                consumedSequence = sequence;
                from = CaptureArea.Guess(image.PixelWidth, image.PixelHeight, foreground);
                // Finish the delivered request before ShowDialog can pump a
                // later clipboard update. Leave that update queued for Read().
                if (edit || sequence == pendingSequence) Disarm(edit);
                return path;
            }
            catch (Exception ex) { Trace.Write(ex.Message); return null; }
            finally
            {
                ImageLifetime.Retire(image);

            }
        }
    }
}
