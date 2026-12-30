#if TEST_CORDSHELF
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using G=System.Drawing;

namespace CordShelf
{
    static class ReviewTests
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static void Check(bool ok,string reason) { if(!ok) throw new Exception(reason); }
        static T Field<T>(object owner,string name)
        {
            return (T)owner.GetType().GetField(name,Private).GetValue(owner);
        }
        internal static void Selection(Line line, LineWindow panel)
        {
            var clear=Field<Border>(panel,"clearButton");
            var recycle=Field<Border>(panel,"recycleButton");
            var label=(TextBlock)((StackPanel)recycle.Child).Children[1];
            Check(clear.Visibility==Visibility.Visible && label.Text.Contains("2"),"Missing clear button/count");
            Check(Gestures.ControlOnly(true,false) && !Gestures.ControlOnly(true,true),"AltGr");
            Check(DragRoute.SortHere(new Point(15,10),new Point(95,-2),1200),"Vertical boundary");
            Check(!DragRoute.SortHere(new Point(15,10),new Point(95,-60),1200),"Cross-screen upload");
            var p=panel.KnotPoint;
            panel.HoverTools(p,DateTime.UtcNow);
            panel.HoverTools(p,DateTime.UtcNow.AddSeconds(1));
            panel.SetClickThrough(false);
            panel.UpdateLayout();
            Check(clear.IsVisible && clear.ActualWidth>0 && recycle.IsEnabled,"Toolbar hidden");
            var point=clear.TranslatePoint(new Point(clear.ActualWidth/2,clear.ActualHeight/2),panel);
            Check(panel.InputHitTest(point)!=null,"Cancel button outside line");
            line.ClearSelection();
            Check(!line.HasSelection && clear.Visibility==Visibility.Collapsed,"Cancel selection");
            panel.CloseTools();
            Console.WriteLine("PASS selected count, visible in-app cancel button and hit test, AltGr and screen-edge tolerance.");
        }

        static void Markup(BitmapSource image)
        {
            var type=typeof(ImageEditor);
            var e=(ImageEditor)Activator.CreateInstance(type,Private,null,new object[]{image,(Func<string>)(()=>null)},null);
            var canvas=Field<Canvas>(e,"drawing");
            var mosaic=type.GetMethod("AddMosaic",Private);
            mosaic.Invoke(e,new object[]{new Point(),new Point()});
            mosaic.Invoke(e,new object[]{new Point(),new Point(1,1)});
            mosaic.Invoke(e,new object[]{new Point(10.9,10.9),new Point(10.9,10.9)});
            Check(!Field<bool>(e,"interrupted"),"Mosaic click blocked saving");
            foreach (var end in new[]{new Point(20.1,20.1),new Point(11.2,20.1),new Point(20.1,11.2),new Point(130,132)})
            foreach (bool reverse in new[]{false,true})
            {
                var start=new Point(10.9,10.9);
                int before=canvas.Children.Count;
                mosaic.Invoke(e,new object[]{reverse?end:start,reverse?start:end});
                Check(canvas.Children.Count==before+1 && !Field<bool>(e,"interrupted"),"Fractional mosaic lost");
                var mask=(Image)canvas.Children[before];
                Check(Canvas.GetLeft(mask)==10 && Canvas.GetTop(mask)==10 &&
                    mask.Width==Math.Min(128,Math.Ceiling(end.X))-10 &&
                    mask.Height==Math.Min(128,Math.Ceiling(end.Y))-10,"Mosaic edge uncovered");
            }
            Console.WriteLine("PASS fractional mosaic edges in both directions, two-pixel strips and bounds clipping.");
            foreach(int w in new[]{2,3,4,5,6,7,8,16})
            foreach(var end in new[]{new Point(w,64),new Point(64,w)})
            {
                mosaic.Invoke(e,new object[]{new Point(),end});
                var src=(BitmapSource)((Image)canvas.Children[canvas.Children.Count-1]).Source;
                Check(src.PixelWidth>=1 && src.PixelHeight>=1,"Zero mosaic");
                src.CopyPixels(new byte[65536],512,0);
            }
            var draft=new System.Windows.Shapes.Rectangle();
            canvas.Children.Add(draft);
            type.GetField("drawingNow",Private).SetValue(e,true);
            type.GetField("rectangle",Private).SetValue(e,draft);
            type.GetField("mosaicSelection",Private).SetValue(e,draft);
            canvas.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){ RoutedEvent=Mouse.LostMouseCaptureEvent });
            Check(!canvas.Children.Contains(draft) && Field<bool>(e,"interrupted") &&
                !Field<bool>(e,"drawingNow") && Field<object>(e,"mosaicSelection")==null,"Draft survived capture loss");
            var add=type.GetMethod("AddText",Private | BindingFlags.DeclaredOnly);
            add.Invoke(e,new object[]{new Point()});
            add.Invoke(e,new object[]{new Point(15,15)});
            Check(canvas.Children.OfType<TextBox>().Count()==1,"Uncommitted boxes");
            var colors=Field<System.Collections.Generic.Dictionary<Color,Button>>(e,"colorButtons");
            var blue=colors[Colors.DodgerBlue];
            blue.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!blue.Focusable && ((SolidColorBrush)canvas.Children.OfType<TextBox>().Single().Foreground).Color==Colors.DodgerBlue,
                "Pending text style not updated");
            Console.WriteLine("PASS mosaic clicks ignored and active text colour updated.");
            var undo=Field<Button>(e,"undoButton");
            var history=Field<System.Collections.Generic.List<UIElement>>(e,"marks");
            int n=history.Count;
            var last=history.Last();
            Check(!undo.Focusable && canvas.Cursor==Cursors.Cross,"Editor focus or initial cursor");
            foreach(string draftText in new[]{"","  ","draft"})
            {
                if (!canvas.Children.OfType<TextBox>().Any()) add.Invoke(e,new object[]{new Point(10,20)});
                canvas.Children.OfType<TextBox>().Single().Text=draftText;
                undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(!canvas.Children.OfType<TextBox>().Any() && history.Count==n &&
                    history.Last()==last && canvas.Children.Contains(last),"Undo removed mosaic behind text draft");
            }
            undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(history.Count==n-1,"Second undo failed");
            var redo=Field<Button>(e,"redoButton");
            add.Invoke(e,new object[]{new Point(5,5)});
            var draftBox=canvas.Children.OfType<TextBox>().Single();
            draftBox.Text="new draft";
            Check(!redo.Focusable && redo.IsEnabled,"Redo took focus from draft");
            redo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(history.Count==n && history.Last()==last && canvas.Children.Contains(draftBox) &&
                draftBox.Text=="new draft","Redo lost mosaic or committed draft");
            Console.WriteLine("PASS redo restores the mosaic without committing active text.");
            Console.WriteLine("PASS empty, whitespace and non-empty drafts cancel separately from mosaic undo/redo.");
            e.Close();
            Console.WriteLine("PASS 16 narrow mosaics, lost-capture draft removed, save warning armed, single text editor.");
        }

        static void Boundaries()
        {
            Settings.Pegged = new string[0];
            var line = new Line();
            foreach (int width in new[]{3,2000,120})
            {
                int height=width==3?2000:width==2000?3:90;
                var img=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,new byte[width*height*4],width*4);
                var peg=new Pegged(Path.Combine(Settings.Dir,"shape.png"),img);
                var card=new CardView(peg,line,250);
                line.HoverId=peg.Id;
                card.Step(.1,250,500);
                Check(card.InCross(new Point(13,13))==(width==120) && !card.InCross(new Point(1,1)), "Discard hotspot for "+width);
            }
            bool nested=false;
            Check(Gestures.Modal(delegate {
                Gestures.Modal(delegate { nested=true;return true; });
                return Gestures.MenuOpen;
            }) && !nested && !Gestures.MenuOpen, "Modal reentry");
            try { Gestures.Modal(delegate {throw new IOException();}); }
            catch(IOException) {}
            Check(!Gestures.MenuOpen,"Modal left locked");
            Console.WriteLine("PASS thin vertical, horizontal and ordinary discard targets, modal guard and exception recovery.");

            string dir=Path.Combine(Settings.Dir,"renamed-parent"), away=dir+"-away";
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"card.txt");
            File.WriteAllText(path,"preserve");
            line.HangPaths(new[]{path});
            Directory.Move(dir,away);
            line.Prune();
            Check(Line.ConfirmedMissing(path) && line.HasDeferred,"Missing parent not detected");
            Directory.Move(away,dir);
            new Line().RetryDeferred();
            Check(!Line.ConfirmedMissing(path) && Settings.Pegged.Length==1,"Restored too early");
            Directory.Move(dir,away);
            var missing=new Line();
            missing.MaxItems = 0;
            for (int i=0;i<100;i++) missing.RetryDeferred(i*10);
            Check(missing.HasDeferred && Settings.Pegged.Length==1, "Burst exhausted the retry budget");
            foreach(int ms in new[]{5000,10000,25000,40000,54999}) missing.RetryDeferred(ms);
            Check(missing.HasDeferred,"Parent disappearance did not respect grace period");
            missing.RetryDeferred(55000);
            Check(!missing.HasDeferred && Settings.Pegged.Length==0 && File.Exists(Path.Combine(away,"card.txt")),
                "Stale reference was not pruned or file was touched");
            Console.WriteLine("PASS missing parent, restoration, retry threshold and original file preservation.");
            const string unc = @"\\offline.invalid\share\folder";
            Settings.Pegged = new[] {"|Folder|"+unc};
            var offline = new Line { MaxItems=0 };
            for (int i=0;i<10;i++) offline.RetryDeferred(i*60000L);
            Check(!Line.ConfirmedMissing(unc) && offline.HasDeferred,"Expired offline network path");
            offline.Clear();
            Console.WriteLine("PASS full line does not expire UNC records across repeated retry intervals.");

            var settings=Path.Combine(Settings.Dir,"settings.ini");
            Settings.SetString("goneAfterRecovery","previous");
            using(File.Open(settings,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                typeof(Settings).GetField("values", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null,null);
                Settings.SetString("goneAfterRecovery",null);
                Settings.SetString("keptAfterRecovery","pending");
            }
            Settings.SetString("retryRecovery","1");
            Check(Settings.GetString("goneAfterRecovery")==null && Settings.GetString("keptAfterRecovery")=="pending" &&
                !File.ReadAllText(settings).Contains("goneAfterRecovery="),"Recovered deleted settings key");
            using(File.Open(settings,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                Settings.SetString("runtimeLock","persist");
                Check(!Settings.FlushSettings(),"Settings lock ignored");
            }
            var frame=new System.Windows.Threading.DispatcherFrame();
            var wait=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMilliseconds(1500) };
            wait.Tick+=delegate {wait.Stop();frame.Continue=false;};
            wait.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
            Check(File.ReadAllText(settings).Contains("runtimeLock=persist"),"No settings retry after unlock");
            Console.WriteLine("PASS bounded automatic settings write after a runtime lock.");
            Console.WriteLine("PASS locked settings merge retains updates and removals.");
        }

        static void CardInput()
        {
            Settings.Pegged=new string[0];
            var line=new Line();
            var one=line.Hang(Notes.Create("First input test"),true,true);
            var two=line.Hang(Notes.Create("Second input test"),true,true);
            var panel=new LineWindow(line);
            try
            {
                panel.Place(new G.Rectangle(-18000,-17000,1200,315));
                panel.Sync();
                line.SetActive(true);
                panel.Animate();
                PreviewTests.Pump(390);
                var slider=Field<Canvas>(panel,"slider");
                var cards=slider.Children.OfType<CardView>().ToArray();
                Check(cards.Length==2 && one!=two,"Missing test cards");
                Func<CardView,Native.POINT> center=card=>{
                    var r=panel.ToScreen(card.HitRect);
                    return new Native.POINT{X=(int)(r.Left+r.Width/2),Y=(int)(r.Top+r.Height/2)};
                };
                Check(!cards[0].IsHitTestVisible && panel.PhotoAt(center(cards[0]))==Guid.Empty,"Flying card intercepted input");
                foreach(var card in cards)
                {
                    card.Item.Flying=false;
                    for(int i=0;i<95;i++) card.Step(.016,500,1200);
                    Canvas.SetZIndex(card,0);
                }
                var pt=center(cards[0]);
                Check(cards[1].HitRect.Contains(panel.ToLocal(pt)) && panel.PhotoAt(pt)==cards[1].Item.Id,"Equal Z sibling order");
                Canvas.SetZIndex(cards[0],10);
                Check(panel.PhotoAt(pt)==cards[0].Item.Id,"Higher Z ignored");
                cards[0].Opacity=0;
                Check(panel.PhotoAt(pt)==cards[1].Item.Id,"Invisible card masked visible sibling");
                Console.WriteLine("PASS flying and transparent cards ignored, sibling and Z order respected.");

                var host=Field<Grid>(cards[1],"frameHost");
                panel.SetClickThrough(false);
                host.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left)
                    {RoutedEvent=UIElement.MouseLeftButtonDownEvent});
                Check(host.IsMouseCaptured && line.PressedId==cards[1].Item.Id,"Note not pressed");
                panel.CancelPress();
                Check(!host.IsMouseCaptured && line.PressedId==Guid.Empty,"Hide did not cancel press immediately");
                Console.WriteLine("PASS hide releases note capture and clears pending press before animation.");
            }
            finally { line.SetActive(false); panel.Close(); }
        }

        internal static void Run()
        {
            Boundaries();
            CardInput();
            string list=Path.Combine(Settings.Dir,"pegged.txt");
            var registered=Path.Combine(Settings.Dir,"registered.txt");
            File.WriteAllText(registered,"original");
            Settings.Pegged=new[]{"|File|"+registered};
            Check(File.ReadAllLines(list).Single()=="|File|"+registered,"Seed locked test data");
            Line recovering;
            using(File.Open(list,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                recovering=new Line();
                Check(Settings.CardsBlocked && recovering.LiveCount==0,"Profile read should fail under lock");
            }
            var fresh=Path.Combine(Settings.Dir,"fresh.txt");
            File.WriteAllText(fresh,"new");
            recovering.HangPaths(new[]{fresh});
            Check(Settings.Pegged.Length==2 && Settings.Pegged[0].Contains(registered) && !Settings.CardsBlocked,"Locked profile rows lost");
            recovering.RetryDeferred();
            Check(recovering.LiveCount==2 && recovering.Items[0].Path==registered,"Old profile not reattached");
            Line cleared;
            using(File.Open(list,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                cleared=new Line();
                cleared.HangPaths(new[]{fresh});
                cleared.Clear();
            }
            Check(cleared.FlushPending() && new Line().LiveCount==0 && Settings.Pegged.Length==0,
                "Exit without another action resurrected old rows");
            cleared.HangPaths(new[]{registered,fresh});
            using(File.Open(list,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                cleared.Clear();
                Check(!cleared.FlushPending(),"Locked write unexpectedly succeeded");
            }
            Check(cleared.FlushPending() && new Line().LiveCount==0,"Exit during clear animation resurrected a card");
            PreviewTests.Pump(850);
            var retry = new Line();
            retry.HangPaths(new[]{registered});
            using(File.Open(list,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                retry.Clear();
            PreviewTests.Pump(1400);
            Check(File.ReadAllLines(list).Length==0,"Automatic retry after unlocking did not persist clear");
            Console.WriteLine("PASS timed save retry after unlock without user input.");
            Console.WriteLine("PASS locked startup and runtime writes, clear, unlock, immediate exit without another user action.");
            Check(!Settings.LegacyRun(@"C:\Other\Unrelated.exe"),"Unrelated startup value");
            Check(Settings.StartupAllowed(null) && Settings.StartupAllowed(new byte[]{2}) &&
                Settings.StartupAllowed(new byte[]{6}) && !Settings.StartupAllowed(new byte[]{3}) &&
                !Settings.StartupAllowed(new byte[]{7}),"Windows startup approval states");
            Console.WriteLine("PASS legacy and current StartupApproved rules.");
            Console.WriteLine("PASS merge after profile unlock and unrelated startup path ignored.");
            var image=BitmapSource.Create(128,128,96,96,PixelFormats.Bgra32,null,new byte[65536],512);
            Markup(image);
            var catcher=new ClipboardCatcher(delegate {},delegate {},delegate {},delegate {});
            try
            {
                int cancelled=0;
                catcher.EditorCancelled=()=>cancelled++;
                catcher.ArmForEditor();
                bool rawRegistered=Field<bool>(catcher,"watchingEscape");
                catcher.CheckEscape(0x1b,1);
                catcher.CheckEscape(0x20,0);
                Check(cancelled==0,"Unrelated key cancelled request");
                var delayed=Field<System.Windows.Threading.DispatcherTimer>(catcher,"settle");
                typeof(ClipboardCatcher).GetField("pendingSequence",Private).SetValue(catcher, (uint)123);
                delayed.Start();
                catcher.CheckEscape(0x1b,0);
                Check(!delayed.IsEnabled && Field<uint>(catcher,"pendingSequence")==0 &&
                    Field<uint>(catcher,"consumedSequence")==123,"Cancelled revision remained consumable");
                catcher.CheckEscape(0x1b,0);
                Check(cancelled==1 && !Field<bool>(catcher,"watchingEscape") &&
                    !Field<bool>(catcher,"editArmed"),"Escape did not disarm once");
                Console.WriteLine("PASS synthetic Escape make/break, one cancellation and cleanup. Raw input registered="+rawRegistered);
            }
            finally { catcher.Dispose(); }
            var stream=new MemoryStream(new byte[]{1,2,3});
            var data=new DataObject();
            data.SetData("PNG",stream,false);
            data.SetData(DataFormats.Bitmap,image,false);
            Check(ClipboardCatcher.ReadPicture(data,()=>image)==image && !stream.CanRead,"Corrupt PNG fallback");
            Check(!ClipboardCatcher.StillCurrent(2,3,1,3,false) && ClipboardCatcher.StillCurrent(3,3,1,3,false)
                && !ClipboardCatcher.StillCurrent(3,3,3,3,false),"Clipboard reentry");
            Console.WriteLine("PASS immutable clipboard sequence, replacement not consumed, faulty PNG fallback and disposal.");
            Settings.Pegged=new string[0];
            string folder=Directory.CreateDirectory(Path.Combine(Settings.Dir,"missing-test")).FullName;
            var line=new Line();
            var p=new LineWindow(line);
            var item=new Pegged(Path.Combine(folder,"absent.png"),image,CardKind.Picture);
            line.Items.Add(item);
            line.TogglePicture(item.Id); p.Sync();
            Check(!Field<Border>(p,"recycleButton").IsEnabled && line.BatchPictures(true).Length==0,"Missing selected file accepted");
            line.Prune();
            Check(line.LiveCount==0 && line.HasDeferred && line.CanClear,"Offline clear unavailable");
            Gestures.IsDragging=true;
            try { line.Clear(); Check(line.HasDeferred,"Cleared during drag"); } finally { Gestures.IsDragging=false; }
            line.Clear();
            Check(!line.HasDeferred && Settings.Pegged.Length==0,"Deferred rows survived");
            p.Close();
            Console.WriteLine("PASS absent selection disabled, all-offline clear, drag guard.");
            var first=Path.Combine(folder,"note.txt");
            var second=Path.Combine(Settings.Dir,"note.txt");
            Notes.SetColor(first,2); Notes.SetColor(second,3);
            Check(Notes.ColorOf(first)==2 && Notes.ColorOf(second)==3,"Duplicate note name");
            string original=new string('x',1000000);
            File.WriteAllText(first,original);
            Check(Notes.Thumb(first)!=null && Notes.Read(first)==original,"Note truncated");
            Notes.Forget(first);
            Check(Notes.ColorOf(first)==0 && Notes.ColorOf(second)==3,"Deleted another note colour");
            Check(Notes.SameText(first,original) && !Notes.SameText(first,original+"x") && !Notes.SameText(first,"x"),
                "Streamed note comparison");
            var oldNote=Path.Combine(Notes.Folder,"legacy.txt");
            Settings.SetString("noteColor:legacy.txt","2");
            Check(Notes.ColorOf(oldNote)==2,"Legacy colour lost");
            Notes.Forget(oldNote);
            Check(Notes.ColorOf(oldNote)==0,"Legacy colour reappeared");
            try { Settings.Commit(first,s=>s.WriteByte(0),false,true); throw new Exception("Overwrote another file"); }
            catch(IOException) {}
            Check(Notes.Read(first)==original,"Write collision");
            Console.WriteLine("PASS one-million-character note, distinct colours, full text preserved and atomic create collision.");
        }
    }
}
#endif
