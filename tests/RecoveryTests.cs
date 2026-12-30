#if TEST_CORDSHELF
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using G = System.Drawing;

namespace CordShelf
{
    static class RecoveryTests
    {
        static void Check(bool ok, string reason) { if (!ok) throw new Exception(reason); }
        static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }

        static void Image(string path, bool mask)
        {
            using (var bitmap = new G.Bitmap(1920, 1080))
            using (var g = G.Graphics.FromImage(bitmap))
            {
                g.Clear(G.Color.White);
                if (mask) g.FillRectangle(G.Brushes.Black, 100, 100, 80, 80);
                bitmap.Save(path, G.Imaging.ImageFormat.Png);
            }
        }

        static void Editing(string dir)
        {
            string first = Path.Combine(dir, "original.png"), copy = Path.Combine(Line.InboxFolder, "copy.png");
            Directory.CreateDirectory(Line.InboxFolder);
            Image(first, false); Image(copy, false);
            var line = new Line();
            DateTime now = DateTime.UtcNow;
            var router = new CaptureRouter(line, (file,from) => line.Hang(file,true), () => now);
            string other = Path.Combine(dir,"same-window.png");
            File.Copy(first, other);
            string replay = Path.Combine(Line.InboxFolder, "replayed.png");
            File.Copy(copy, replay);
            router.Accept(first,null,false);
            now = now.AddSeconds(6);
            router.Accept(copy,null,true);
            Check(line.LiveCount==1 && !File.Exists(copy) && File.Exists(first), "Folder-first pairing");
            File.Copy(first,copy);
            router.Accept(copy,null,true);
            router.Accept(replay,null,true);
            Check(line.LiveCount==3,"Intentional clipboard repeats lost");
            now = now.AddSeconds(6);
            router.Accept(first,null,false);
            router.Accept(other,null,false);
            Check(line.LiveCount==3 && line.Items.All(i=>i.Path!=other), "Clipboard-first or one-shot pair");
            router.Accept(other,null,false);
            Check(line.LiveCount==4,"Pair consumed twice");
            line.Clear(); Pump(910);

            // No card can consume a new copy after Take down, even mid-animation.
            router.Accept(first,null,false);
            line.Drop(line.Items.Single().Id,true);
            var fresh = Path.Combine(Line.InboxFolder,"fresh.png");
            File.Copy(first,fresh);
            router.Accept(fresh,null,true);
            Check(line.LiveCount==1 && File.Exists(fresh), "New copy swallowed by retired card");
            line.Drop(line.Items.Single(i=>!i.Falling).Id,true);
            router.Accept(other,null,false);
            Check(line.LiveCount==0 && File.Exists(other),"Late auto-save resurrected taken-down clipboard card");
            Pump(720);
            router.Accept(first,null,false);
            now=now.AddSeconds(CaptureRouter.PairSeconds+1);
            router.Accept(copy,null,true);
            Check(line.LiveCount==2,"Expired pair consumed");
            line.Clear(); Pump(800);
            Console.WriteLine("PASS real card identity, copy after removal, late Windows counterpart, expiry and one-shot pairing.");
            var signature = Thumbnails.Sample.Read(first);
            Check(signature.Matches(Thumbnails.Sample.Read(copy)), "Equal screenshot fingerprint");
            using(var bitmap = new G.Bitmap(first))
            {
                bitmap.SetPixel(5,5,G.Color.Black);
                bitmap.Save(copy,G.Imaging.ImageFormat.Png);
            }
            Check(!signature.Matches(Thumbnails.Sample.Read(copy)), "One-pixel difference lost");
            Image(copy, false);
            var original = Thumbnails.Load(copy,0);
            now=now.AddSeconds(CaptureRouter.PairSeconds+1);
            router.Accept(first,null,false);
            Check(router.Arm() && !router.Arm(),"Overlapping editor requests");
            router.Accept(other,null,false);
            Check(line.LiveCount==1,"Unmarked file surfaced before editor");
            var firstSession = router.BeginEdit(original);
            Check(firstSession != Guid.Empty, "Initial edit rejected");
            Check(line.LiveCount==1 && line.Items.Single().Path==first, "Earlier identical capture affected");
            Check(router.IgnoreClipboard(original),"Repeated clipboard write was not blocked before save");
            router.Accept(replay,null,true);
            router.Accept(other,null,false);
            Check(line.LiveCount==1,"Unmarked duplicate appeared during editing");
            router.EndEdit(firstSession);
            Check(router.IgnoreClipboard(original),"Post-save replay was not blocked");
            router.Accept(replay,null,true);
            router.Accept(other,null,false);
            Check(line.LiveCount==1 && line.Items.Single().Path==first, "Wrong previous original retired");
            line.Drop(line.Items.Single().Id,true);
            Check(router.Arm(),"Fresh dedicated edit blocked");
            var secondSession = router.BeginEdit(original);
            Image(copy, true);
            var marked = Thumbnails.Load(copy,0);
            var nested = router.BeginEdit(marked);
            Check(secondSession != Guid.Empty && nested == Guid.Empty, "Nested delivery replaced the active edit");
            router.EndEdit(nested);
            router.CancelVerified(marked);
            router.RejectReplacement();
            router.EndEdit(firstSession);
            now=now.AddSeconds(CaptureRouter.PairSeconds+1);
            Check(router.IgnoreClipboard(original) && !router.Arm(), "Nested or stale cleanup ended the active edit");
            Check(!router.IgnoreClipboard(marked), "Unrelated marked bitmap filtered");
            router.Accept(other,null,false);
            Check(line.LiveCount==0, "Original surfaced after nested delivery");
            Console.WriteLine("PASS nested edit, rejected revision and stale cleanup preserve active original beyond replay expiry.");
            line.Hang(copy, true);
            router.EndEdit(secondSession);
            router.Accept(other,null,false);
            now=now.AddSeconds(6);
            router.Accept(replay,null,true);
            Check(!Thumbnails.SamePicture(first, copy), "Small mask ignored");
            Console.WriteLine("PASS file and clipboard replays during and after editing, one-pixel mismatch, earlier identical shot preserved.");
            var path = line.Items.Single(i => !i.Falling).Path;
            RouteTests.CheckDrop(path);
            var drag = DragRoute.FilePayload(path).GetFileDropList();
            using (var sent = new G.Bitmap(drag[0]))
                Check(sent.GetPixel(135,135).R == 0 && sent.GetPixel(10,10).R == 255, "Original exposed in drag");
            Check(File.Exists(first) && File.Exists(other), "Deleted Windows original");
            now=now.AddSeconds(CaptureRouter.PairSeconds+1);
            Check(!router.IgnoreClipboard(original),"Replay guard never expired");
            Check(router.Arm(),"Failed to arm before clipboard replacement");
            router.Accept(other,null,false);
            router.RejectReplacement();
            Check(line.LiveCount==1 && router.IgnoreClipboard(original) && File.Exists(other),
                "Unverified replacement leaked an unmarked original");
            now=now.AddSeconds(CaptureRouter.PairSeconds+1);
            Console.WriteLine("PASS unverified image before editor suppressed with matching Windows file intact.");
            Check(router.Arm(),"Did not release editor guard");
            router.Accept(other,null,false);
            int held=0;
            router.UnverifiedFiles=()=>held++;
            router.CancelRequest();
            Check(line.LiveCount==1 && held==1 && File.Exists(other),"Unknown queued screenshot escaped cancellation");
            Check(router.Arm(),"Cancellation left next request blocked");
            var unrelated=Path.Combine(dir,"cancel-unrelated.png");
            File.Copy(copy,unrelated);
            router.Accept(other,null,false);
            router.Accept(unrelated,null,false);
            router.CancelVerified(original);
            Check(line.LiveCount==2 && line.Items.Any(i=>!i.Falling && i.Path==unrelated) &&
                !line.Items.Any(i=>!i.Falling && i.Path==other),"Cancellation did not isolate the matching Windows original");
            Console.WriteLine("PASS cancelled queue held without a reference, matched original suppressed, unrelated capture retained.");
            Console.WriteLine("PASS 1920x1080 original first, 80x80 redaction in dragged PNG and one-shot pairing.");
            Check(ClipboardCatcher.SnippingOwner("SnippingTool") && !ClipboardCatcher.SnippingOwner("Other") &&
                !ClipboardCatcher.Fresh(5,5,5,false) && ClipboardCatcher.Fresh(6,5,6,false) &&
                !ClipboardCatcher.Fresh(6,5,7,false) && !ClipboardCatcher.Fresh(7,5,7,true), "Clipboard guard");
            Console.WriteLine("PASS owner and clipboard sequence checks for repeated and replaced notifications.");
            line.Clear();
            Pump(880);
        }

        static void Offline(string dir)
        {
            string volume = Path.Combine(dir, "disk"), detached = volume + "-off";
            string folder = Path.Combine(volume,"目录"), file = Path.Combine(dir,"manual.txt");
            string image = Path.Combine(dir,"broken.png");
            Directory.CreateDirectory(folder);
            File.WriteAllText(image, "bad");
            File.WriteAllText(file, "keep");
            Settings.Pegged = new[] { "|Folder|" + folder + "|0.25", image };
            Directory.Move(volume,detached);
            var line = new Line();
            Check(line.HasDeferred && line.LiveCount == 0,"Offline startup");
            line.HangPaths(new[] { file });
            line.MoveTo(line.Items[0].Id, 120, 900);
            Check(Settings.Pegged.Length == 3 && Settings.Pegged[0].Contains(folder), "Offline save");
            line = new Line();
            Directory.Move(detached,volume);
            Image(image,true);
            line.RetryDeferred();
            Check(line.Items.Select(i=>i.Path).SequenceEqual(new[]{folder,image,file}) && line.Items[0].Spot==0.25, "Restore order");
            Directory.Move(volume,detached);
            line.Prune(); Pump(820);
            Check(line.LiveCount == 2 && line.HasDeferred, "Lost runtime disconnect");
            Directory.Move(detached,volume);
            line.RetryDeferred();
            Check(line.LiveCount==3,"Reconnect");
            line.Drop(line.Items[0].Id,true);
            Pump(820); line.RetryDeferred();
            Check(new Line().LiveCount==2,"Explicit removal resurrected");
            Console.WriteLine("PASS offline boot, corrupt thumbnail, reorder, restart, runtime disconnect, reattach and explicit removal.");
            string a=Path.Combine(dir,"A.txt"), b=Path.Combine(dir,"B.txt"),
                c=Path.Combine(dir,"C.txt"), d=Path.Combine(dir,"D.txt");
            foreach(string p in new[]{a,b,c,d}) File.WriteAllText(p,"test");
            Settings.Pegged = new[]{a,b,c,d}.Select(p=>"|File|"+p).ToArray();
            var ordered = new Line();
            File.Move(b,b+".offline"); File.Move(c,c+".offline");
            ordered.Prune();
            ordered.Drop(ordered.Items.First(i=>i.Path==a).Id,true);
            Check(Settings.Pegged.SequenceEqual(new[]{b,c,d}.Select(p=>"|File|"+p)), "Persisted slots drifted on permanent drop");
            Pump(750);
            File.Move(c+".offline",c);
            ordered.RetryDeferred();
            Check(ordered.Items.Select(i=>i.Path).SequenceEqual(new[]{c,d}),"Interleaved restore out of order");
            File.Move(b+".offline",b);
            ordered.RetryDeferred();
            Check(ordered.Items.Select(i=>i.Path).SequenceEqual(new[]{b,c,d}) &&
                new Line().Items.Select(i=>i.Path).SequenceEqual(new[]{b,c,d}), "Restart reordered cards");
            Console.WriteLine("PASS two adjacent offline cards, earlier removal, reverse reattachment and restart.");
            Settings.Pegged = new string[0];
            var old = Path.Combine(Settings.PreviousLocalDir,"Screenshots");
            Directory.CreateDirectory(old);
            string path = Path.Combine(old,"legacy.png"); Image(path,false);
            var legacy = new Line();
            var id = legacy.Hang(path,true);
            Check(legacy.CanSaveToDesktop(id) && !legacy.IsOwn(id),"Unsafe legacy ownership");
            legacy.HangPaths(new[]{path});
            Check(!legacy.CanSaveToDesktop(legacy.Items.Single(i=>!i.Falling).Id),"Manual legacy file movable");
            Console.WriteLine("PASS imported images can be saved without expanding silent deletion rights.");
            Settings.Pegged = new string[0];
        }

        static void Watch(string dir)
        {
            string root = Path.Combine(dir,"watch");
            string early = Path.Combine(root,"early.png"), now = Path.Combine(root,"new.png");
            var got = new List<string>();
            var watcher = new ScreenshotWatcher(root, path => { got.Add(path); return true; }, delegate {});
            try
            {
                watcher.Start();
                Directory.CreateDirectory(root);
                File.WriteAllText(early,"old"); File.SetCreationTimeUtc(early,DateTime.UtcNow.AddDays(-1));
                File.WriteAllText(now,"new");
                Pump(1550);
                Check(got.SequenceEqual(new[]{now}),"Late folder incorrectly scanned");
                Directory.Move(root,root+"-off");
                watcher.Scan();
                File.WriteAllText(Path.Combine(root+"-off","second.png"),"second");
                Directory.Move(root+"-off",root);
                Pump(1750);
                Check(got.Count==2 && got.Distinct().Count()==2,"Replay after failed enumeration");
                string empty = Path.Combine(root,"empty.png");
                File.WriteAllText(empty,"");
                Pump(6300);
                int scans = watcher.Scans;
                Pump(800);
                Check(scans==watcher.Scans && got.Count==2, "Endless retries");
                File.WriteAllText(empty,"complete");
                Pump(900);
                Check(got.Count==3 && got.Last()==empty,"Delayed completion missed");
                Console.WriteLine("PASS late folder, scan error, reconnect without replay, bounded retries, wake on file change.");
            }
            finally { watcher.Stop(); }
        }

        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr h, int flag);
        static void Rendering(string dir)
        {
            Settings.Pegged = new string[0];
            var line = new Line {MaxItems = 6};
            var paths = Enumerable.Range(0,9).Select(i=>Path.Combine(dir,i+".txt")).ToArray();
            foreach(var name in paths) File.WriteAllText(name,"test");
            line.HangPaths(paths.Take(6));
            int width = 2400;
            line.BeforeAdd = delegate {line.MaxItems = Controller.Capacity(width);};
            line.HangPaths(paths.Skip(6).Take(1));
            Check(line.LiveCount==7 && !line.Items[0].Falling, "Small to large");
            width = 1250;
            line.HangPaths(paths.Skip(7).Take(1));
            Check(line.LiveCount==6 && line.MaxItems==6,"Large to small");
            line.SetActive(false);
            int arrivals=0;
            line.BeforeAdd = delegate {arrivals++;};
            line.HangPaths(paths.Skip(8));
            Check(arrivals==1 && line.LiveCount==6, "Full line skipped add signal");
            Check(Screens.ScaleOf(null)==1 && !FullScreen.IsActive(null),"Null display");
            Console.WriteLine("PASS simulated 6/12 display capacities, full-line arrival and missing display.");
            using(var p=System.Diagnostics.Process.GetCurrentProcess())
            {
                int before=GetGuiResources(p.Handle,1);
                for(int i=0;i<100;i++)using(var icon=AppIcon.Tray(1.5)){Check(icon.Handle!=IntPtr.Zero,"Invalid icon");}
                int diff=GetGuiResources(p.Handle,1)-before;
                Check(diff<4,"USER handle leak "+diff);
                Console.WriteLine("PASS 100 tray icon create/dispose cycles. USER handle delta "+diff);
            }
        }

        static void Storage(string dir)
        {
            string sample = Path.Combine(dir,"recycle.txt");
            File.WriteAllText(sample,"original");
            bool entered=false;
            try { SafeRecycle.Guarded(sample,p=>{entered=true; File.Delete(p);return false;}); throw new Exception("Unexpected success"); }
            catch(IOException) {}
            Check(entered && File.ReadAllText(sample)=="original" && new SafeRecycle.Progress().PreDeleteItem(0,IntPtr.Zero)<0,"Recycle rollback");
            try { SafeRecycle.Guarded(dir,p=>{throw new Exception("Directory accepted");}); throw new Exception("Directory silently accepted"); }
            catch(IOException) {}
            Console.WriteLine("PASS rejected permanent-delete request, directory guard and simulated failed recycle rollback.");
            string moved = sample+".bin";
            FileStream locked=null;
            string leftover;
            try {
                leftover=SafeRecycle.Guarded(sample,p=>{
                    File.Move(p,moved);
                    locked=File.Open(Directory.GetFiles(dir,".cordshelf-*.tmp").Single(),FileMode.Open,FileAccess.Read,FileShare.Read);
                    return true;
                });
                Check(locked!=null && leftover==locked.Name && File.Exists(moved) && !File.Exists(sample),"Cleanup failure status");
            } finally { if(locked!=null) locked.Dispose(); }
            File.Delete(leftover);
            Check(File.ReadAllText(moved)=="original","Missing simulated bin entry");
            Check(SafeRecycle.Guarded(moved,p=>{File.Move(p,sample);return true;})==null,"Successful cleanup");
            Console.WriteLine("PASS rollback callback reached, locked safety link distinguished from recycle failure, normal cleanup.");
            string data = Path.Combine(dir,"atomic.txt");
            File.WriteAllText(data,"before");
            bool wrote=false;
            try {Settings.Commit(data,stream=>{stream.WriteByte(1);wrote=true;throw new IOException("simulated disk full");},true);
                throw new Exception("Expected an interrupted write");}
            catch(IOException) {}
            Check(wrote && File.ReadAllText(data)=="before","Partial write");
            Settings.Commit(data,stream=>stream.WriteByte(2),true);
            Check(File.ReadAllText(data+".bak")=="before","Backup");
            Settings.Pegged = new[]{"preserve"};
            var list=Path.Combine(Settings.Dir,"pegged.txt");
            using(File.Open(list,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Check(Settings.Pegged.Length==0,"Expected failed read");
            Settings.Pegged = new string[0];
            Check(File.ReadAllLines(list)[0]=="preserve","Read failure erased data");
            Check(Settings.Pegged.Single()=="preserve" && !Settings.CardsBlocked,"Unlocked file was not re-read");
            Console.WriteLine("PASS atomic commit, interrupted write, backup and locked profile write protection.");
        }

        static void PartialFiles(string dir)
        {
            Settings.Pegged=new string[0];
            var line = new Line();
            string folder=Path.Combine(dir,"partial");
            Directory.CreateDirectory(folder);
            var router = new CaptureRouter(line,(p,r)=>line.Hang(p,true));
            int calls=0;
            var watcher=new ScreenshotWatcher(folder,p=>{ calls++; return router.Accept(p,null,false); },line.Prune);
            router.Attach(watcher);
            watcher.Start();
            try
            {
                foreach (bool queue in new[]{false,true})
                {
                    string path=Path.Combine(folder,queue?"queued.png":"late.png");
                    int before=calls, live=line.LiveCount;
                    if(queue) Check(router.Arm(),"Cannot arm test request");
                    File.WriteAllBytes(path,new byte[]{137,80,78,71,13,10,26,10});
                    watcher.Scan();
                    for(int i=0; i<30 && calls==before; i++) Pump(50);
                    Check(calls>before && line.LiveCount==live,"Partial image appeared or not observed");
                    if(queue)
                    {
                        // A verified cancelled image allows unrelated pending files to resume.
                        var cancelled = Path.Combine(dir,"cancel-reference.png");
                        Image(cancelled,false);
                        router.CancelVerified(Thumbnails.Load(cancelled,0));
                    }
                    Image(path,queue);
                    watcher.Scan();
                    for(int i=0; i<50 && line.LiveCount==live; i++) Pump(50);
                    Check(line.LiveCount==live+1,"Completed image lost, queued="+queue);
                    before=calls;
                    watcher.Scan(); Pump(450);
                    Check(calls==before && line.LiveCount==live+1,"Completed image replayed");
                }
                Console.WriteLine("PASS partial PNG direct and queued, retry after cancellation, no duplicate cards.");
            }
            finally { watcher.Stop(); }
        }

        static void ProtectedPartialFiles(string dir)
        {
            Settings.Pegged=new string[0];
            var line=new Line();
            var now=DateTime.UtcNow;
            string folder=Path.Combine(dir,"guarded");
            Directory.CreateDirectory(folder);
            string source=Path.Combine(dir,"guard-source.png"), other=Path.Combine(dir,"guard-other.png");
            Image(source,false); Image(other,true);
            var original=Thumbnails.Load(source,0);
            var router=new CaptureRouter(line,(p,r)=>line.Hang(p,true),()=>now);
            var seen=new HashSet<string>();
            var finished=new HashSet<string>();
            var watcher=new ScreenshotWatcher(folder,path=>{
                seen.Add(path);
                bool done=router.Accept(path,null,false);
                if(done) finished.Add(path);
                return done;
            }, line.Prune);
            router.Attach(watcher);
            watcher.Start();
            try
            {
                foreach(string mode in new[]{"queued","editing","replay","empty"})
                {
                    string same=Path.Combine(folder,mode+"-original.png");
                    string different=Path.Combine(folder,mode+"-other.png");
                    int before=line.LiveCount;
                    bool queue=mode=="queued" || mode=="empty";
                    Guid session=Guid.Empty;
                    if(queue) Check(router.Arm(),"Could not arm guarded queue");
                    else session=router.BeginEdit(original);
                    if(mode=="replay") router.EndEdit(session);

                    byte[] partial=mode=="empty"?new byte[0]:new byte[]{137,80,78,71,13,10,26,10};
                    File.WriteAllBytes(same,partial);
                    File.WriteAllBytes(different,partial);
                    watcher.Scan();
                    if(mode=="empty") Pump(850);
                    else
                    {
                        for(int i=0;i<50 && (!seen.Contains(same)||!seen.Contains(different));i++) Pump(50);
                        Check(seen.Contains(same) && seen.Contains(different),"Skipped partial files: "+mode);
                    }
                    if(queue) session=router.BeginEdit(original);
                    if(mode!="replay") router.EndEdit(session);
                    Check(line.LiveCount==before,"An incomplete screenshot appeared");
                    finished.Clear();
                    // The original must still be protected even after the normal
                    // deduplication window closes while the file is being written.
                    now=now.AddSeconds(CaptureRouter.PairSeconds+2);
                    Check(!router.IgnoreClipboard(original),"Global replay guard did not expire");
                    File.WriteAllBytes(same,File.ReadAllBytes(source));
                    File.WriteAllBytes(different,File.ReadAllBytes(other));
                    for(int i=0;i<80 && (!finished.Contains(same)||!finished.Contains(different));i++) Pump(50);
                    Check(finished.Contains(same) && finished.Contains(different),"No retry after completion: "+mode);
                    watcher.Scan(); Pump(450);
                    Check(line.LiveCount==before+1 && line.Items.Count(i=>i.Path==different)==1 &&
                        !line.Items.Any(i=>i.Path==same) && File.Exists(same),"Lost unrelated screenshot or leaked original: "+mode);
                    Console.WriteLine("PASS guarded "+mode+" file after expiry: original suppressed, unrelated file shown once.");
                }
            }
            finally { watcher.Stop(); }
        }

        static void LostCaptureSource(string dir)
        {
            string a=Path.Combine(dir,"unmarked.png"), b=Path.Combine(dir,"different.png");
            Image(a,false); Image(b,true);
            var original=Thumbnails.Load(a,0);
            var replacement=Thumbnails.Load(b,0);
            var bytes=File.ReadAllBytes(a);
            foreach(bool enabled in new[]{true,false})
            foreach(bool early in new[]{true,false})
            {
                Settings.Pegged=new string[0];
                var line=new Line();
                var now=DateTime.UtcNow;
                var router=new CaptureRouter(line,(p,r)=>line.Hang(p,true),()=>now);
                var watcher=new ScreenshotWatcher(dir,p=>router.Accept(p,null,false),line.Prune);
                router.Attach(watcher);
                int warnings=0;
                router.SourceLost=()=>warnings++;
                var catcher=new ClipboardCatcher(delegate {},delegate {},delegate {},delegate {}) { Enabled=enabled };
                router.Attach(catcher);
                try
                {
                    Check(router.Arm(),"Failed to arm source loss test");
                    catcher.ArmForEditor();
                    Check(catcher.CheckRevision(100,true,true),"Trusted revision rejected");
                    if(early) Check(router.Accept(a,null,false),"Could not queue original");
                    watcher.NotReady(a+".early.png");
                    Check(!catcher.CheckRevision(101,false,true),"Replacement reached debounce");
                    if(!early) Check(router.Accept(a,null,false),"Late original not handled");
                    watcher.NotReady(a+".late.png");
                    Check(warnings==1 && line.LiveCount==0 && File.ReadAllBytes(a).SequenceEqual(bytes),
                        "Unverified source exposed or modified original");
                    Check(router.IgnoreClipboard(original) && router.IgnoreClipboard(replacement) &&
                        router.Accept(a,null,true) && line.LiveCount==0,"Clipboard replay escaped hold");
                    Check(router.Arm(),"Cannot retry immediately");
                    var retry=router.BeginEdit(replacement);
                    Check(retry!=Guid.Empty,"Explicit retry was blocked");
                    router.EndEdit(retry);
                    now=now.AddSeconds(CaptureRouter.PairSeconds+1);
                    foreach(string path in new[]{a+".early.png",a+".late.png"})
                    {
                        File.WriteAllBytes(path,bytes);
                        Check(router.Accept(path,null,false) && line.LiveCount==0 && File.Exists(path),
                            "Unfinished original exposed after hold");
                    }
                    Check(!router.IgnoreClipboard(original) && router.Accept(b,null,false) &&
                        line.LiveCount==1 && line.Items.Single().Path==b,"Automatic capture did not resume");
                }
                finally { catcher.Dispose(); watcher.Stop(); }
            }
            Console.WriteLine("PASS replaced snip with catching on/off, early and late originals, unfinished files, replay, immediate retry and automatic recovery.");
        }

        static void ProbeFiles(string dir)
        {
            string path=Path.Combine(dir,"background.png");
            Image(path,false);
            var dispatcher=Dispatcher.CurrentDispatcher;
            Line.FileProbe result=null;
            bool ui=false;
            Action<Line.FileProbe> receive=value=>{ui=dispatcher.CheckAccess();result=value;};
            Line.Probe(path,false,true,null,receive);
            for(int i=0;i<60 && result==null;i++) Pump(50);
            Check(ui && result!=null && result.Exists && result.Photo!=null && result.Photo.IsFrozen,
                "Background image was not delivered safely");
            DateTime stamp=result.Stamp;
            result=null;
            Line.Probe(path,false,true,stamp,receive);
            for(int i=0;i<60 && result==null;i++) Pump(50);
            Check(result!=null && result.Exists && result.Photo==null,"Unchanged image was decoded again");
            result=null;
            Line.Probe(dir,true,false,null,receive);
            for(int i=0;i<60 && result==null;i++) Pump(50);
            Check(result!=null && result.Exists && result.Photo==null,"Folder probe failed");
            Console.WriteLine("PASS asynchronous file probe, frozen thumbnail, unchanged stamp and folder (local fixture).");
        }

        static void Replacement(string dir)
        {
            var first=Path.Combine(dir,"replace.png");
            var missing=Path.Combine(dir,"deferred.txt");
            var last=Path.Combine(dir,"final.txt");
            Image(first,false); File.WriteAllText(last,"safe");
            Settings.Pegged=new[]{first,"|File|"+missing,"|File|"+last};
            var line=new Line();
            var id=line.Items[0].Id;
            line.PressedId=id;
            Check(line.HangPaths(new[]{first})==0 && !line.Find(id).Falling,"Replaced pressed image");
            line.PressedId=Guid.Empty; line.DraggingId=id;
            Check(line.HangPaths(new[]{first})==0 && !line.Find(id).Falling,"Replaced dragged image");
            line.DraggingId=Guid.Empty;
            Check(line.HangPaths(new[]{first})==1 && line.Find(id).Falling && line.Items[0].IsReference &&
                line.Items[0].Id!=id && Settings.Pegged.SequenceEqual(new[]{"|File|"+first,"|File|"+missing,"|File|"+last}),
                "Replacement did not preserve the deferred slot");
            var doc=line.Items.Single(i=>i.Path==last);
            File.Move(last,last+".away");line.DraggingId=doc.Id;
            line.Prune(); line.Prune();
            Check(!doc.Falling,"Dragged card pruned");
            line.DraggingId=Guid.Empty; line.Prune();
            Check(doc.Falling,"Missing item not checked after release");
            Console.WriteLine("PASS protected press and drag, fresh reference identity, deferred slot position and release.");
        }

        static void BoundaryCases(string dir)
        {
            string a=Path.Combine(dir,"left.txt"),b=Path.Combine(dir,"middle.txt"),c=Path.Combine(dir,"right.txt");
            foreach(string p in new[]{a,b,c}) File.WriteAllText(p,"unit");
            Settings.Pegged=new string[0];
            var line=new Line { MaxItems=0 };
            Check(line.HangPaths(new[]{a})==0 && !line.Items.Any(),"No available slots");
            line.MaxItems=1;
            line.HangPaths(new[]{a});
            line.PressedId=line.Items.Single().Id;
            Check(line.HangPaths(new[]{b})==0 && line.Items.Single().Path==a,"Pressed item lost");
            line.MaxItems=0;
            Check(line.HangPaths(new[]{b})==0,"Capacity reduced below locked count");
            line.PressedId=Guid.Empty;
            line.MaxItems=3;
            line.HangPaths(new[]{b,c});
            var removed=line.Items[1];
            line.Drop(removed.Id,true);
            line.MoveTo(line.Items[0].Id,850,1000);
            var actual=line.Items.Where(i=>!i.Falling).Select(i=>i.Spot).ToArray();
            Settings.Pegged=new string[0];
            var control=new Line();
            control.HangPaths(new[]{a,c});
            control.MoveTo(control.Items[0].Id,850,1000);
            Check(removed.Falling && removed.Spot==null &&
                actual.SequenceEqual(control.Items.Select(i=>i.Spot)),"Falling card reserved a slot");
            Gestures.IsDragging=true;
            try { control.RecycleOne(control.Items[0].Id); }
            finally { Gestures.IsDragging=false; }
            Gestures.MenuOpen=true;
            try { control.RecycleOne(control.Items[0].Id); }
            finally { Gestures.MenuOpen=false; }
            Check(control.LiveCount==2,"Single recycle reentered");
            Console.WriteLine("PASS capacities 0/1, locked item, sorting during fall, modal and drag recycle guards.");

            Settings.Pegged=new[]{"|File|"+a};
            Line recovering;
            using(File.Open(Path.Combine(Settings.Dir,"pegged.txt"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                recovering=new Line();
                recovering.HangPaths(new[]{b});
                File.Move(b,b+".away");
                recovering.Prune();
            }
            Check(recovering.FlushPending() && Settings.Pegged.SequenceEqual(new[]{"|File|"+a,"|File|"+b}),
                "Deferred merge reversed the original and session rows");
            Settings.Pegged=new[]{"|File|"+dir,"|Unknown|"+a,"garbage"};
            var mismatch=new Line();
            for(int i=0;i<7;i++) mismatch.RetryDeferred(1000000L+i*60000L);
            Check(!mismatch.HasDeferred && mismatch.LiveCount==0 && Directory.Exists(dir) && File.Exists(a),
                "Stale card retained or original changed");
            Console.WriteLine("PASS locked merge order, malformed rows and file-to-folder grace expiry.");
        }

        internal static void Run()
        {
            var dir=Path.Combine(Settings.Dir,"qa-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            Settings.Set("soundOff",true);
            Settings.Pegged=new string[0];
            Editing(dir); Offline(dir); Watch(dir); Rendering(dir); Storage(dir);
            PartialFiles(dir); ProtectedPartialFiles(dir); LostCaptureSource(dir); BoundaryCases(dir); Replacement(dir); ProbeFiles(dir);
        }
    }
}
#endif
