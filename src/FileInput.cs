using System;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace CordShelf
{
    partial class LineWindow
    {
        internal static string FilesTitle { get { return Loc.L("Add files…", "Añadir archivos…", "挂文件…"); } }
        internal static string FolderTitle { get { return Loc.L("Add an existing folder…", "Añadir carpeta existente…", "挂已有文件夹…"); } }
        internal static string PasteTitle { get { return Loc.L("Add copied files and folders", "Añadir elementos copiados", "挂上已复制的文件和文件夹"); } }

        internal bool RejectedDrag;
        bool retryWithoutShift;
        // WPF needs a hit-testable pixel to receive OLE DragEnter. A press alone
        // only arms this probe. The visible overlay never participates in hit testing.
        readonly Border dropProbe = new Border {
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
            AllowDrop = true, Visibility = Visibility.Collapsed };
        readonly Border dropBand = new Border {
            CornerRadius = new CornerRadius(16), Background = jade,
            IsHitTestVisible = false, Visibility = Visibility.Collapsed,
            Child = Label(Loc.L("Release to hang", "Suelta aquí", "松手挂上"), 16, Brushes.White) };
        internal bool DropArmed { get { return dropProbe.Visibility == Visibility.Visible; } }
        internal bool DropHintVisible { get { return dropBand.Visibility == Visibility.Visible; } }

        internal void TrackDrop(Point p)
        {
            CloseTools();
            if (!ZoneBounds.Contains(p) || (retryWithoutShift && (Native.GetAsyncKeyState(0x10)&0x8000)==0))
            {
                RejectedDrag = false;
                retryWithoutShift = false;
            }
            ArmFileDrop(!RejectedDrag && !EditingZone && ZoneBounds.Contains(p));
            SetClickThrough(!DropArmed);
        }

        internal void ArmFileDrop(bool enable)
        {
            if (enable == DropArmed) return;
            dropBand.Visibility = Visibility.Collapsed;
            if (enable)
            {
                var r = ZoneBounds;
                dropProbe.Width = dropBand.Width = r.Width;
                dropProbe.Height = dropBand.Height = r.Height;
                Canvas.SetLeft(dropProbe, r.X);
                Canvas.SetTop(dropProbe, r.Y);
                Canvas.SetLeft(dropBand, r.X);
                Canvas.SetTop(dropBand, r.Y);
            }
            dropProbe.Visibility = enable ? Visibility.Visible : Visibility.Collapsed;
        }

        bool AtTarget(DragEventArgs e)
        {
            return DropArmed && !RejectedDrag && !EditingZone &&
                ZoneBounds.Contains(e.GetPosition((Canvas)Content));
        }

        void InitFileDrop(Canvas root)
        {
            AllowDrop = true;
            root.Children.Add(dropProbe);
            root.Children.Add(dropBand);
            PreviewDragEnter += Incoming;
            PreviewDragOver += Incoming;
            PreviewDragLeave += delegate { dropBand.Visibility = Visibility.Collapsed; };
            PreviewDrop += delegate(object sender, DragEventArgs e)
            {
                e.Handled = true;
                e.Effects = DragDropEffects.None;
                var paths = AtTarget(e) ? DropPaths(e.Data, e.AllowedEffects) : null;
                ArmFileDrop(false);
                SetClickThrough(true);
                if (paths == null) return;
                try
                {
                    if (line.HangPaths(paths) > 0) e.Effects = DragDropEffects.Copy;
                }
                catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
            };
        }

        bool CanCopy(DragDropEffects effects)
        {
            return line.Revealed && !EditingZone && !Gestures.IsDragging && !Gestures.MenuOpen &&
                   (effects & DragDropEffects.Copy) != 0;
        }

        string[] DropPaths(IDataObject data, DragDropEffects effects)
        {
            if (!CanCopy(effects) || data == null) return null;
            try
            {
                // Virtual Shell items may advertise a file format but yield no usable paths.
                if (!data.GetDataPresent(DataFormats.FileDrop, false)) return null;
                var paths = data.GetData(DataFormats.FileDrop, false) as string[];
                return paths != null && paths.Any(line.CanHangPath) ? paths : null;
            }
            catch (Exception) { return null; }
        }

        internal bool CanAccept(IDataObject data, DragDropEffects effects)
        {
            return DropPaths(data, effects) != null;
        }

        void Incoming(object sender, DragEventArgs e)
        {
            // Validate on entry and on release, not on every mouse move over a network file.
            bool here = AtTarget(e);
            bool accepted = here && (e.RoutedEvent == DragDrop.PreviewDragOverEvent && DropHintVisible
                ? CanCopy(e.AllowedEffects) : CanAccept(e.Data, e.AllowedEffects));
            if (!accepted && !Gestures.IsDragging)
            {
                retryWithoutShift = here && (e.KeyStates & DragDropKeyStates.ShiftKey) != 0;
                RejectedDrag = here;
                ArmFileDrop(false);
                SetClickThrough(true);
            }
            dropBand.Visibility = accepted ? Visibility.Visible : Visibility.Collapsed;
            e.Effects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        void ShowAddMenu()
        {
            if (Gestures.IsDragging || Gestures.MenuOpen) return;
            Gestures.NotifyInteracting();
            var menu = new ContextMenu { PlacementTarget = knot,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            Action<string, Action> add = (title, action) =>
            {
                var entry = new MenuItem { Header = title };
                entry.Click += delegate { Dispatcher.BeginInvoke(action); };
                menu.Items.Add(entry);
            };
            add(FilesTitle, () => PickFiles(false));
            add(FolderTitle, () => PickFiles(true));
            add(PasteTitle, PasteFiles);
            add(EditTitle, BeginZoneEdit);
            Gestures.OpenMenu(menu,knot,Handle);
        }

        sealed class DialogParent : Forms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public DialogParent(IntPtr handle) { Handle = handle; }
        }

        internal void PickFiles(bool folder)
        {
            if (Gestures.IsDragging || Gestures.MenuOpen) return;
            Gestures.NotifyInteracting();
            Gestures.MenuOpen = true;
            var parent = new DialogParent(Handle);
            try
            {
                if (folder)
                {
                    using (var dialog = new Forms.FolderBrowserDialog { Description = FolderTitle, ShowNewFolderButton = false })
                        if (dialog.ShowDialog(parent) == Forms.DialogResult.OK)
                            AddSelected(new[] { dialog.SelectedPath });
                }
                else
                {
                    using (var dialog = new Forms.OpenFileDialog { Title = FilesTitle, Multiselect = true,
                        DereferenceLinks = false, CheckFileExists = true, RestoreDirectory = true })
                        if (dialog.ShowDialog(parent) == Forms.DialogResult.OK)
                            AddSelected(dialog.FileNames);
                }
            }
            catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
            finally { Gestures.MenuOpen = false; }
        }

        internal void PasteFiles()
        {
            try
            {
                StringCollection paths = Clipboard.GetFileDropList();
                if (paths != null && paths.Count != 0) { AddSelected(paths.Cast<string>().ToArray()); return; }
            }
            catch (Exception) { }
            Prompts.Show(this, Loc.L("Copy files or folders in Explorer first.", "Copia archivos o carpetas primero.",
                "请先在资源管理器中复制文件或文件夹。"), "CordShelf", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        void AddSelected(string[] paths)
        {
            int added = line.HangPaths(paths);
            if (added < paths.Length)
                Prompts.Show(this, string.Format(Loc.L(
                    "Added {0} of {1}. Duplicates, missing items and items beyond the line capacity were skipped.",
                    "Se añadieron {0} de {1}. Se omitieron duplicados, elementos no disponibles y los que no cabían.",
                    "已挂上 {0} 项，共选择 {1} 项。重复、无法访问或超出绳子容量的项目会跳过。"), added, paths.Length),
                    "CordShelf", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
