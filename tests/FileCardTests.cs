#if TEST_CORDSHELF
using System;
using System.IO;
using System.Linq;
using System.Collections.Specialized;
using System.Reflection;
using System.Windows;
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

        static DragDropEffects Raise(UIElement target, DataObject data, RoutedEvent routedEvent)
        {
            var args = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { data, DragDropKeyStates.LeftMouseButton,
                    DragDropEffects.Copy | DragDropEffects.Move, target, new Point(30, 30) }, null);
            args.RoutedEvent = routedEvent;
            target.RaiseEvent(args);
            Check(args.Handled, "Incoming event not handled");
            return args.Effects;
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
                panel.ArmFileDrop(true);
                panel.SetClickThrough(false);
                Pump(800);
                var target = panel.InputHitTest(new Point(180, 65)) as UIElement;
                Check(target != null && target.AllowDrop, "Empty rope has no drop surface");
                var data = new DataObject();
                data.SetFileDropList(new StringCollection { file, folder, file, folder + "\\" });
                Check(!panel.CanAccept(data, DragDropEffects.Move), "Move must not be negotiated");
                Check(!panel.CanAccept(new DataObject("text"), DragDropEffects.Copy), "Unexpected text target");
                Gestures.IsDragging = true;
                Check(!panel.CanAccept(data, DragDropEffects.Copy), "Self drag accepted");
                Gestures.IsDragging = false;
                Check(Raise(target, data, DragDrop.PreviewDragEnterEvent)
                    == DragDropEffects.Copy, "Wrong inbound effect");
                Check(Raise(target, data, DragDrop.PreviewDropEvent) == DragDropEffects.Copy, "Drop failed");
                Check(line.LiveCount == 2 && !panel.DropArmed && line.HangingPictures().Length == 0,
                    "Mixed input or deduplication failed");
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
                line.Discard(dir.Id);
                line.Trash(line.Items.Single(i => i.Path == image && !i.Falling).Id);
                Pump(750);
                Check(line.LiveCount == 0 && File.ReadAllText(file) == "contents" && Directory.Exists(folder)
                    && File.Exists(image), "Reference removal touched an original");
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
                if (Directory.Exists(folder)) Directory.Delete(folder);
            }
        }
    }
}
#endif
