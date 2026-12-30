// Build helper: writes CordShelf.ico from the same drawing code the tray uses.
namespace CordShelf
{
    static class MakeIcon
    {
        static void Main(string[] args)
        {
            if (args.Length < 1 || args.Length > 2) throw new System.ArgumentException("MakeIcon output.ico [preview.png]");
            AppIcon.Write(args[0]);
            if (args.Length > 1)
                using (var bmp = AppIcon.Draw(256)) bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
