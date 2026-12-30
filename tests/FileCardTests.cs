#if TEST_CORDSHELF
using System;
using System.IO;
using System.Linq;
using System.Collections.Specialized;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace CordShelf
{
    static class FileCardTests
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        static DragDropEffects Raise(UIElement target, DataObject data, RoutedEvent routedEvent, bool control = true, Point? position = null)
        {
            var args = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { data, DragDropKeyStates.LeftMouseButton | (control ? DragDropKeyStates.ControlKey : 0),
                    DragDropEffects.Copy | DragDropEffects.Move, target, position ?? new Point(30, 30) }, null);
            args.RoutedEvent = routedEvent;
            target.RaiseEvent(args);
            Check(args.Handled, "Incoming event not handled");
            return args.Effects;
        }

        static bool Transparent(LineWindow panel)
        {
            return (Native.GetWindowLong(panel.Handle, Native.GWL_EXSTYLE) & Native.WS_EX_TRANSPARENT) != 0;
        }

        static void Snapshot(LineWindow window, string file)
        {
            if (Environment.GetEnvironmentVariable("CORDSHELF_TEST_FRAMES") != "1") return;
            Pump(170);
            var v = (Canvas)window.Content;
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)window.DipWidth, 210, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            picture.Render(v);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
            using (var stream = File.Create(Path.Combine("build", file + ".png"))) png.Save(stream);
        }

        static void ZoneTests(LineWindow panel)
        {
            var center = panel.KnotPoint;
            double screen = panel.DipWidth;
            var other = new Point(65, 33);
            var now = DateTime.UtcNow;
            Check(Math.Abs(center.X - screen*.7) < .1 && panel.ZoneBounds.Width==220, "Default zone");
            Check(!panel.ToolsOpen && panel.HoverTools(center,now) && !panel.ToolsOpen, "Toolbar flashed");
            Check(panel.HoverTools(center, now.AddMilliseconds(190)) && panel.ToolsOpen, "Dwell did not open tools");
            Check(panel.HoverTools(new Point(center.X,center.Y+40),now.AddMilliseconds(220)), "Cannot enter toolbar");
            Snapshot(panel, "tools");
            panel.HoverTools(other,now.AddMilliseconds(250));
            panel.HoverTools(other,now.AddMilliseconds(600));
            Check(!panel.ToolsOpen,"Toolbar did not hide");
            Console.WriteLine("PASS hover delay, toolbar transit, automatic close without hiding the rope.");
            panel.BeginZoneEdit();
            var zone = (DropZone)typeof(LineWindow).GetField("zone",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);
            zone.Change(screen,zone.Bounds(screen),80,0);
            zone.Change(screen,zone.Bounds(screen),40,1);
            Check(zone.Width==300 && zone.Fraction>.7,"Resize and move");
            panel.EndZoneEdit(false);
            Check(panel.KnotPoint==center && panel.ZoneBounds.Width==220, "Cancel lost zone");
            panel.BeginZoneEdit();
            zone=(DropZone)typeof(LineWindow).GetField("zone",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);
            zone.Change(screen,zone.Bounds(screen),-58,-1);
            zone.Change(screen,zone.Bounds(screen),screen*.11,0);
            typeof(LineWindow).GetMethod("DrawEditor",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(panel,null);
            Snapshot(panel,"editor");
            panel.EndZoneEdit(true);
            var restored=DropZone.Read();
            Check(restored.Width==336 && Math.Abs(restored.Fraction-.81)<.001,"Zone settings not retained");
            restored.Change(850,restored.Bounds(850),-5000,0);
            Check(restored.Bounds(850).Left>=11.99, "Left clamp");
            restored.Change(850,restored.Bounds(850),5000,0);
            Check(restored.Bounds(850).Right<=838.01,"Right clamp");
            new DropZone().Save();
            panel.BeginZoneEdit(); panel.EndZoneEdit(false);
            Check(panel.KnotPoint==center && !panel.EditingZone,"Default zone not restored");
            Console.WriteLine("PASS move, both resize handles, cancel, save/reload, reset and narrow-screen bounds.");
            var down = new Point(center.X+6,center.Y);
            panel.StartKnot(down);
            panel.MoveKnot(new Point(down.X+SystemParameters.MinimumHorizontalDragDistance/2,down.Y+1));
            panel.FinishKnot(true,true);
            Check(panel.ToolsOpen && panel.KnotPoint==center,"Slight movement broke click");
            panel.StartKnot(down);
            panel.MoveKnot(new Point(down.X-120,down.Y+200));
            Check(Math.Abs(panel.KnotPoint.X-center.X+120)<.01 && panel.ZoneBounds.Width==220 &&
                !panel.DropArmed && !panel.DropHintVisible && !panel.ToolsOpen,"Knot drag moved or opened wrong control");
            Check(DropZone.Read().Fraction==.7,"Saved before release");
            panel.CancelKnot();
            Check(!panel.KnotPressed && panel.KnotPoint==center && DropZone.Read().Fraction==.7,"Cancel moved knot");
            var knot=(Border)typeof(LineWindow).GetField("knot",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);
            panel.SetClickThrough(false);
            knot.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left)
                { RoutedEvent=Mouse.MouseDownEvent });
            Check(panel.KnotPressed && knot.IsMouseCaptured,"Knot did not capture the pointer");
            panel.MoveKnot(new Point(-5000,0));
            knot.ReleaseMouseCapture();
            Check(!panel.KnotPressed && panel.KnotPoint==center && !panel.ToolsOpen,"Capture loss saved the move");
            Console.WriteLine("PASS routed left press and cancellation on lost mouse capture.");
            panel.RejectedDrag=false;
            panel.StartKnot(down);
            panel.MoveKnot(new Point(-5000,0));
            Check(panel.ZoneBounds.Left>=11.99,"Knot off left");
            panel.MoveKnot(new Point(5000,0));
            Check(panel.ZoneBounds.Right<=screen-11.99,"Knot off right");
            panel.MoveKnot(new Point(down.X-screen*.2,0));
            panel.FinishKnot(true,false);
            Check(Math.Abs(DropZone.Read().Fraction-.5)<.001 && !panel.ToolsOpen,"Drag release did not save");
            panel.HoverTools(panel.KnotPoint,now);
            panel.HoverTools(panel.KnotPoint,now.AddSeconds(1));
            Check(!panel.ToolsOpen,"Auto-open after drag");
            panel.HoverTools(other,now.AddSeconds(2));
            new DropZone().Save();
            panel.BeginZoneEdit(); panel.EndZoneEdit(false);
            Console.WriteLine("PASS knot click, jitter, offset, cancel, edge clamps, reversal, save on release and hover suppression.");
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid id,
                [MarshalAs(UnmanagedType.Interface)] out System.Runtime.InteropServices.ComTypes.IDataObject data);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, out IShellItem item);

        static DataObject ShellDrop(string path)
        {
            var iid = typeof(IShellItem).GUID;
            IShellItem item;
            SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out item);
            try
            {
                var handler = new Guid("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4");
                var dataId = typeof(System.Runtime.InteropServices.ComTypes.IDataObject).GUID;
                System.Runtime.InteropServices.ComTypes.IDataObject data;
                item.BindToHandler(IntPtr.Zero, ref handler, ref dataId, out data);
                return new DataObject(data);
            }
            finally { Marshal.ReleaseComObject(item); }
        }

        static void FilterTests(LineWindow panel, Canvas target, Point zone, string file)
        {
            foreach (var point in new[] {zone, new Point(zone.X-200,35), new Point(zone.X+75,40)})
            {
                panel.TrackDrop(point);
                Pump(100);
                Check(!panel.DropHintVisible, "A plain press showed a drop hint");
            }
            Console.WriteLine("PASS left-button polling inside and around the knot never shows a drop hint.");
            var invalid = new DataObject();
            invalid.SetData(DataFormats.FileDrop,new[]{file+".missing", "::{645FF040-5081-101B-9F08-00AA002F954E}"},false);
            foreach(var entry in new[] {
                new { Name="This PC", Data=ShellDrop("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}") },
                new { Name="Recycle Bin", Data=ShellDrop("::{645FF040-5081-101B-9F08-00AA002F954E}") },
                new { Name="invalid file list", Data=invalid } })
            {
                panel.RejectedDrag=false;
                panel.TrackDrop(zone);
                Check(!panel.DropHintVisible, "Premature drop hint");
                Check(Raise(target,entry.Data,DragDrop.PreviewDragEnterEvent,false,zone)==DragDropEffects.None &&
                    panel.RejectedDrag && !panel.DropHintVisible && Transparent(panel),entry.Name+" accepted");
                panel.TrackDrop(zone);
                Check(!panel.DropArmed && !panel.DropHintVisible, "Rejected drag rearmed");
                panel.TrackDrop(new Point(0,185));
                panel.TrackDrop(zone);
                Check(panel.DropArmed && !panel.DropHintVisible && !panel.RejectedDrag,"Drag cannot re-enter");
                Console.WriteLine("PASS no hint or drop for "+entry.Name+" and reentry armed");
            }
            panel.RejectedDrag=false;
            panel.TrackDrop(zone);
            var real=ShellDrop(file);
            Check(Raise(target,real,DragDrop.PreviewDragEnterEvent,false,zone)==DragDropEffects.Copy &&
                panel.DropHintVisible, "Real Shell file was rejected");
            panel.TrackDrop(zone);
            Check(panel.DropHintVisible,"Hover cleared valid highlight");
            var leave = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),
                BindingFlags.Instance|BindingFlags.NonPublic,null,
                new object[]{real,DragDropKeyStates.LeftMouseButton,DragDropEffects.Copy,target,zone},null);
            leave.RoutedEvent=DragDrop.PreviewDragLeaveEvent;
            target.RaiseEvent(leave);
            Check(!panel.DropHintVisible,"Stuck hint after leave");
            Console.WriteLine("PASS real Shell file shows the hint only after entry and hides it on leave.");
        }

        static void FolderActions(Line line, Pegged folder)
        {
            var menu = Gestures.BuildMenu(line, folder.Id);
            var open = Loc.L("Open in File Explorer", "Abrir en el Explorador", "在资源管理器中打开");
            var takeDown = Loc.L("Take down", "Descolgar", "取下");
            Check(menu.Items.Count == 2 && (string)((MenuItem)menu.Items[0]).Header == open &&
                (string)((MenuItem)menu.Items[1]).Header == takeDown, "Unexpected folder commands");
            var request = Line.FolderStart(folder.Path);
            Check(Path.GetFileName(request.FileName) == "explorer.exe" && !request.UseShellExecute &&
                request.Arguments == "\"" + folder.Path + "\"", "Wrong Explorer path or quoting");
            Check(Line.FolderStart(@"C:\").Arguments == "\"C:\\.\"", "Explorer drive root lost its closing quote");

            var card = new CardView(folder, line, 250);
            line.HoverId = folder.Id;
            card.Step(.016, 250, 1200);
            Check(!card.InCross(new Point(8, 8)), "Invisible discard hotspot on folder");
            var row = card.Children.OfType<StackPanel>().Single();
            var labels = row.Children.Cast<Border>().Select(b => ((StackPanel)b.Child).Children
                .OfType<TextBlock>().Last().Text).ToArray();
            Check(labels.SequenceEqual(new[] { Loc.L("Open", "Abrir", "打开"), takeDown }),
                "Folder hover must offer only open and take down");

            line.Trash(folder.Id);
            line.RecycleOne(folder.Id);
            line.SaveToDesktop(folder.Id);
            Check(!folder.Falling && Directory.Exists(folder.Path), "Folder accepted a destructive action");
            ((MenuItem)menu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(folder.Falling && Directory.Exists(folder.Path), "Menu must take down only the card");
            line.HoverId = Guid.Empty;
            Console.WriteLine("PASS folder has two commands, no discard hotspot and no destructive action.");
        }

        internal static void Run()
        {
            var oldDir = Path.Combine(Settings.Dir, "old-config");
            var newDir = Path.Combine(Settings.Dir, "new-config");
            Directory.CreateDirectory(oldDir);
            var oldNotes = Path.Combine(Settings.PreviousLocalDir, "Notes");
            Directory.CreateDirectory(oldNotes);
            var notePath = Path.Combine(oldNotes, "以前的便签.txt");
            File.WriteAllText(notePath, "legacy note");
            File.WriteAllText(Path.Combine(oldDir, "settings.ini"), "soundOff=1");
            File.WriteAllText(Path.Combine(oldDir, "pegged.txt"), notePath);
            Settings.ImportProfile(oldDir, newDir);
            Check(File.ReadAllText(Path.Combine(newDir, "pegged.txt")) == notePath && Notes.IsNote(notePath),
                "Legacy note not recognized");
            File.WriteAllText(Path.Combine(newDir, "settings.ini"), "soundOff=0");
            Settings.ImportProfile(oldDir, newDir);
            Check(File.ReadAllText(Path.Combine(newDir, "settings.ini")) == "soundOff=0" &&
                File.ReadAllText(Path.Combine(oldDir, "settings.ini")) == "soundOff=1", "Overwrote profile");
            Console.WriteLine("PASS import settings and absolute paths without overwriting a profile or moving an old note.");
            var saved = Settings.Pegged;
            Settings.Pegged = new string[0];
            var line = new Line();
            var panel = new LineWindow(line);
            var folder = Path.Combine(Line.InboxFolder, "资料夹 01");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "示例 版本1.pdf");
            string nested = Directory.CreateDirectory(Path.Combine(folder, "子文件夹")).FullName;
            string keep = Path.Combine(nested, "保留.txt");
            File.WriteAllText(keep, "keep nested contents");
            string image = Path.Combine(Line.InboxFolder, "manual.png");
            File.WriteAllText(file, "contents");
            using (var bitmap = new System.Drawing.Bitmap(500, 300))
                bitmap.Save(image, System.Drawing.Imaging.ImageFormat.Png);
            try
            {
                panel.Place(new System.Drawing.Rectangle(-20000, -20000, 1920, 315));
                line.Changed += panel.Sync;
                line.SetActive(true);
                panel.Animate();
                Pump(800);
                ZoneTests(panel);
                var firstRow = new Point(180, 35);
                var zone = panel.KnotPoint;
                panel.TrackDrop(firstRow);
                Check(!panel.DropArmed && Transparent(panel), "Desktop first row blocked");
                panel.TrackDrop(zone);
                Check(panel.DropArmed && !Transparent(panel), "Zone unavailable");
                panel.TrackDrop(new Point(panel.ZoneBounds.Left-10,35));
                Check(!panel.DropArmed && Transparent(panel), "Visible target blocked desktop outside bounds");
                panel.TrackDrop(zone);
                Pump(90);
                Check(panel.InputHitTest(zone)!=null, "Empty rope has no drop surface");
                var target=(Canvas)panel.Content;
                FilterTests(panel,target,zone,file);
                var data = new DataObject();
                data.SetFileDropList(new StringCollection { file, folder, file, folder + "\\" });
                Check(Raise(target, data, DragDrop.PreviewDropEvent, true, firstRow) == DragDropEffects.None &&
                    line.LiveCount == 0, "Stale event outside custom zone stole desktop drop");
                panel.TrackDrop(zone);
                Check(Raise(target, data, DragDrop.PreviewDragEnterEvent, false, zone)==DragDropEffects.Copy, "Drag enter");
                Snapshot(panel, "drop");
                Check(Raise(target, data, DragDrop.PreviewDropEvent, false, zone)==DragDropEffects.Copy &&
                    line.LiveCount==2, "Normal drop inside custom zone failed");
                Console.WriteLine("PASS normal and Ctrl desktop drags bypass the rope, file and folder drop inside the zone.");
                foreach(var linked in line.Items) line.TogglePicture(linked.Id);
                Check(!line.HasSelection,"A linked item was selected for recycling");
                line.Clear();
                Pump(850);
                panel.TrackDrop(zone);
                Pump(100);
                Check(!panel.CanAccept(data, DragDropEffects.Move), "Move must not be negotiated");
                Check(!panel.CanAccept(new DataObject("text"), DragDropEffects.Copy), "Unexpected text target");
                Check(Raise(target, new DataObject("https://example.org"), DragDrop.PreviewDragEnterEvent,false,zone)
                    == DragDropEffects.None && panel.RejectedDrag && !panel.DropArmed, "Rejected link kept its hit surface");
                panel.RejectedDrag = false;
                panel.TrackDrop(zone);
                panel.SetClickThrough(false);
                Console.WriteLine("PASS non-file drag releases the hit surface.");
                Gestures.IsDragging = true;
                Check(!panel.CanAccept(data, DragDropEffects.Copy), "Self drag accepted");
                Gestures.IsDragging = false;
                Check(Raise(target, data, DragDrop.PreviewDragEnterEvent,true,zone)
                    == DragDropEffects.Copy, "Wrong inbound effect");
                Check(Raise(target, data, DragDrop.PreviewDropEvent,true,zone) == DragDropEffects.Copy, "Drop failed");
                panel.TrackDrop(firstRow);
                Check(Transparent(panel) && !panel.DropArmed, "Occupied rope blocked desktop");
                Check(line.LiveCount == 2 && !panel.DropArmed && line.HangingPictures().Length == 0,
                    "Mixed input or deduplication failed");
                Check(!panel.CanAccept(data, DragDropEffects.Copy), "Duplicate-only drop offered");
                var doc = line.Items.Single(i => i.Kind == CardKind.File);
                var dir = line.Items.Single(i => i.Kind == CardKind.Folder);
                foreach (var item in new[] { doc, dir })
                {
                    Check(item.IsReference && item.Thumb.IsFrozen && !line.IsOwn(item.Id), "Unsafe ownership");
                    var text = DragRoute.PathPayload(item.Path);
                    Check(text.GetText(TextDataFormat.UnicodeText) == item.Path && !text.ContainsFileDropList(),
                        "Full path must be Unicode text only");
                    RouteTests.CheckDrop(item.Path);
                    PinnedPhoto.ShowPhoto(line, item.Id);
                }
                Check(!Application.Current.Windows.OfType<PinnedPhoto>().Any(), "Unexpected pin");
                Console.WriteLine("PASS mixed file/folder drop on empty line, duplicate paths, copy-only, Unicode paths.");
                line.MoveTo(dir.Id, 180, 1200);
                var restored = new Line();
                restored.Prune();
                Check(restored.LiveCount == 2 && restored.Items[0].Kind == CardKind.Folder &&
                    restored.Items[0].Spot.HasValue && restored.Items[1].Path == file, "References lost on reload");
                var photo = line.Hang(image, true);
                Check(line.HangingPictures().Length == 1, "Screenshot filter");
                Check(line.HangPaths(new[] { image }) == 1 && line.HangingPictures().Length == 0 &&
                    line.Find(photo).Falling, "Manual image was left recyclable");
                var reloaded = new Line();
                Check(reloaded.LiveCount == 3 && reloaded.Items.All(i => i.IsReference), "Kind lost on reload");
                line.RecycleVisible();
                line.RecycleOne(doc.Id);
                FolderActions(line, dir);
                line.Trash(line.Items.Single(i => i.Path == image && !i.Falling).Id);
                Pump(750);
                Check(line.LiveCount == 0 && File.ReadAllText(file) == "contents" && Directory.Exists(folder)
                    && File.Exists(image), "Reference removal touched an original");
                Check(line.HangPaths(new[] { folder }) == 1, "Rehang existing folder");
                var again = line.Items.Single(i => !i.Falling);
                line.HoverId = again.Id;
                var card = new CardView(again, line, 250);
                card.Step(.016, 250, 1200);
                var button = card.Children.OfType<StackPanel>().Single().Children[1];
                // A disconnected visual cannot capture the mouse. Put a non-activating
                // test host under the cursor without moving it or sending global input.
                var host = new Window { Content = card, ShowActivated = false, ShowInTaskbar = false,
                    Width = 340, Height = 260, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                    Left = -15000, Top = 0, AllowsTransparency = true, Opacity = .01 };
                try
                {
                    host.Show();
                    host.UpdateLayout();
                    var hwnd = new System.Windows.Interop.WindowInteropHelper(host).Handle;
                    var p = Screens.Cursor();
                    var center = button.PointToScreen(new Point(button.RenderSize.Width/2,button.RenderSize.Height/2));
                    var origin = host.PointToScreen(new Point());
                    Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, (int)(p.X-center.X+origin.X),
                        (int)(p.Y-center.Y+origin.Y),0,0,Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                    Action<RoutedEvent> send = ev => button.RaiseEvent(new MouseButtonEventArgs(
                        Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = ev });
                    send(UIElement.MouseLeftButtonUpEvent);
                    Check(!again.Falling,"Unpaired release removed the card");
                    send(UIElement.MouseLeftButtonDownEvent);
                    Check(button.IsMouseCaptured,"Hover press not captured");
                    button.ReleaseMouseCapture();
                    send(UIElement.MouseLeftButtonUpEvent);
                    Check(!again.Falling,"Lost capture still triggered the action");
                    send(UIElement.MouseLeftButtonDownEvent);
                    Pump(85);
                    Check(button.IsMouseCaptured && !again.Falling,"Long press lost capture");
                    send(UIElement.MouseLeftButtonUpEvent);
                    Check(!button.IsMouseCaptured,"Hover release retained capture");
                }
                finally { host.Close(); }
                Check(again.Falling, "Hover action did not take the card down");
                line.HoverId = Guid.Empty;
                Pump(750);
                Check(line.HangPaths(new[] { folder, file }) == 2, "Rehang folder and file");
                line.Clear();
                Pump(850);
                Check(line.LiveCount == 0 && File.ReadAllText(file) == "contents" &&
                    File.ReadAllText(keep) == "keep nested contents", "Folder tree changed after removing cards");
                Console.WriteLine("PASS folder hover removal, rehang and clear preserve existing files and nested folders.");
                File.Delete(file);
                restored.Prune();
                Check(restored.LiveCount == 1 && restored.Items.First(i => !i.Falling).Path == folder,
                    "Pruning a missing file lost the folder");
                Console.WriteLine("PASS file/folder order, restart, missing paths, and protection from all recycle actions.");
            }
            finally
            {
                Gestures.IsDragging = false;
                line.SetActive(false);
                line.Changed -= panel.Sync;
                panel.Close();
                Settings.Pegged = saved;
                File.Delete(file);
                File.Delete(image);
                File.Delete(keep);
                if (Directory.Exists(nested)) Directory.Delete(nested);
                if (Directory.Exists(folder)) Directory.Delete(folder);
            }
        }
    }
}
#endif
