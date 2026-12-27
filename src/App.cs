using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace CordShelf
{
    /// Tray icon, shortcut, and the rules for revealing and tucking away the line.
    class Controller
    {
        readonly Line line = new Line();
        readonly LineWindow panel;
        readonly HoverPreview preview;
        readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
        ScreenshotWatcher watcher;
        readonly ClipboardCatcher catcher;
        readonly DispatcherTimer mouseTimer = new DispatcherTimer(DispatcherPriority.Render);
        int lastLiveCount;
        Forms.Screen pendingScreen;
        /// Recent captures: Win+PrtScn and the Windows 11 Snipping Tool both
        /// save a file and fill the clipboard. Keep the first displayed file path stable for delayed uploads.
        readonly List<KeyValuePair<DateTime, string>> recent = new List<KeyValuePair<DateTime, string>>();
        BitmapSource editing;
        readonly List<RecentEditedCapture> recentlyEdited = new List<RecentEditedCapture>();

        sealed class RecentEditedCapture
        {
            public Thumbnails.Sample Original;
            public DateTime Until;
        }

        static bool CatchClipboard
        {
            get { return Settings.Get("catchClipboard"); }
            set { Settings.Set("catchClipboard", value); }
        }

        public Controller()
        {
            panel = new LineWindow(line);

            preview = new HoverPreview(panel);
            Gestures.Interacting += preview.Hide;
            panel.PlaceOnScreen();
            UpdateCapacity();

            catcher = new ClipboardCatcher(Capture, Toggle, Snip, HangNote) { Enabled = CatchClipboard };
            LoadKey(ClipboardCatcher.HotKeyId, "lineKey", Shortcut.Toggle);
            LoadKey(ClipboardCatcher.SnipKeyId, "snipKey", Shortcut.DefaultSnip);
            LoadKey(ClipboardCatcher.NoteKeyId, "noteKey", Shortcut.DefaultNote);
            StartWatcher();
            SetUpTray();


            line.OnFall = Fall;
            line.Changed += ItemsChanged;
            panel.Sync();
            lastLiveCount = line.LiveCount;

            mouseTimer.Tick += delegate { Tick(); };

            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate
            {
                panel.Dispatcher.BeginInvoke(new Action(delegate
                {
                    preview.Hide();
                    tray.Icon = AppIcon.Tray(Screens.ScaleOf(Forms.Screen.PrimaryScreen));
                    panel.PlaceOnScreen(panel.Screen != null && Forms.Screen.AllScreens.Contains(panel.Screen) ? panel.Screen : null);
                    UpdateCapacity();
                    if (line.Revealed) panel.Animate();
                }));
            };

            if (!Settings.Get("catchOffered")) After(1.2, OfferCatching);

            if (lastLiveCount > 0 && !Settings.Get("lineHidden")) ShowLine(panel.Screen);
        }

        static void After(double seconds, Action action)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += delegate { t.Stop(); action(); };
            t.Start();
        }

        public void Shutdown()
        {
            mouseTimer.Stop();
            Gestures.Interacting -= preview.Hide;
            preview.Close();

            catcher.Dispose();
            if (watcher != null) watcher.Stop();
            tray.Visible = false;
            tray.Dispose();
        }

        // Catching screenshots

        void StartWatcher()
        {
            if (watcher != null) watcher.Stop();
            watcher = new ScreenshotWatcher(Native.ScreenshotsFolder(), path =>
            {
                // Win+PrtScn captures the whole screen, so it can fly up from there.
                var size = Thumbnails.PixelSizeOf(path);
                WatchCapture(path, CaptureArea.Guess((int)size.Width, (int)size.Height, Native.GetForegroundWindow(), false));
            }, line.Prune);
            watcher.Start();
        }

        void SetCatching(bool on)
        {
            CatchClipboard = on;
            catcher.Enabled = on;
        }

        /// Asked once. Reading the clipboard is the user's call, never ours.
        void OfferCatching()
        {
            Settings.Set("catchOffered", true);
            var answer = Prompts.Show(panel,
                Loc.L("Screenshots will hang on the line the instant you take them, with Win+Shift+S or PrtScn, " +
                      "without saving them by hand and without piling up on your Desktop. Drag one to a folder to keep it, " +
                      "or discard it with the cross. You can turn this off from the tray icon.",
                      "Las capturas se colgarán al instante, con Win+Mayús+S o ImprPant, sin guardarlas a mano y sin " +
                      "acumularse en el Escritorio. Arrastra una a una carpeta para guardarla, o descártala con la cruz. " +
                      "Puedes desactivarlo desde el icono de la bandeja.",
                      "开启后，剪贴板中的纯图片（包括 Win+Shift+S 截图）会自动保存在本机并挂到绳上。\n\n" +
                      "横拖调整位置，向下拖到网页或应用添加附件。绳子不会自动收起。按 Ctrl+Alt+T 切换，可在托盘菜单改键。\n\n可在托盘菜单关闭接管。"),
                Loc.L("Let CordShelf handle your screenshots?", "¿Quieres que CordShelf se encargue de tus capturas?",
                      "让 CordShelf 接管你的截图吗？"),
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Yes) SetCatching(true);
        }

        /// The screenshot shortcut: Windows' own snipping overlay, the one
        /// behind Win+Shift+S. Its result opens CordShelf's markup sheet even
        /// with ordinary clipboard catching switched off.
        void Snip()
        {
            catcher.ArmForEditor();
            try { Process.Start("ms-screenclip:"); }
            catch (Exception)
            {
                // Older Windows without the protocol: press Win+Shift+S, once
                // the keys of the shortcut itself are likely let go.
                After(0.3, delegate
                {
                    Native.keybd_event(Native.VK_LWIN, 0, 0, UIntPtr.Zero);
                    Native.keybd_event(Native.VK_SHIFT, 0, 0, UIntPtr.Zero);
                    Native.keybd_event((byte)'S', 0, 0, UIntPtr.Zero);
                    Native.keybd_event((byte)'S', 0, Native.KEYEVENTF_KEYUP, UIntPtr.Zero);
                    Native.keybd_event(Native.VK_SHIFT, 0, Native.KEYEVENTF_KEYUP, UIntPtr.Zero);
                    Native.keybd_event(Native.VK_LWIN, 0, Native.KEYEVENTF_KEYUP, UIntPtr.Zero);
                });
            }
        }

        void Capture(string path, Rect? from, bool edit)
        {
            if (edit) EditCapture(path, from);
            else HangCapture(path, from);
        }

        void WatchCapture(string path, Rect? from)
        {
            // A Snipping Tool capture can reach its saved-file notification
            // while its clipboard copy is being edited. Keep it out of the
            // line; only the copy in our inbox may be edited.
            if (editing != null && Thumbnails.SamePicture(editing, path)) return;
            recentlyEdited.RemoveAll(c => c.Until < DateTime.UtcNow);
            if (recentlyEdited.Count > 0)
            {
                var sample = Thumbnails.Sample.Read(path);
                if (recentlyEdited.Any(c => c.Original.Matches(sample))) return;
            }
            HangCapture(path, from);
        }

        void EditCapture(string path, Rect? from)
        {
            var original = Thumbnails.Load(path, 0);
            var previous = editing;
            editing = original;
            bool saved;
            try
            {
                saved = ImageEditor.Edit(original, delegate { return path; });
                if (saved)
                {
                    // A delayed Windows auto-save can arrive after markup. Remember
                    // its colours briefly without keeping the decoded original.
                    var sample = Thumbnails.Sample.Read(original);
                    if (sample != null)
                    {
                        recentlyEdited.Add(new RecentEditedCapture { Original = sample, Until = DateTime.UtcNow.AddSeconds(10) });
                        After(10.2, delegate { recentlyEdited.RemoveAll(r => r.Until <= DateTime.UtcNow); });
                    }
                }
            }
            finally
            {
                editing = previous;
                ImageLifetime.Retire(original, true);
            }
            if (saved) HangCapture(path, from);
            else if (Line.InInbox(path))
            {
                // Cancelling a CordShelf-owned capture should leave no orphan.
                // A Windows-owned twin, if any, remains exactly as Windows made it.
                try { File.Delete(path); }
                catch (Exception) { }
            }
        }

        /// Never set means the default; "none" means you turned it off.
        void LoadKey(int id, string setting, Shortcut fallback)
        {
            string stored = Settings.GetString(setting);
            catcher.SetKey(id, stored == "none" ? null : Shortcut.Parse(stored) ?? fallback);
        }

        void ChangeKey(int id, string setting, string title)
        {

            var before = catcher.KeyOf(id);
            catcher.SuspendKey(id);
            var dialog = new ShortcutDialog(title, before, key =>
            {
                if (id == ClipboardCatcher.HotKeyId && key == null)
                    return Loc.L("Choose a shortcut to hide the line.", "Elige un atajo para ocultar.", "请保留一个收起绳子的快捷键。");
                if (key != null && new int[] { ClipboardCatcher.HotKeyId, ClipboardCatcher.SnipKeyId, ClipboardCatcher.NoteKeyId }.Any(k => k != id && key.Equals(catcher.KeyOf(k))))
                    return Loc.L("CordShelf already uses this combination for something else.",
                                 "CordShelf ya usa esta combinación para otra cosa.",
                                 "这个组合 CordShelf 已经用在另一个功能上了。");
                if (!catcher.SetKey(id, key))
                    return Loc.L("Another app is using this combination. Try another one.",
                                 "Otra aplicación usa esta combinación. Prueba otra.",
                                 "这个组合已被其他程序占用，换一个试试。");
                Settings.SetString(setting, key == null ? "none" : key.ToString());
                return null;
            });
            dialog.ShowDialog();
            if (!dialog.Applied) catcher.SetKey(id, before);
        }

        /// The note shortcut: the text on the clipboard hangs as a sticky
        /// note. Only when you ask, so copied passwords never end up on the
        /// line by themselves.
        void HangNote()
        {
            string text = null;
            for (int attempt = 0; attempt < 4 && text == null; attempt++)
            {
                try { text = Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
                catch (System.Runtime.InteropServices.COMException) { System.Threading.Thread.Sleep(40); }
                catch (Exception) { text = ""; }
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                var key = catcher.KeyOf(ClipboardCatcher.NoteKeyId);
                tray.ShowBalloonTip(3000, "CordShelf", string.Format(Loc.L(
                    "There is no text on the clipboard. Copy some text, then press {0}.",
                    "No hay texto en el portapapeles. Copia un texto y pulsa {0}.",
                    "剪贴板里没有文字。先复制一段文字，再按 {0}。"), key != null ? key.ToString() : Loc.L("the shortcut", "el atajo", "快捷键")),
                    Forms.ToolTipIcon.Info);
                return;
            }
            // The same text again just shows the note already there.
            var same = line.Items.FirstOrDefault(i => !i.Falling && i.IsNote && Notes.Read(i.Path) == text);
            if (same != null)
            {
                ShowLine(null);
                return;
            }
            try
            {
                pendingScreen = Screens.UnderPointer();
                line.Hang(Notes.Create(text));
            }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
        }

        /// The capture this one is a second copy of, if any: taken within a
        /// few seconds, one caught from the clipboard and the other saved by
        /// Windows, with the same picture. Two captures from the same source
        /// are always two captures, however alike.
        string TwinOf(string path)
        {
            var now = DateTime.UtcNow;
            recent.RemoveAll(r => (now - r.Key).TotalSeconds > 4);
            bool caught = Line.InInbox(path);
            var twin = recent.Select(r => r.Value)
                             .FirstOrDefault(p => Line.InInbox(p) != caught && File.Exists(p) && Thumbnails.SamePicture(p, path));
            if (twin == null) recent.Add(new KeyValuePair<DateTime, string>(now, path));
            return twin;
        }

        // A browser can read the dropped path long after the drop event.
        // Preserve the first path shown to the user. Only discard a *new*,
        // unseen clipboard duplicate when Windows got there first.
        void FoldTwins(string path, string twin)
        {
            if (!Line.InInbox(path)) return;
            string copy = path;
            string saved = twin;
            try { File.Delete(copy); }
            catch (Exception) { }
            recent.RemoveAll(r => r.Value == copy);
            if (!recent.Any(r => r.Value == saved)) recent.Add(new KeyValuePair<DateTime, string>(DateTime.UtcNow, saved));
        }

        // The capture flying to the line

        /// A new screenshot lifts off from where it was taken and flies to its
        /// place on the line. Without a known capture area it simply drops in.
        void HangCapture(string path, Rect? from)
        {
            string twin;
            try { twin = TwinOf(path); }
            catch (Exception) { twin = null; }
            Trace.Write("capture " + path + " twin=" + twin);
            if (twin != null)
            {
                FoldTwins(path, twin);
                return;
            }
            if (from.HasValue)
            {
                var r = from.Value;
                pendingScreen = Forms.Screen.FromPoint(new System.Drawing.Point(
                    (int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)));
            }
            if (pendingScreen == null) pendingScreen = Screens.UnderPointer();
            if (!Settings.Get("fullMotion")) from = null;
            Guid id = line.Hang(path, false, from.HasValue);
            if (id == Guid.Empty) pendingScreen = null;
            if (id == Guid.Empty || !from.HasValue) return;
            // Let the line come down and lay out before measuring the landing spot.
            After(0.03, delegate { Fly(id, from.Value); });
        }

        void Fly(Guid id, Rect from)
        {
            var item = line.Find(id);
            var to = panel.CardFrame(id);
            if (!line.Revealed || item == null || !to.HasValue)
            {
                line.Land(id);
                return;
            }
            int pixels = (int)Math.Max(from.Width, from.Height);
            var image = Thumbnails.Load(item.Path, Math.Min(3000, Math.Max(400, pixels)));
            if (image == null) { line.Land(id); return; }
            Flight.Fly(image, from, to.Value, item.Tilt, panel.Screen, delegate { line.Land(id); });
        }

        /// A discarded card falls over the whole screen, from where it hangs.
        void Fall(Pegged item)
        {
            if (!line.Revealed || item.Flying || !Settings.Get("fullMotion")) return;
            var card = panel.CardFrame(item.Id);
            if (!card.HasValue) return;
            Flight.Fall(item.Thumb, card.Value, item.Tilt, panel.Screen);
        }

        // Showing and hiding

        void ItemsChanged()
        {
            panel.Sync();
            int live = line.LiveCount;
            bool arriving = live > lastLiveCount || (live > 0 && pendingScreen != null);
            lastLiveCount = live;
            if (arriving)
            {
                var display = pendingScreen ?? Screens.UnderPointer();
                pendingScreen = null;
                if (!FullScreen.IsActive(display)) ShowLine(display);
            }
            if (line.Revealed)
            {
                panel.Animate();
                TrackPointer();
                if (live == 0)
                {
                    preview.Hide();
                    line.HoverId = Guid.Empty;
                    panel.SetClickThrough(true);
                }
            }
        }

        void ShowLine(Forms.Screen screen)
        {
            panel.PlaceOnScreen(screen);
            UpdateCapacity();
            if (!line.Revealed)
            {
                line.SetActive(true);
                if (Settings.Get("lineHidden")) Settings.Set("lineHidden", false);
            }
            panel.Animate();
            panel.KeepOnTop();
            TrackPointer();
        }

        void TrackPointer()
        {
            // Even an empty line has a drop target and an Add button.
            mouseTimer.Interval = TimeSpan.FromMilliseconds(line.LiveCount == 0 ? 80 : 32);
            mouseTimer.Start();
        }

        // The registered keyboard shortcut is the only caller allowed to hide the strip.
        void Toggle()
        {
            if (Gestures.IsDragging || Gestures.MenuOpen) return;
            if (!line.Revealed) { ShowLine(null); return; }
            mouseTimer.Stop();
            panel.ArmFileDrop(false);
            preview.Hide();
            line.HoverId = Guid.Empty;
            panel.SetClickThrough(true);
            line.SetActive(false);
            panel.Animate();
            Settings.Set("lineHidden", true);
        }

        void Tick()
        {
            if (!line.Revealed) return;
            if (Gestures.IsDragging && (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0)
                panel.CancelSort();
            var mouse = Screens.Cursor();
            bool left = (Native.GetAsyncKeyState(Native.VK_LBUTTON) & 0x8000) != 0;
            panel.ArmFileDrop(left && panel.PixelBounds.Contains(mouse.X, mouse.Y) &&
                panel.ToLocal(mouse).Y <= LineWindow.DropHeight && line.PressedId == Guid.Empty &&
                !Gestures.IsDragging && !Gestures.MenuOpen);
            if (line.HoverId == Guid.Empty && line.PressedId == Guid.Empty && !Gestures.IsDragging &&
                !panel.PixelBounds.Contains(mouse.X, mouse.Y))
            {
                panel.SetClickThrough(true);
                return;
            }
            bool down = left ||
                        (Native.GetAsyncKeyState(Native.VK_RBUTTON) & 0x8000) != 0 ||
                        (Native.GetAsyncKeyState(Native.VK_MBUTTON) & 0x8000) != 0;
            UpdateMousePassThrough(mouse, DateTime.UtcNow, down);
        }

        void UpdateMousePassThrough(Native.POINT mouse, DateTime now, bool buttonDown)
        {
            if (Gestures.IsDragging || Gestures.MenuOpen)
            {
                preview.Hide();
                return;
            }
            Guid over = panel.PhotoAt(mouse);
            if (line.HoverId != over) { line.HoverId = over; panel.Animate(); }
            panel.SetClickThrough(!panel.DropArmed && over == Guid.Empty && line.PressedId == Guid.Empty && !panel.OnTools(mouse));
            if (over == Guid.Empty || buttonDown || line.PressedId != Guid.Empty)
                preview.Hide();
            else
            {
                // Notes and file references display their labels on the card itself.
                var item = line.Find(over);
                preview.Update(item != null && item.Kind == CardKind.Picture ? item : null, panel.HoverFrame(over), panel.Screen, now);
            }
        }

        void UpdateCapacity()
        {
            double usable = panel.DipWidth - 200;
            line.MaxItems = Math.Max(3, Math.Min(12, (int)(usable / Layout.Spacing)));
        }

        // Tray icon

        void SetUpTray()
        {
            tray.Icon = AppIcon.Tray(Screens.ScaleOf(Forms.Screen.PrimaryScreen));
            tray.Text = Loc.L("CordShelf · drag down to attach", "CordShelf · arrastra para adjuntar", "CordShelf 图绳 · 横拖排位，向下拖出上传");
            tray.Visible = true;
            if (!catcher.Holds(ClipboardCatcher.HotKeyId)) tray.ShowBalloonTip(4000, "CordShelf", Loc.L("Shortcut unavailable. Change it in the tray menu.", "Cambia el atajo en el menú.", "显隐快捷键被占用，请右键托盘图标修改。"), Forms.ToolTipIcon.Warning);
            var menu = new Forms.ContextMenuStrip();
            menu.Opening += delegate { BuildMenu(menu); };
            BuildMenu(menu);
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left && !line.Revealed) ShowLine(null); };
        }

        void BuildMenu(Forms.ContextMenuStrip menu)
        {
            menu.Items.Clear();
            Func<string, Action, Forms.ToolStripMenuItem> add = (title, action) =>
            {
                var item = new Forms.ToolStripMenuItem(title);
                item.Click += delegate { action(); };
                menu.Items.Add(item);
                return item;
            };

            int snipId = ClipboardCatcher.SnipKeyId, noteId = ClipboardCatcher.NoteKeyId;
            var snip = add(Loc.L("Take a screenshot", "Hacer una captura", "截图"), Snip);
            if (catcher.Holds(snipId)) snip.ShortcutKeyDisplayString = catcher.KeyOf(snipId).ToString();
            var note = add(Loc.L("Hang copied text as a note", "Colgar el texto copiado como nota", "把复制的文字挂成便签"), HangNote);
            if (catcher.Holds(noteId)) note.ShortcutKeyDisplayString = catcher.KeyOf(noteId).ToString();
            add(LineWindow.FilesTitle, () => panel.PickFiles(false));
            add(LineWindow.FolderTitle, () => panel.PickFiles(true));
            add(LineWindow.PasteTitle, panel.PasteFiles);
            Func<int, string> keyText = id => catcher.KeyOf(id) == null ? Loc.L("none", "ninguno", "未设置")
                : catcher.Holds(id) ? catcher.KeyOf(id).ToString()
                : catcher.KeyOf(id) + Loc.L(" (in use by another app)", " (en uso por otra aplicación)", "（被其他程序占用）");
            string lineTitle = Loc.L("Show/hide shortcut", "Atajo para mostrar u ocultar", "绳子显隐快捷键");
            add(lineTitle + "  " + keyText(ClipboardCatcher.HotKeyId) + "…", () => ChangeKey(ClipboardCatcher.HotKeyId, "lineKey", lineTitle));
            string snipTitle = Loc.L("Screenshot shortcut", "Atajo de captura", "截图快捷键");
            string noteTitle = Loc.L("Note shortcut", "Atajo de nota", "便签快捷键");
            add(snipTitle + Loc.L(": ", ": ", "：") + keyText(snipId) + "…", () => ChangeKey(snipId, "snipKey", snipTitle));
            add(noteTitle + Loc.L(": ", ": ", "：") + keyText(noteId) + "…", () => ChangeKey(noteId, "noteKey", noteTitle));

            add(Loc.L("Recycle pictures on line…", "Reciclar imágenes colgadas…", "回收绳上图片…"), line.RecycleVisible).Enabled = line.HangingPictures().Length > 0;
            add(Loc.L("Take everything down", "Descolgar todo", "全部取下"), line.Clear).Enabled = line.LiveCount > 0;

            var catching = add(Loc.L("Handle screenshots", "Encargarse de las capturas", "接管截图"),
                               () => SetCatching(!CatchClipboard));
            catching.Checked = CatchClipboard;
            catching.ToolTipText = Loc.L("Screenshots from Win+Shift+S and PrtScn hang instantly and skip the Desktop",
                                         "Las capturas de Win+Mayús+S e ImprPant se cuelgan al instante",
                                         "将剪贴板中的纯图片保存到本机并挂在绳上");

            add(Loc.L("Open screenshots folder", "Abrir carpeta de capturas", "打开截图文件夹"), () =>
            {
                string folder = CatchClipboard ? Line.InboxFolder : watcher.Folder;
                Directory.CreateDirectory(folder);
                Process.Start("explorer.exe", "\"" + folder + "\"");
            });

            menu.Items.Add(new Forms.ToolStripSeparator());
            add(Loc.L("Sounds", "Sonidos", "音效"), () => line.SoundOn = !line.SoundOn).Checked = line.SoundOn;
            add(Loc.L("Full-screen flight effects", "Animaciones a pantalla completa", "全屏飞入和掉落动画"),
                () => Settings.Set("fullMotion", !Settings.Get("fullMotion"))).Checked = Settings.Get("fullMotion");
            add(Loc.L("Open at login", "Abrir al iniciar sesión", "开机启动"), () =>
            {
                try { Settings.OpensAtLogin = !Settings.OpensAtLogin; }
                catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
            }).Checked = Settings.OpensAtLogin;

            menu.Items.Add(new Forms.ToolStripSeparator());
            add(Loc.L("Quit CordShelf", "Salir de CordShelf", "退出 CordShelf"), () => Application.Current.Shutdown());
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first, previousFree;
            // Older binaries share the three global shortcuts.
            using (var mutex = new Mutex(true, @"Local\CordShelf.SingleInstance", out first))
            using (var previous = new Mutex(true, @"Local\ClipCord.SingleInstance", out previousFree))
            {
                if (!first || !previousFree) return;
                Screens.Init();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                // A slip in one gesture should not take the line down with it.
                app.DispatcherUnhandledException += (s, e) => { Log(e.Exception); e.Handled = true; };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log(e.ExceptionObject as Exception);
                Controller controller = null;
                app.Startup += delegate { controller = new Controller(); };
                app.Exit += delegate { if (controller != null) controller.Shutdown(); };
                app.Run();
            }
        }

        static void Log(Exception e)
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.AppendAllText(Path.Combine(Settings.Dir, "error.log"), DateTime.Now.ToString("s") + " " + e + Environment.NewLine);
            }
            catch (Exception) { }
        }
    }
}
