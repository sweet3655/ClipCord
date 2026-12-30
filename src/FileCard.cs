using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CordShelf
{
    static class FileCard
    {
        public static string Normalize(string input)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(input) || !Path.IsPathRooted(input)) return null;
                var full = Path.GetFullPath(input);
                return full.Length > Path.GetPathRoot(full).Length ? full.TrimEnd('\\') : full;
            }
            catch (Exception) { return null; }
        }

        public static Pegged Create(string input)
        {
            try
            {
                string path = Normalize(input);
                if (path == null) return null;
                bool folder = Directory.Exists(path);
                if (!folder && !File.Exists(path)) return null;
                return Label(path, folder);
            }
            catch (Exception) { return null; }
        }

        internal static Pegged Label(string path, bool folder)
        {
            string name = Path.GetFileName(path);
            if (String.IsNullOrEmpty(name)) name = path;
            return new Pegged(path, Render(name, folder), folder ? CardKind.Folder : CardKind.File);
        }

        // Keep the silhouette and name readable even in the drag ghost.
        // Draw the label locally instead of loading icons from arbitrary paths.
        internal static BitmapSource Render(string name, bool folder)
        {
            const int width = 136, height = 84;
            string ext = Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
            string type = folder ? Loc.L("FOLDER", "CARPETA", "文件夹") :
                (ext.Length == 0 || ext.Length > 7 ? Loc.L("FILE", "ARCHIVO", "文件") : ext);
            var ink = folder ? Color.FromRgb(147, 84, 8) : Color.FromRgb(21, 85, 132);
            var paper = folder ? Color.FromRgb(255, 244, 217) : Color.FromRgb(230, 244, 253);
            var accent = folder ? Color.FromRgb(234, 159, 36) : Color.FromRgb(38, 133, 191);
            var root = new Grid { Width = width, Height = height, Background = new SolidColorBrush(paper) };
            var header = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 11, 0, 0) };
            header.Children.Add(new TextBlock { Text = folder ? "\uE8B7" : "\uE8A5", FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 18, Foreground = new SolidColorBrush(accent), VerticalAlignment = VerticalAlignment.Center });
            header.Children.Add(new TextBlock { Text = type, Margin = new Thickness(6, 0, 0, 0),
                FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"), FontSize = 11, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(ink), VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(header);
            root.Children.Add(new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
                FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"), FontSize = 12, FontWeight = FontWeights.SemiBold,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight, LineHeight = 17, MaxHeight = 34,
                VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center,
                Margin = new Thickness(7, 32, 7, 5), Foreground = new SolidColorBrush(Color.FromRgb(29, 50, 68)) });
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            var image = new RenderTargetBitmap(width * 2, height * 2, 192, 192, PixelFormats.Pbgra32);
            image.Render(root);
            image.Freeze();
            return image;
        }
    }
}
