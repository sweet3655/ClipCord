#if TEST_SOUNDS
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
namespace CordShelf {
    // Substitute only the user prompt, recycle service and audio sink in this separate test executable.
    internal static class Prompts {
        public static bool yes;
        internal static MessageBoxResult Show(Window owner, string text, string title,MessageBoxButton buttons, MessageBoxImage icon, MessageBoxResult defaultButton=MessageBoxResult.None){
            return yes?MessageBoxResult.Yes:MessageBoxResult.No;
        }
    }
    internal static class SafeRecycle {
        public static int calls,failAt;
        public static string Send(string file){if(++calls==failAt)throw new IOException("test");return null;}
    }
    internal class SoundPlayer {
        internal static int plays;
        internal Stream Stream;
        internal SoundPlayer(Stream s){Stream=s;}
        internal void Play(){plays++;}
        internal void Dispose(){}
    }
    internal static class CountAudit {
        static void Run(string mode,int expected,int selected=0,bool cross=false,bool clear=false,bool mute=false,bool cancel=false,int failAt=0) {
            Settings.Pegged=new string[0];var l=new Line();l.SoundOn=!mute;
            for(int i=0;i<4;i++) {
                var f=Path.Combine(Settings.Dir,"photo"+i+".png");
                if(!File.Exists(f))using(var b=new System.Drawing.Bitmap(124,96)){b.Save(f,System.Drawing.Imaging.ImageFormat.Png);}
                var id=l.Hang(f,true); if(i<selected)l.TogglePicture(id);
            }
            SoundPlayer.plays=0;SafeRecycle.calls=0;SafeRecycle.failAt=failAt;Prompts.yes=!cancel;
            if(clear){
                l.Clear();var frame=new DispatcherFrame();var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(870)};
                t.Tick+=delegate{t.Stop();frame.Continue=false;};t.Start();Dispatcher.PushFrame(frame);
            }
            else if(cross)l.Cross(l.Items[0].Id);else l.RecycleVisible();
            int sounds = expected > 0 && !mute ? 1 : 0;
            if (4-l.LiveCount != expected || SoundPlayer.plays != sounds)
                throw new Exception(mode+" removed "+(4-l.LiveCount)+" played "+SoundPlayer.plays);
            Console.WriteLine("PASS sound {0,-21} start=4 selected={1} recycleAttempts={2} removed={3} playCalls={4}",mode,selected,SafeRecycle.calls,4-l.LiveCount,SoundPlayer.plays);
        }
        [STAThread]public static void Main(){
#if !TEST_CORDSHELF
#error Requires isolated settings
#endif
            Directory.CreateDirectory(Settings.Dir);
            Console.WriteLine("Isolated Line/Sounds. Prompt, recycling and SoundPlayer are test doubles. No real playback or deletion.");
            try
            {
                Run("recycle all",4);
                Run("recycle selected",3,3);
                Run("selected cross",2,2,true);
                Run("single cross",1,0,true);
                Run("take all down",4,clear:true);
                Run("cancel",0,cancel:true);
                Run("mute",4,mute:true);
                Run("fail on first",0,failAt:1);
                Run("fail on third",2,failAt:3);
            }
            finally
            {
                Sounds.Shutdown();
                for (int i=0;i<4;i++) File.Delete(Path.Combine(Settings.Dir,"photo"+i+".png"));
                File.Delete(Path.Combine(Settings.Dir,"settings.ini"));
                File.Delete(Path.Combine(Settings.Dir,"pegged.txt"));
                if (Directory.GetFileSystemEntries(Settings.Dir).Length==0) Directory.Delete(Settings.Dir);
            }
        }
    }
}
#endif
