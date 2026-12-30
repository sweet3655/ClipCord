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
        readonly CaptureRouter captures;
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

            captures = new CaptureRouter(line, HangCapture);
            catcher = new ClipboardCatcher(Capture, Toggle, Snip, HangNote) { Enabled = CatchClipboard };
            captures.Attach(catcher);
            captures.UnverifiedFiles = delegate {
                if (!shuttingDown) tray.ShowBalloonTip(4000, "CordShelf", Loc.L(
                    "Unverified screenshots were left in the Screenshots folder. Drag them onto the line if needed.",
                    "Las capturas sin verificar siguen en la carpeta de capturas. Puedes arrastrarlas al cordel.",
                    "取消标注时有截图无法核对，已保留在系统截图文件夹。如需使用，可手动拖到绳上。"), Forms.ToolTipIcon.Info);
            };
            captures.SourceLost = delegate {
                if (!shuttingDown) tray.ShowBalloonTip(5000, "CordShelf", String.Format(Loc.L(
                    "Capture source unverified. Automatic capture paused for {0} seconds. You can retry the markup shortcut now.",
                    "Origen sin verificar. Captura automática en pausa durante {0} segundos. Puedes repetir el atajo de edición ahora.",
                    "无法核实截图来源，已暂停自动挂图 {0} 秒。可立即按标注快捷键重试。"), CaptureRouter.PairSeconds), Forms.ToolTipIcon.Info);
            };
            LoadKey(ClipboardCatcher.HotKeyId, "lineKey", Shortcut.Toggle);
            LoadKey(ClipboardCatcher.SnipKeyId, "snipKey", Shortcut.DefaultSnip);
            LoadKey(ClipboardCatcher.NoteKeyId, "noteKey", Shortcut.DefaultNote);
            SetUpTray();


            line.OnFall = Fall;
            line.BeforeAdd = delegate {
                if (pendingScreen == null) pendingScreen = Screens.UnderPointer();
                if (pendingScreen != null)
                    line.MaxItems = Capacity(pendingScreen.WorkingArea.Width / Screens.ScaleOf(pendingScreen));
            };
            line.Changed += ItemsChanged;
            panel.Sync();
            lastLiveCount = line.LiveCount;

            mouseTimer.Tick += delegate { Tick(); };

            displayChanged = delegate
            {
                if (panel.Dispatcher.HasShutdownStarted) return;
                panel.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (shuttingDown) return;
                    preview.Hide();
                    UpdateTrayIcon();
                    panel.PlaceOnScreen(Forms.Screen.AllScreens.FirstOrDefault(s => panel.Screen != null && s.DeviceName == panel.Screen.DeviceName));
                    UpdateCapacity();
                    if (line.Revealed) panel.Animate();
                }));
            };

            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += displayChanged;
            if (!Settings.Get("catchOffered")) After(1.2, OfferCatching);

            if (!Settings.Get("lineHidden") && panel.Screen != null) ShowLine(panel.Screen);
            StartWatcher();
        }

        static void After(double seconds, Action action)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += delegate { t.Stop(); action(); };
            t.Start();
        }

        readonly EventHandler displayChanged;
        bool shuttingDown;
        public void Shutdown()
        {
            shuttingDown = true;
            if (!line.FlushPending()) Trace.Write("Card changes could not be saved on exit.");
            if (!Settings.FlushSettings()) Trace.Write("Settings could not be saved on exit.");
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= displayChanged;
            mouseTimer.Stop();
            Gestures.Interacting -= preview.Hide;
            preview.Close();

            catcher.Dispose();
            Sounds.Shutdown();
            if (watcher != null) watcher.Stop();
            tray.Visible = false;
            var icon = tray.Icon;
            tray.Dispose();
            if (icon != null) icon.Dispose();
        }

        // Catching screenshots

        void StartWatcher()
        {
            if (watcher != null) watcher.Stop();
            watcher = new ScreenshotWatcher(Native.ScreenshotsFolder(), path =>
            {
                // Win+PrtScn captures the whole screen, so it can fly up from there.
                var size = Thumbnails.PixelSizeOf(path);
                return captures.Accept(path, CaptureArea.Guess((int)size.Width, (int)size.Height, Native.GetForegroundWindow(), false), false);
            }, line.Prune);
            captures.Attach(watcher);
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
            if (Gestures.MenuOpen || Gestures.IsDragging || !captures.Arm()) return;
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
            if (!edit) { captures.Accept(path, from, true); return; }
            var original = Thumbnails.Load(path, 0);
            Guid session = Guid.Empty;
            try
            {
                session = captures.BeginEdit(original);
                if (session == Guid.Empty) return;
                EditCapture(path, from, original);
            }
            finally
            {
                captures.EndEdit(session);
                ImageLifetime.Retire(original, true);
            }
        }

        void EditCapture(string path, Rect? from, BitmapSource original)
        {
            if (Gestures.MenuOpen)
            {
                tray.ShowBalloonTip(3000, "CordShelf", Loc.L("Editor busy. Capture saved at ",
                    "Editor ocupado. Captura guardada en ", "窗口正在使用中，截图保留在 ") + path, Forms.ToolTipIcon.Info);
                return;
            }
            if (original == null)
            {
                tray.ShowBalloonTip(4000, "CordShelf", Loc.L("Cannot open capture. File kept: ",
                    "No se pudo abrir. Archivo conservado: ", "无法打开截图，文件已保留在 ") + path, Forms.ToolTipIcon.Warning);
                return;
            }
            if (Gestures.Modal(() => ImageEditor.Edit(original, delegate { return path; })))
            {
                HangCapture(path, from);
            }
            else
            {
                // Cancellation is not permission to delete or share an unedited capture.
                tray.ShowBalloonTip(3000, "CordShelf", Loc.L("Editing cancelled. Original kept: ",
                    "Edición cancelada. Original conservado: ", "已取消标注，原图保留在 ") + path, Forms.ToolTipIcon.Info);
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
            if (Gestures.MenuOpen || Gestures.IsDragging) return;
            var before = catcher.KeyOf(id);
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
            catcher.SuspendKey(id);
            try { Gestures.Modal(() => dialog.ShowDialog() == true); }
            finally { if (!dialog.Applied) catcher.SetKey(id, before); }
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
            var same = line.Items.FirstOrDefault(i => !i.Falling && i.IsNote && Notes.SameText(i.Path, text));
            if (same != null)
            {
                var screen = Screens.UnderPointer();
                if (screen != null && !FullScreen.IsActive(screen)) ShowLine(screen);
                return;
            }
            try
            {
                pendingScreen = Screens.UnderPointer();
                line.Hang(Notes.Create(text));
            }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
            finally { pendingScreen = null; }
        }

        // Only the edited export goes straight here. Ordinary arrivals are
        // routed through CaptureRouter before becoming draggable.
        Guid HangCapture(string path, Rect? from)
        {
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
            if (id == Guid.Empty || !from.HasValue) return id;
            // Let the line come down and lay out before measuring the landing spot.
            After(0.03, delegate { Fly(id, from.Value); });
            return id;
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
                if (display != null && !FullScreen.IsActive(display)) ShowLine(display);
            }
            if (line.Revealed)
            {
                panel.Animate();
                TrackPointer();
                if (live == 0)
                {
                    preview.Hide();
                    line.HoverId = Guid.Empty;
                    if (!panel.EditingZone) panel.SetClickThrough(true);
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
            // Continue detecting knot hover on an empty line.
            mouseTimer.Interval = TimeSpan.FromMilliseconds(line.LiveCount == 0 ? 80 : 32);
            mouseTimer.Start();
        }

        // The registered keyboard shortcut is the only caller allowed to hide the strip.
        void Toggle()
        {
            if (Gestures.IsDragging || Gestures.MenuOpen) return;
            if (!line.Revealed) { ShowLine(null); return; }
            mouseTimer.Stop();
            panel.CancelPress();
            panel.CancelKnot();
            panel.EndZoneEdit(false);
            panel.CloseTools();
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
            if (Gestures.MenuOpen) { preview.Hide(); return; }
            if (panel.KnotPressed)
            {
                preview.Hide();
                if ((Native.GetAsyncKeyState(0x1B) & 0x8000) != 0) panel.CancelKnot();
                return;
            }
            if (Gestures.IsDragging && (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0)
                panel.CancelSort();
            var mouse = Screens.Cursor();
            if (panel.EditingZone)
            {
                preview.Hide();
                if ((Native.GetAsyncKeyState(0x1B) & 0x8000) != 0) panel.EndZoneEdit(false);
                return;
            }
            bool left = (Native.GetAsyncKeyState(Native.VK_LBUTTON) & 0x8000) != 0;
            if (!left) panel.RejectedDrag = false;
            // A captured action or swatch owns this press through mouse-up.
            if (System.Windows.Input.Mouse.Captured != null && line.PressedId == Guid.Empty && !Gestures.IsDragging)
            {
                preview.Hide();
                return;
            }
            if (left && line.PressedId == Guid.Empty && !Gestures.IsDragging && !Gestures.MenuOpen &&
                System.Windows.Input.Mouse.Captured == null)
            {
                preview.Hide();
                if (line.HoverId != Guid.Empty) { line.HoverId = Guid.Empty; panel.Animate(); }
                panel.TrackDrop(panel.ToLocal(mouse));
                return;
            }
            panel.ArmFileDrop(false);
            if (!Gestures.IsDragging && !Gestures.MenuOpen && line.PressedId == Guid.Empty &&
                panel.HoverTools(panel.ToLocal(mouse), DateTime.UtcNow))
            {
                preview.Hide();
                if (line.HoverId != Guid.Empty) { line.HoverId = Guid.Empty; panel.Animate(); }
                panel.SetClickThrough(false);
                return;
            }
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
            panel.SetClickThrough(!panel.DropArmed && over == Guid.Empty && line.PressedId == Guid.Empty);
            if (over == Guid.Empty || buttonDown || line.PressedId != Guid.Empty)
                preview.Hide();
            else
            {
                // Notes and file references display their labels on the card itself.
                var item = line.Find(over);
                preview.Update(item != null && item.Kind == CardKind.Picture ? item : null, panel.HoverFrame(over), panel.Screen, now);
            }
        }

        internal static int Capacity(double width)
        {
            return Math.Max(3, Math.Min(12, (int)((width - 200) / Layout.Spacing)));
        }

        void UpdateCapacity() { line.MaxItems = Capacity(panel.DipWidth); }

        void UpdateTrayIcon()
        {
            var old = tray.Icon;
            tray.Icon = AppIcon.Tray(Screens.ScaleOf(Forms.Screen.PrimaryScreen));
            if (old != null) old.Dispose();
        }

        // Tray icon

        void SetUpTray()
        {
            UpdateTrayIcon();
            tray.Text = Loc.L("CordShelf · drag down to attach", "CordShelf · arrastra para adjuntar", "CordShelf 图绳 · 横拖排位，向下拖出上传");
            tray.Visible = true;
            if (!catcher.Holds(ClipboardCatcher.HotKeyId)) tray.ShowBalloonTip(4000, "CordShelf", Loc.L("Shortcut unavailable. Change it in the tray menu.", "Cambia el atajo en el menú.", "显隐快捷键被占用，请右键托盘图标修改。"), Forms.ToolTipIcon.Warning);
            var menu = new Forms.ContextMenuStrip();
            menu.Opening += (s,e) => { if (Gestures.MenuOpen || Gestures.IsDragging) e.Cancel = true; else BuildMenu(menu); };
            menu.Opened += delegate { Gestures.MenuOpen = true; preview.Hide(); };
            menu.Closed += delegate { Gestures.MenuOpen = false; };
            BuildMenu(menu);
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left && !line.Revealed) ShowLine(null); };
        }

        void OpenFolder(string path, bool create)
        {
            try
            {
                if (create) Directory.CreateDirectory(path);
                else if (!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
                using (Process.Start("explorer.exe", "\"" + path + "\"")) { }
            }
            catch (Exception ex)
            {
                Trace.Write(ex.Message);
                tray.ShowBalloonTip(4000, "CordShelf", Loc.L("Cannot open folder", "No se pudo abrir la carpeta",
                    "无法打开文件夹") + Environment.NewLine + path, Forms.ToolTipIcon.Warning);
            }
        }

        void BuildMenu(Forms.ContextMenuStrip menu)
        {
            while (menu.Items.Count > 0) menu.Items[0].Dispose();
            Func<string, Action, Forms.ToolStripMenuItem> add = (title, action) =>
            {
                var item = new Forms.ToolStripMenuItem(title);
                item.Click += delegate { menu.Close(); action(); };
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
            add(LineWindow.EditTitle, delegate { ShowLine(null); panel.BeginZoneEdit(); });
            Func<int, string> keyText = id => catcher.KeyOf(id) == null ? Loc.L("none", "ninguno", "未设置")
                : catcher.Holds(id) ? catcher.KeyOf(id).ToString()
                : catcher.KeyOf(id) + Loc.L(" (in use by another app)", " (en uso por otra aplicación)", "（被其他程序占用）");
            string lineTitle = Loc.L("Show/hide shortcut", "Atajo para mostrar u ocultar", "绳子显隐快捷键");
            add(lineTitle + "  " + keyText(ClipboardCatcher.HotKeyId) + "…", () => ChangeKey(ClipboardCatcher.HotKeyId, "lineKey", lineTitle));
            string snipTitle = Loc.L("Screenshot shortcut", "Atajo de captura", "截图快捷键");
            string noteTitle = Loc.L("Note shortcut", "Atajo de nota", "便签快捷键");
            add(snipTitle + Loc.L(": ", ": ", "：") + keyText(snipId) + "…", () => ChangeKey(snipId, "snipKey", snipTitle));
            add(noteTitle + Loc.L(": ", ": ", "：") + keyText(noteId) + "…", () => ChangeKey(noteId, "noteKey", noteTitle));

            add(line.HasSelection ? Loc.L("Recycle selected screenshots…","Reciclar selección…","回收所选截图…") :
                Loc.L("Recycle pictures on line…", "Reciclar imágenes colgadas…", "回收绳上图片…"),
                line.RecycleVisible).Enabled = line.BatchPictures(line.HasSelection).Length > 0;
            if (line.HasSelection) add(LineWindow.ClearSelectionTitle, line.ClearSelection);
            add(Loc.L("Take everything down", "Descolgar todo", "全部取下"), line.Clear).Enabled = line.CanClear;

            var catching = add(Loc.L("Handle screenshots", "Encargarse de las capturas", "接管截图"),
                               () => SetCatching(!CatchClipboard));
            catching.Checked = CatchClipboard;
            catching.ToolTipText = Loc.L("Screenshots from Win+Shift+S and PrtScn hang instantly and skip the Desktop",
                                         "Las capturas de Win+Mayús+S e ImprPant se cuelgan al instante",
                                         "将剪贴板中的纯图片保存到本机并挂在绳上");

            string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "ClipCord");
            if (File.Exists(Path.Combine(legacy, "ClipCord.exe")) || File.Exists(Path.Combine(legacy, "Uninstall.exe")))
            {
                var openLegacy = add(Loc.L("Open ClipCord folder", "Abrir carpeta de ClipCord", "打开旧版 ClipCord 文件夹"),
                    () => OpenFolder(legacy, false));
                openLegacy.ToolTipText = Loc.L("Quit CordShelf before running Uninstall.exe",
                    "Sal de CordShelf antes de ejecutar Uninstall.exe", "如需手动卸载，请先退出 CordShelf，再运行旧版 Uninstall.exe");
            }

            add(Loc.L("Open screenshots folder", "Abrir carpeta de capturas", "打开截图文件夹"), () =>
            {
                string folder = CatchClipboard ? Line.InboxFolder : watcher.Folder;
                OpenFolder(folder, true);
            });

            menu.Items.Add(new Forms.ToolStripSeparator());
            add(Loc.L("Sounds", "Sonidos", "音效"), () => line.SoundOn = !line.SoundOn).Checked = line.SoundOn;
            add(Loc.L("Full-screen flight effects", "Animaciones a pantalla completa", "全屏飞入和掉落动画"),
                () => Settings.Set("fullMotion", !Settings.Get("fullMotion"))).Checked = Settings.Get("fullMotion");
            add(Loc.L("Open at login", "Abrir al iniciar sesión", "开机启动"), () =>
            {
                try { Settings.OpensAtLogin = !Settings.OpensAtLogin; }
                catch (InvalidOperationException ex) { tray.ShowBalloonTip(4000, "CordShelf", ex.Message, Forms.ToolTipIcon.Warning); }
                catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
            }).Checked = Settings.OpensAtLogin;

            menu.Items.Add(new Forms.ToolStripSeparator());
            add(Loc.L("Quit CordShelf", "Salir de CordShelf", "退出 CordShelf"), delegate {
                bool cardsSaved = line.FlushPending(), settingsSaved = Settings.FlushSettings();
                if ((!cardsSaved || !settingsSaved) && Prompts.Show(panel, Loc.L(
                    "Some settings or cards could not be saved. Quit anyway?",
                    "No se pudieron guardar algunos ajustes o tarjetas. ¿Salir de todos modos?",
                    "部分设置或卡片更改尚未保存，退出后可能恢复旧记录。仍要退出吗？"),
                    "CordShelf", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return;
                Application.Current.Shutdown();
            });
        }
    }

    static class Program
    {
        static Mutex ReserveLegacyShortcuts()
        {
            while (true)
            {
                bool created;
                var previous = new Mutex(true, @"Local\ClipCord.SingleInstance", out created);
                if (created) return previous;
                // Release our handle before retrying so the old mutex can disappear.
                previous.Dispose();
                string message = Loc.L(
                    "Save your work and quit ClipCord from the tray, then click Retry.",
                    "Guarda tu trabajo, sal de ClipCord desde la bandeja y pulsa Reintentar.",
                    "旧版 ClipCord 正在运行。请保存标注，右键托盘图标退出旧版，再点「重试」。");
                if (Forms.MessageBox.Show(message, "CordShelf", Forms.MessageBoxButtons.RetryCancel,
                    Forms.MessageBoxIcon.Information) != Forms.DialogResult.Retry) return null;
            }
        }

        [STAThread]
        static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, @"Local\CordShelf.SingleInstance", out first))
            using (var previous = first ? ReserveLegacyShortcuts() : null)
            {
                if (previous == null) return;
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
