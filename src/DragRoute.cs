using System;
using System.Collections.Specialized;
using System.IO;
using System.Windows;

namespace CordShelf
{
    static class DragRoute
    {
        // OLE Copy, including Explorer on the same volume. No implicit move.
        public const DragDropEffects Effects = DragDropEffects.Copy;

        public static DataObject PathPayload(string path)
        {
            var data = new DataObject();
            data.SetText(Path.GetFullPath(path), TextDataFormat.UnicodeText);
            return data;
        }

        public static DataObject FilePayload(string file)
        {
            string fullPath = Path.GetFullPath(file);
            if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
                throw new FileNotFoundException("File or folder not found", fullPath);
            // Only CF_HDROP. Offering the same bitmap as text, HTML, URL or
            // DIB as well can cause duplicate inserts or plain file links.
            var data = new DataObject();
            data.SetFileDropList(new StringCollection { fullPath });
            return data;
        }

        public static bool SortHere(Point start, Point current, double width)
        {
            double rise = Math.Abs(current.Y - start.Y);
            return current.X >= 0 && current.X < width && current.Y >= -4 &&
                   current.Y < Layout.PanelHeight && rise < 42 &&
                   (rise < 7 || Math.Abs(current.X - start.X) > rise);
        }

        // Store relative positions so a single card can sit anywhere and a
        // move to a narrower monitor never strands a picture off-screen.
        public static double[] Places(System.Collections.Generic.IList<Pegged> items, double width, int moving, double x)
        {
            int n = items.Count;
            double[] pos = new double[n];
            if (n == 0) return pos;
            double left = Math.Min(86, width * 0.25);
            double right = Math.Max(left, width - Math.Min(138, width * 0.28));
            double gap = Math.Min(160, (right - left) / Math.Max(1,n-1));
            for (int i = 0; i < n; i++)
            {
                double preferred = items[i].Spot.HasValue ? width * items[i].Spot.Value : Layout.X(i, n, width);
                pos[i] = Math.Max(i == 0 ? left : pos[i-1] + gap, Math.Min(right - (n-1-i)*gap, preferred));
            }
            if (moving < 0 || moving >= n) return pos;
            int slot = Slot(pos, moving, x);
            if (slot < moving) Array.Copy(pos, slot, pos, slot + 1, moving - slot);
            if (slot > moving) Array.Copy(pos, moving + 1, pos, moving, slot - moving);
            pos[slot] = Math.Max(left + gap * slot, Math.Min(right - gap * (n-1-slot), x));
            for (int i = slot - 1; i >= 0; i--) pos[i] = Math.Min(pos[i],pos[i+1]-gap);
            for (int i = slot + 1; i < n; i++) pos[i] = Math.Max(pos[i],pos[i-1]+gap);
            return pos;
        }

        public static int Slot(double[] positions, int moving, double x)
        {
            int slot = 0;
            for (int i = 0; i < positions.Length; i++)
                if (i != moving && x > positions[i]) slot++;
            return slot;
        }

        public static int Project(int index, int from, int to)
        {
            if (index == from) return to;
            if (index > from && index <= to) return index - 1;
            if (index < from && index >= to) return index + 1;
            return index;
        }
    }
}
