#if TEST_CORDSHELF
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows.Threading;
using System.Diagnostics;
using Forms = System.Windows.Forms;

namespace CordShelf
{
    static class RouteTests
    {
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
        static extern uint DragQueryFile(IntPtr drop, uint index, StringBuilder path, uint size);
        [DllImport("ole32.dll")]
        static extern void ReleaseStgMedium(ref STGMEDIUM medium);
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }

        internal static void CheckDrop(string path)
        {
            var data = DragRoute.FilePayload(path);
            var fmt = new FORMATETC { cfFormat = 15, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_HGLOBAL };
            STGMEDIUM medium;
            ((System.Runtime.InteropServices.ComTypes.IDataObject)data).GetData(ref fmt, out medium);
            try
            {
                var buf = new StringBuilder(1024);
                Check(DragQueryFile(medium.unionmember, UInt32.MaxValue, null, 0)==1,"must send exactly one file");
                DragQueryFile(medium.unionmember,0,buf,(uint)buf.Capacity);
                Check(buf.ToString()==path,"CF_HDROP path differs");
            }
            finally { ReleaseStgMedium(ref medium); }
            Check(!data.ContainsText() && !data.ContainsImage(),"ambiguous representations");
            var forms = new Forms.DataObject((object)data);
            var paths = forms.GetData(Forms.DataFormats.FileDrop) as string[];
            Check(paths != null && paths.Length == 1 && paths[0] == path,"Windows Forms cannot read FileDrop");
            Check((int)DragRoute.Effects==1 && (File.Exists(path) || Directory.Exists(path)),"copy-only");
            if (File.Exists(path)) using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) {}
            Console.WriteLine("PASS Windows shell CF_HDROP and WinForms FileDrop read the same one Unicode file. Copy-only, no lock.");
        }

        public static void Run()
        {
            string folder = Line.InboxFolder;
            Directory.CreateDirectory(folder);
            Settings.Set("soundOff",true);
            var line = new Line();
            string path = Path.Combine(folder,"截图 测试 1.png");
            using (var bmp=new System.Drawing.Bitmap(1920,1080))
            {
                using (var g=System.Drawing.Graphics.FromImage(bmp)) g.Clear(System.Drawing.Color.CadetBlue);
                bmp.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }
            var a = line.Hang(path, true);
            Check(a != Guid.Empty,"hang");
            CheckDrop(path);
            try { DragRoute.FilePayload(path + ".missing"); throw new Exception("missing file accepted"); }
            catch (FileNotFoundException) {}
            line.MoveTo(a,330,1600);
            Check(Math.Abs(DragRoute.Places(line.Items,1600,-1,0)[0]-330)<0.01,"free placement");
            for(int i=2;i<=6;i++){
                var target=Path.Combine(folder,"截图 测试 "+i+".png"); File.Copy(path,target); line.Hang(target,true);
            }
            var origin=new Point(300,90);
            Check(DragRoute.SortHere(origin,new Point(880,105),1600),"horizontal");
            Check(!DragRoute.SortHere(origin,new Point(310,160),1600),"vertical upload");
            Check(!DragRoute.SortHere(origin,new Point(480,400),1600),"change to upload");
            Check(!DragRoute.SortHere(origin,new Point(-100,95),1600),"other monitor");
            var panel=new LineWindow(line);
            panel.Place(new System.Drawing.Rectangle(-20000,-20000,1920,315));
            panel.Sync();
            PromptTests.CancelBatch(line, panel);
            panel.Show();
            line.SetActive(true); panel.Animate();
            Pump(700);
            PromptTests.CancelBatch(line, panel);
            line.Changed += panel.Sync;
            Guid b = line.Items[2].Id;
            line.TogglePicture(a);
            line.TogglePicture(b);
            Check(line.BatchPictures(true).Select(i=>i.Id).SequenceEqual(new[]{a,b}),"Wrong selected batch");
            PromptTests.CancelBatch(line,panel,a);
            Check(line.Selected(a) && line.Selected(b) && line.HangingPictures().Length==6,"Cancel lost selection");
            line.TogglePicture(b);
            Check(line.BatchPictures(true).Single().Id==a,"Ctrl toggle");
            line.TogglePicture(b);
            ReviewTests.Selection(line,panel);
            Check(!line.HasSelection && line.BatchPictures(true).Length==0,"Clear selection expanded to all");
            line.Changed -= panel.Sync;
            Console.WriteLine("PASS selected cross opens one owned prompt, cancel preserves selection, toggle and clear.");
            panel.PreviewSort(a,panel.DipWidth-8); Pump(150); panel.EndSort(a,false);
            Check(line.Items[0].Id == a,"cancel changed order");
            panel.PreviewSort(a,panel.DipWidth-8); Pump(120); panel.EndSort(a,true);
            Check(line.Items.Last().Id == a,"reorder");
            panel.ExternalDrag(true); Pump(60); panel.ExternalDrag(false);
            Check(File.Exists(path) && line.HangingPictures().Length==6,"drag must retain originals");
            var saved = new Line();
            Check(saved.Items.Last().Path==path && saved.Items.Last().Spot.HasValue,"order not persisted");
            foreach (double width in new double[]{720,1280,1920,3440})
                for(int m=0;m<6;m++)
                    for(int x=0;x<width;x+=17){
                        var p = DragRoute.Places(saved.Items,width,m,x);
                        Check(p[0]>=0 && p.Last()<=width,"screen bounds");
                        for(int j=1;j<p.Length;j++) Check(p[j]>p[j-1],"overlap order");
                    }
            Console.WriteLine("PASS free placement, cancel, reorder, persistence, four screen widths, upload path and no move.");
            Pump(1200);
            var active = typeof(LineWindow).GetField("animating", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Check(panel.IsVisible && line.Revealed && !(bool)active.GetValue(panel),"visible line must stop rendering");
            line.TogglePicture(a);
            line.SetActive(false); panel.Animate();
            Check(!line.HasSelection,"Selection persisted after hide");
            Pump(900);
            bool rendering=(bool)typeof(LineWindow).GetField("animating",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(panel);
            Check(!rendering && !panel.IsVisible,"rendering after hide");
            line.SetActive(true); panel.Animate(); Pump(1100);
            Check(panel.IsVisible && line.Revealed && !(bool)active.GetValue(panel),"reopen without idle rendering");
            line.SetActive(false); panel.Animate(); Pump(600);
            panel.Close();
            line.Drop(a,true);
            Check(line.HangingPictures().Length==5 && File.Exists(path),"batch must skip removed card");
            Console.WriteLine("PASS hide, stop rendering, reveal, batch scope excludes off-line files.");
        }
    }
}
#endif
