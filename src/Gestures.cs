using System;
using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace CordShelf
{
    /// Horizontal movement sorts on the line. Dragging away hands a real file to Windows.
    static class Gestures
    {
        public static bool IsDragging;
        public static bool MenuOpen;

        internal static bool Modal(Func<bool> show)
        {
            if (MenuOpen) return false;
            MenuOpen = true;
            try { NotifyInteracting(); return show(); }
            finally { MenuOpen = false; }
        }
        /// Dismiss passive previews before any click, menu or drag starts.
        public static event Action Interacting;

        /// For controls outside a card's frame, such as its buttons.
        public static void NotifyInteracting()
        {
            if (Interacting != null) Interacting();
        }

        /// How long you hold before the editor opens. Long enough not to fire
        /// on a slow click, short enough to feel deliberate.
        const double HoldSeconds = 0.45;

        internal static bool ControlOnly(bool ctrl, bool alt) { return ctrl && !alt; }

        public static void Attach(FrameworkElement target, CardView card, Line line)
        {
            Point? down = null;
            LineWindow panel = null;
            bool startedDrag = false, didLongPress = false;
            bool crossDown = false;
            var hold = new DispatcherTimer { Interval = TimeSpan.FromSeconds(HoldSeconds) };
            Guid id = card.Item.Id;

            target.PreviewMouseDown += delegate
            {
                if (Interacting != null) Interacting();
            };

            Action endPress = delegate
            {
                hold.Stop();
                if (line.PressedId == id) line.PressedId = Guid.Empty;
            };

            hold.Tick += delegate
            {
                hold.Stop();
                if (down == null || startedDrag || !line.Revealed || !target.IsMouseCaptured) return;
                didLongPress = true;
                endPress();
                line.Markup(id);
            };

            target.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (MenuOpen || IsDragging) return;
                crossDown = false;
                if (card.Item.Kind == CardKind.Picture && ControlOnly(
                    (Native.GetAsyncKeyState(0x11) & 0x8000) != 0, (Native.GetAsyncKeyState(0x12) & 0x8000) != 0))
                {
                    down = null;
                    if (e.ClickCount % 2 == 1) line.TogglePicture(id);
                    return;
                }
                crossDown = card.InCross(e.GetPosition(target));
                if (!crossDown && e.ClickCount == 2)
                {
                    down = null;
                    endPress();
                    line.Open(id);
                    return;
                }
                panel = Window.GetWindow(target) as LineWindow;
                if (panel == null) return;
                down = panel.ToLocal(Screens.Cursor());
                startedDrag = false;
                didLongPress = false;
                line.PressedId = id;
                if (!crossDown && card.Item.IsNote) hold.Start();
                if (!target.CaptureMouse()) { down = null; endPress(); }
            };

            Action<bool> endSort = commit =>
            {
                if (!startedDrag) return;
                startedDrag = false;
                panel.EndSort(id, commit);
                IsDragging = false;
            };

            target.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (down == null || didLongPress || e.LeftButton != MouseButtonState.Pressed) return;
                var p = panel.ToLocal(Screens.Cursor());
                if (!startedDrag && (p - down.Value).Length < 5) return;
                endPress();
                if (DragRoute.SortHere(down.Value, p, panel.DipWidth))
                {
                    startedDrag = true;
                    IsDragging = true;
                    panel.PreviewSort(id, p.X);
                    return;
                }

                // Returning from the nested OLE message loop must never turn a
                // cancelled drag into a click, a copy, or an accidental reorder.
                down = null;
                endSort(false);
                target.ReleaseMouseCapture();
                Drag(target, card, line, panel);
            };

            target.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                bool click = down != null && !startedDrag && !didLongPress;
                bool discard = click && crossDown && !MenuOpen && !IsDragging &&
                    card.InCross(e.GetPosition(target)) && (panel.ToLocal(Screens.Cursor()) - down.Value).Length < 5;
                bool copy = click && !crossDown;
                bool commit = startedDrag && down != null &&
                    DragRoute.SortHere(down.Value, panel.ToLocal(Screens.Cursor()), panel.DipWidth) &&
                    (Native.GetAsyncKeyState(0x1B) & 0x8000) == 0;
                down = null;
                endPress();
                endSort(commit);
                target.ReleaseMouseCapture();
                if (discard) line.Cross(id);
                else if (copy) line.Copy(id);
                didLongPress = false;
            };

            target.LostMouseCapture += delegate
            {
                down = null;
                endPress();
                endSort(false);
            };

            target.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                ShowMenu(target, line, id);
            };
        }

        static void Drag(FrameworkElement source, CardView card, Line line, LineWindow panel)
        {
            Guid id = card.Item.Id;
            string path = card.Item.Path;
            if (!card.Item.Exists) { line.Prune(); return; }

            DataObject data;
            try { data = DragRoute.FilePayload(path); }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); return; }

            // Windows draws no preview for a plain file drag, so a ghost of
            // the photo follows the pointer. It ignores the mouse, so drop
            // targets underneath still see the drag.
            if (card.Item.Thumb == null || card.Item.Falling) return;
            var ghost = new DragGhost(card.Item.Thumb);
            ghost.MoveToCursor();
            ghost.Show();
            GiveFeedbackEventHandler feedback = delegate { ghost.MoveToCursor(); };
            // Feedback only arrives while the pointer is over a drop target;
            // a timer keeps the ghost with the pointer everywhere else.
            var follow = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
            follow.Tick += delegate { ghost.MoveToCursor(); };
            follow.Start();
            Trace.Write("drag start " + path);
            source.GiveFeedback += feedback;

            IsDragging = true;
            line.DraggingId = id;
            DragDropEffects result = DragDropEffects.None;
            try
            {
                panel.ExternalDrag(true);
                result = DragDrop.DoDragDrop(source, data, DragRoute.Effects);
            }
            catch (Exception ex) { Trace.Write(ex.Message); System.Media.SystemSounds.Beep.Play(); }
            finally
            {
                panel.ExternalDrag(false);
                source.GiveFeedback -= feedback;
                follow.Stop();
                ghost.Close();
                IsDragging = false;
                line.DraggingId = Guid.Empty;
            }

            Trace.Write("drag end " + result + " exists=" + card.Item.Exists);
            line.Prune();
        }

        internal static ContextMenu BuildMenu(Line line, Guid id)
        {
            var card = line.Find(id);
            if (card == null || card.Falling) return null;
            var menu = new ContextMenu();
            Action<string, Action> add = (title, action) =>
            {
                var item = new MenuItem { Header = title };
                item.Click += delegate { action(); };
                menu.Items.Add(item);
            };
            // Folder cards are shortcuts. Keep their actions separate from
            // the image menu, including any future deletion commands.
            if (card.Kind == CardKind.Folder)
            {
                add(Loc.L("Open in File Explorer", "Abrir en el Explorador", "在资源管理器中打开"), () => line.Open(id));
                add(Loc.L("Take down", "Descolgar", "取下"), () => line.Drop(id));
                return menu;
            }
            if (card.Kind == CardKind.File)
            {
                add(Loc.L("Copy path", "Copiar ruta", "复制路径"), () => line.CopyPath(id));
                add(Loc.L("Copy file", "Copiar archivo", "复制文件"), () => line.CopyFile(id));
            }
            else
            {
                add(Loc.L("Copy", "Copiar", "复制"), () => line.Copy(id));
                if (!card.IsNote)
                {
                    add(Loc.L("Copy file path", "Copiar ruta", "复制文件路径（上传对话框）"), () => line.CopyPath(id));
                    add(Loc.L("Pin on screen", "Fijar en pantalla", "置顶贴图"), () => PinnedPhoto.ShowPhoto(line, id));
                }
                add(Loc.L("Open", "Abrir", "打开"), () => line.Open(id));
                add(Loc.L("Edit", "Editar", "编辑"), () => line.Markup(id));
            }
            add(Loc.L("Show in Explorer", "Mostrar en el Explorador", "在资源管理器中显示"), () => line.Reveal(id));
            bool inInbox = line.IsOwn(id);
            if (line.CanSaveToDesktop(id)) add(Loc.L("Save to Desktop", "Guardar en el Escritorio", "保存到桌面"), () => line.SaveToDesktop(id));
            menu.Items.Add(new Separator());
            if (inInbox)
            {
                add(Loc.L("Discard", "Descartar", "丢弃"), () => line.Discard(id));
            }
            else
            {
                add(Loc.L("Take down", "Descolgar", "取下"), () => line.Discard(id));
                if (!card.IsReference)
                    add(Loc.L("Move to Recycle Bin…", "Mover a la Papelera…", "移到回收站…"), delegate {
                        // A WPF menu may raise Click before Closed releases MenuOpen.
                        if (!menu.IsOpen && !MenuOpen) line.RecycleOne(id);
                        else menu.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
                            new Action(() => line.RecycleOne(id)));
                    });
            }

            return menu;
        }

        static void ShowMenu(FrameworkElement target, Line line, Guid id)
        {
            if (MenuOpen || IsDragging) return;
            var menu = BuildMenu(line, id);
            if (menu == null) return;
            // The line never takes focus; the menu needs it to close when you
            // click elsewhere.
            var src = PresentationSource.FromVisual(target) as HwndSource;
            menu.PlacementTarget = target;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            OpenMenu(menu, target, src == null ? IntPtr.Zero : src.Handle);
        }

        internal static void OpenMenu(ContextMenu menu, FrameworkElement target, IntPtr handle)
        {
            if (MenuOpen || IsDragging || !target.IsLoaded) return;
            if (handle != IntPtr.Zero) Native.SetForegroundWindow(handle);
            RoutedEventHandler unload = delegate { menu.IsOpen = false; };
            bool released = false;
            Action release = delegate {
                if (released) return;
                released = true;
                target.Unloaded -= unload;
                MenuOpen = false;
            };
            menu.Closed += delegate { release(); };
            target.Unloaded += unload;
            MenuOpen = true;
            try { menu.IsOpen = true; }
            catch { release(); throw; }
            finally { if (!menu.IsOpen) release(); }
        }
    }

    /// The drag preview: the photo in its glass frame, slightly see-through.
    class DragGhost : ScreenWindow
    {
        readonly Size size;

        public DragGhost(System.Windows.Media.Imaging.BitmapSource thumb)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            var card = Frame.CardSize(thumb.PixelWidth, thumb.PixelHeight);
            size = new Size(card.Width * 0.9, card.Height * 0.9);
            var border = new Border
            {
                CornerRadius = new CornerRadius(Frame.Radius), Background = Frame.Glass(), Padding = new Thickness(Frame.Inset),
                BorderBrush = Frame.Edge(), BorderThickness = new Thickness(0.75), Opacity = 0.85,
                Child = new Image { Source = thumb, Stretch = Stretch.Uniform }
            };
            Content = border;
            SourceInitialized += delegate
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                Native.SetExStyle(hwnd, Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE, true);
            };
        }

        public void MoveToCursor()
        {
            var p = Screens.Cursor();
            // Sized for the screen under the pointer, so it changes size as it
            // crosses to a screen with another scale, the way windows do.
            double s = Screens.ScaleAt(new System.Drawing.Point(p.X, p.Y));
            int w = (int)Math.Ceiling(size.Width * s), h = (int)Math.Ceiling(size.Height * s);
            Place(new System.Drawing.Rectangle(p.X - w / 2, p.Y + (int)Math.Round(12 * s), w, h));
        }
    }
}
