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
        internal static string FolderTitle { get { return Loc.L("Add a folder…", "Añadir carpeta…", "挂文件夹…"); } }
        internal static string PasteTitle { get { return Loc.L("Add copied files and folders", "Añadir elementos copiados", "挂上已复制的文件和文件夹"); } }

        internal const double DropHeight = 110;
        readonly Border dropBand = new Border { Height = DropHeight, Visibility = Visibility.Collapsed };
        readonly Brush ready = new SolidColorBrush(Color.FromArgb(2, 0, 120, 134));
        readonly Brush accepting = new SolidColorBrush(Color.FromArgb(42, 0, 145, 142));
        internal bool DropArmed { get { return dropBand.Visibility == Visibility.Visible; } }

        // Layered windows pass entirely transparent pixels through to other
        // applications. Only give the rope a hit surface during an inbound drag.
        internal void ArmFileDrop(bool enable)
        {
            if (enable == DropArmed) return;
            dropBand.Width = DipWidth;
            dropBand.Background = ready;
            dropBand.Visibility = enable ? Visibility.Visible : Visibility.Collapsed;
        }

        void InitFileDrop(Canvas root)
        {
            AllowDrop = true;
            root.Children.Add(dropBand);
            PreviewDragEnter += Incoming;
            PreviewDragOver += Incoming;
            PreviewDragLeave += delegate { dropBand.Background = ready; };
            PreviewDrop += delegate(object sender, DragEventArgs e)
            {
                e.Handled = true;
                e.Effects = DragDropEffects.None;
                ArmFileDrop(false);
                if (!CanAccept(e.Data, e.AllowedEffects)) return;
                try
                {
                    string[] paths = e.Data.GetData(DataFormats.FileDrop, false) as string[];
                    if (paths != null && line.HangPaths(paths) > 0) e.Effects = DragDropEffects.Copy;
                }
                catch (Exception) { System.Media.SystemSounds.Beep.Play(); }
            };
        }

        internal bool CanAccept(IDataObject data, DragDropEffects effects)
        {
            if (!line.Revealed || Gestures.IsDragging || Gestures.MenuOpen ||
                (effects & DragDropEffects.Copy) == 0) return false;
            try { return data != null && data.GetDataPresent(DataFormats.FileDrop, false); }
            catch (Exception) { return false; }
        }

        void Incoming(object sender, DragEventArgs e)
        {
            bool ok = CanAccept(e.Data, e.AllowedEffects);
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            dropBand.Background = ok ? accepting : ready;
            e.Handled = true;
        }

        void ShowAddMenu()
        {
            if (Gestures.IsDragging || Gestures.MenuOpen) return;
            Gestures.NotifyInteracting();
            var menu = new ContextMenu { PlacementTarget = tools,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Left };
            Action<string, Action> add = (title, action) =>
            {
                var entry = new MenuItem { Header = title };
                entry.Click += delegate { Dispatcher.BeginInvoke(action); };
                menu.Items.Add(entry);
            };
            add(FilesTitle, () => PickFiles(false));
            add(FolderTitle, () => PickFiles(true));
            add(PasteTitle, PasteFiles);
            menu.Closed += delegate { Gestures.MenuOpen = false; };
            Gestures.MenuOpen = true;
            Native.SetForegroundWindow(Handle);
            menu.IsOpen = true;
        }

        sealed class DialogParent : Forms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public DialogParent(IntPtr handle) { Handle = handle; }
        }

        internal void PickFiles(bool folder)
        {
            if (Gestures.IsDragging) return;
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
