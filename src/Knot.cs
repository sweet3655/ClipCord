using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CordShelf
{
    // Width is in device-independent pixels. The centre follows the monitor.
    internal sealed class DropZone
    {
        const string Key = "dropZone";
        public double Fraction = .70, Width = 220;
        public static DropZone Read()
        {
            var z = new DropZone();
            string[] parts = (Settings.GetString(Key) ?? "").Split(',');
            double x, w;
            if (parts.Length == 2 &&
                double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out w) &&
                x >= 0 && x <= 1 && w >= 140 && w <= 640)
            { z.Fraction = x; z.Width = w; }
            return z;
        }

        public void Save()
        {
            Settings.SetString(Key, Fraction.ToString("R", CultureInfo.InvariantCulture) + "," +
                Width.ToString("R", CultureInfo.InvariantCulture));
        }

        public Rect Bounds(double screen)
        {
            double width = Math.Min(Math.Max(0, screen - 24), Width);
            double left = Math.Max(12, Math.Min(screen - width - 12, screen * Fraction - width / 2));
            double top = Math.Max(3, Layout.RopeY(left + width / 2, screen) - 39);
            return new Rect(left, top, width, 78);
        }

        public void Change(double screen, Rect start, double delta, int edge)
        {
            if (screen < 164) return;
            double center = start.Left + start.Width / 2;
            Width = start.Width;
            if (edge == 0) center += delta;
            else Width = Math.Round(Math.Max(140, Math.Min(Math.Min(640, 2 * (Math.Min(center, screen-center)-12)),
                                                          start.Width + 2 * edge * delta)));
            Fraction = Math.Max(12 + Width/2, Math.Min(screen-12-Width/2, center)) / screen;
        }
    }

    partial class LineWindow
    {
        internal static string EditTitle { get { return Loc.L("Adjust drop zone", "Ajustar zona de entrega", "调整挂载区"); } }
        internal static string ResetTitle { get { return Loc.L("Restore default", "Restablecer", "恢复默认"); } }
        static SolidColorBrush Paint(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r,g,b));
            brush.Freeze();
            return brush;
        }
        static readonly Brush navy = Paint(17,47,71), jade = Paint(0,119,109), seafoam = Paint(240,255,250);
        readonly Border knot = new Border { Width=24, Height=24, Background=jade, CornerRadius=new CornerRadius(12),
            BorderBrush=navy, BorderThickness=new Thickness(2), Cursor=Cursors.Hand };
        readonly Border trayBar = new Border { Background=navy, CornerRadius=new CornerRadius(15),
            Width=174, Height=64, Padding=new Thickness(5), Visibility=Visibility.Collapsed };
        readonly StackPanel tools = new StackPanel {Orientation=Orientation.Horizontal};
        readonly Border recycleButton, clearButton;
        internal static string ClearSelectionTitle { get { return Loc.L("Deselect", "Deseleccionar", "取消选择"); } }
        internal void RefreshTools()
        {
            var count = line.BatchPictures(line.HasSelection).Length;
            recycleButton.IsEnabled = count != 0;
            recycleButton.Opacity = count != 0 ? 1 : .4;
            var caption = (TextBlock)((StackPanel)recycleButton.Child).Children[1];
            caption.Text = line.HasSelection ? Loc.L("Recycle ", "Reciclar ", "回收所选 ") + count :
                Loc.L("Recycle","Reciclar","回收截图");
            clearButton.Visibility = line.HasSelection ? Visibility.Visible : Visibility.Collapsed;
            double width = line.HasSelection ? 278 : 174;
            if (width != trayBar.Width) { trayBar.Width = width; lastWidth = -1; PlaceKnot(); }
        }
        DropZone zone = DropZone.Read();
        internal Rect ZoneBounds { get { return zone.Bounds(DipWidth); } }
        internal bool EditingZone { get; private set; }
        internal bool ToolsOpen { get { return trayBar.Visibility == Visibility.Visible; } }
        internal Point KnotPoint
        {
            get
            {
                var r=ZoneBounds;
                double x=r.X+r.Width/2;
                return new Point(x, Math.Max(13,Layout.RopeY(x,DipWidth)));
            }
        }
        DateTime entered, leftAt;
        double lastWidth=-1;
        Rect toolArea;
        Canvas editor;
        Border zoneBox;
        TextBlock values;
        StackPanel commands;
        int adjusting;
        Point dragStart;
        Rect startingBox;

        static TextBlock Label(string s, double size, Brush color)
        {
            return new TextBlock { Text=s, FontSize=size, Foreground=color, FontWeight=FontWeights.SemiBold,
                HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center,
                IsHitTestVisible=false, TextAlignment=TextAlignment.Center };
        }
        static Border Chip(string title, Brush fill, Action action)
        {
            var chip=new Border { Background=fill, CornerRadius=new CornerRadius(10), Cursor=Cursors.Hand,
                Padding=new Thickness(10,7,10,7), Child=Label(title,12,Brushes.White), Margin=new Thickness(2) };
            chip.MouseEnter += delegate { chip.Opacity=.83; };
            chip.MouseLeave += delegate { chip.Opacity=1; };
            chip.MouseLeftButtonDown += (s,e)=>{ e.Handled=true; chip.CaptureMouse(); };
            chip.MouseLeftButtonUp += (s,e)=>{
                if(!chip.IsMouseCaptured) return;
                bool inside=chip.IsMouseOver;
                chip.ReleaseMouseCapture();
                e.Handled=true;
                if(inside) action();
            };
            return chip;
        }

        Border Tool(string glyph, string title, Brush color, Action action)
        {
            var chip=Chip(title,navy,action);
            chip.Width=78;
            chip.Padding=new Thickness(0);
            chip.MouseEnter += delegate { chip.Background=jade; };
            chip.MouseLeave += delegate { chip.Background=navy; };
            var contents = new StackPanel { VerticalAlignment=VerticalAlignment.Center };
            var icon=Label(glyph,17,color);
            icon.FontFamily=new FontFamily("Segoe MDL2 Assets");
            icon.Margin=new Thickness(0,0,0,3);
            contents.Children.Add(icon);
            contents.Children.Add(Label(title,11,Brushes.White));
            chip.Child=contents;
            tools.Children.Add(chip);
            return chip;
        }

        void InitKnot()
        {
            knot.Child=new System.Windows.Shapes.Path { Data=Geometry.Parse(
                "M8,5 C-2,-9 -2,19 8,5 C18,-9 18,19 8,5"), Stroke=Brushes.White,
                StrokeThickness=1.9, Stretch=Stretch.Uniform, Width=16, Height=12,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center };
            knot.ToolTip=Loc.L("Drag to move · Right-click to resize", "Arrastra para mover · Clic derecho para ajustar",
                "左键拖动移位，右键调整挂载区");
            ToolTipService.SetInitialShowDelay(knot,1600);
            ToolTipService.SetPlacement(knot,PlacementMode.Left);
            knot.MouseRightButtonUp += (s,e)=>{e.Handled=true; if(!KnotPressed) ShowZoneMenu();};
            knot.MouseLeftButtonDown += (s,e)=>{
                e.Handled=true;
                if(!EditingZone && !Gestures.IsDragging && !Gestures.MenuOpen && knot.CaptureMouse())
                    StartKnot(e.GetPosition(slider));
            };
            knot.MouseMove += (s,e)=>{
                if(KnotPressed && e.LeftButton==MouseButtonState.Pressed) MoveKnot(e.GetPosition(slider));
            };
            knot.LostMouseCapture += delegate { CancelKnot(); };
            knot.MouseLeftButtonUp += (s,e)=>{
                if (!KnotPressed) return;
                e.Handled=true;
                if ((Native.GetAsyncKeyState(0x1B)&0x8000)!=0) { CancelKnot(); return; }
                MoveKnot(e.GetPosition(slider));
                FinishKnot(true,knot.IsMouseOver);
            };
            slider.Children.Add(knot);
            trayBar.Child=tools;
            slider.Children.Add(trayBar);
            Canvas.SetZIndex(knot,110);
            Canvas.SetZIndex(trayBar,111);
        }

        internal bool KnotPressed { get; private set; }
        bool movingKnot, waitForExit;
        double originalFraction;
        int lastPercent;
        Border positionBadge;

        internal void StartKnot(Point p)
        {
            ArmFileDrop(false);
            CloseTools();
            dragStart=p;
            startingBox=ZoneBounds;
            originalFraction=zone.Fraction;
            KnotPressed=true;
            ToolTipService.SetIsEnabled(knot,false);
        }

        internal void MoveKnot(Point p)
        {
            if(!KnotPressed) return;
            double dx=p.X-dragStart.X;
            if(!movingKnot)
            {
                if(Math.Abs(dx)<SystemParameters.MinimumHorizontalDragDistance) return;
                movingKnot=true;
                lastPercent=-1;
                if(positionBadge==null)
                {
                    positionBadge=new Border { Background=navy, CornerRadius=new CornerRadius(9),
                        Width=54, Height=24, Child=Label("",12,Brushes.White), IsHitTestVisible=false };
                    Canvas.SetZIndex(positionBadge,112);
                    slider.Children.Add(positionBadge);
                }
                positionBadge.Visibility=Visibility.Visible;
            }
            // Move only the centre, preserving even a width clamped by a small screen.
            double half=startingBox.Width/2;
            double x=Math.Max(12+half,Math.Min(DipWidth-12-half,startingBox.Left+half+dx));
            double fraction=x/Math.Max(1,DipWidth);
            if(lastPercent>=0 && fraction==zone.Fraction) return;
            zone.Fraction=fraction;
            lastWidth=-1;
            PlaceKnot();
            Canvas.SetLeft(positionBadge,x-27);
            Canvas.SetTop(positionBadge,KnotPoint.Y+16);
            int percent=(int)Math.Round(zone.Fraction*100);
            if(percent!=lastPercent)
            {
                ((TextBlock)positionBadge.Child).Text=percent+"%";
                lastPercent=percent;
            }
        }

        internal void CancelKnot() { FinishKnot(false,false); }

        internal void FinishKnot(bool commit, bool inside)
        {
            if(!KnotPressed) return;
            KnotPressed=false;
            bool moved=movingKnot;
            movingKnot=false;
            waitForExit=moved || !commit;
            if(knot.IsMouseCaptured) knot.ReleaseMouseCapture();
            ToolTipService.SetIsEnabled(knot,true);
            if(!commit) RejectedDrag=true;
            if(moved)
            {
                positionBadge.Visibility=Visibility.Collapsed;
                if(commit) { if(zone.Fraction!=originalFraction) zone.Save(); }
                else { zone.Fraction=originalFraction; lastWidth=-1; PlaceKnot(); }
            }
            else if(commit && inside) OpenTools();
        }

        void PlaceKnot()
        {
            if(lastWidth==DipWidth) return;
            lastWidth=DipWidth;
            var p=KnotPoint;
            Canvas.SetLeft(knot,p.X-12); Canvas.SetTop(knot,p.Y-12);
            double x=Math.Max(2,Math.Min(DipWidth-trayBar.Width-2,p.X-trayBar.Width/2));
            toolArea=new Rect(x,p.Y+20,trayBar.Width,trayBar.Height);
            Canvas.SetLeft(trayBar,x); Canvas.SetTop(trayBar,toolArea.Top);
            if(EditingZone) DrawEditor();
        }

        internal void CloseTools()
        {
            entered=leftAt=DateTime.MinValue;
            if (ToolsOpen) trayBar.Visibility=Visibility.Collapsed;
        }

        void OpenTools()
        {
            if(ToolsOpen || EditingZone) return;
            RefreshTools();
            trayBar.Visibility=Visibility.Visible;
            trayBar.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(115)));
        }

        internal bool HoverTools(Point p, DateTime now)
        {
            PlaceKnot();
            var center=KnotPoint;
            bool hot=Math.Abs(p.X-center.X)<=14 && Math.Abs(p.Y-center.Y)<=14;
            if(waitForExit && hot) return true;
            waitForExit=false;
            bool bridge=Math.Abs(p.X-center.X)<25 && p.Y>=center.Y && p.Y<=toolArea.Top;
            if(hot || (ToolsOpen && (bridge || toolArea.Contains(p) || trayBar.IsMouseCaptureWithin)))
            {
                leftAt=DateTime.MinValue;
                if(entered==DateTime.MinValue) entered=now;
                if((now-entered).TotalMilliseconds>=140) OpenTools();
                return true;
            }
            entered=DateTime.MinValue;
            if(leftAt==DateTime.MinValue) leftAt=now;
            if(ToolsOpen && (now-leftAt).TotalMilliseconds>=245) CloseTools();
            return false;
        }

        void ShowZoneMenu()
        {
            if(Gestures.MenuOpen || Gestures.IsDragging) return;
            CloseTools(); Gestures.NotifyInteracting();
            var menu=new ContextMenu { PlacementTarget=knot, Placement=PlacementMode.Bottom };
            var adjust=new MenuItem { Header=EditTitle };
            adjust.Click += delegate { Dispatcher.BeginInvoke(new Action(BeginZoneEdit)); };
            menu.Items.Add(adjust);
            Gestures.OpenMenu(menu,knot,Handle);
        }

        void BuildEditor()
        {
            editor=new Canvas { Width=DipWidth, Height=Layout.PanelHeight };
            var host=(Canvas)Content;
            host.Children.Add(editor);
            Canvas.SetZIndex(editor,200);
            zoneBox=new Border { Height=78, CornerRadius=new CornerRadius(16), Background=seafoam,
                BorderBrush=jade,BorderThickness=new Thickness(2),Cursor=Cursors.SizeAll };
            var body=new Grid();
            zoneBox.Child=body;
            body.Children.Add(Label(Loc.L("Drag to move","Arrastra para mover","拖动移位"),14,jade));
            foreach(var side in new[]{HorizontalAlignment.Left,HorizontalAlignment.Right})
                body.Children.Add(new Border {Width=14,Height=40,CornerRadius=new CornerRadius(7), Background=jade,
                    HorizontalAlignment=side, Margin=new Thickness(-8,0,-8,0),Cursor=Cursors.SizeWE,
                    Child=Label("Ⅱ",11,Brushes.White)});
            editor.Children.Add(zoneBox);
            values=Label("",12,Brushes.White);
            var badge=new Border { Background=navy, CornerRadius=new CornerRadius(9), Child=values, Width=150, Height=29 };
            editor.Children.Add(badge);
            commands=new StackPanel {Orientation=Orientation.Horizontal};
            commands.Children.Add(Chip(ResetTitle,navy,delegate {zone=new DropZone();DrawEditor();}));
            commands.Children.Add(Chip(Loc.L("Cancel","Cancelar","取消"),navy,()=>EndZoneEdit(false)));
            commands.Children.Add(Chip(Loc.L("Done","Listo","完成"),jade,()=>EndZoneEdit(true)));
            editor.Children.Add(commands);
            zoneBox.MouseLeftButtonDown += (s,e)=>{
                e.Handled=true;
                startingBox=ZoneBounds;
                dragStart=e.GetPosition(host);
                double dx=dragStart.X-startingBox.Left;
                adjusting=dx<=17 ? -1 : dx>=startingBox.Width-17 ? 1 : 0;
                zoneBox.CaptureMouse();
            };
            zoneBox.MouseMove += (s,e)=>{
                if(!zoneBox.IsMouseCaptured) return;
                zone.Change(DipWidth,startingBox,e.GetPosition(host).X-dragStart.X,adjusting);
                DrawEditor();
            };
            zoneBox.MouseLeftButtonUp += (s,e)=>{ e.Handled=true; zoneBox.ReleaseMouseCapture(); };
        }

        void DrawEditor()
        {
            var bounds=ZoneBounds;
            double center=bounds.X+bounds.Width/2;
            editor.Width=DipWidth;
            zoneBox.Width=bounds.Width;
            Canvas.SetLeft(zoneBox,bounds.X); Canvas.SetTop(zoneBox,bounds.Y);
            values.Text=String.Format("{0:0}%    {1:0} px",center*100/Math.Max(1,DipWidth),bounds.Width*Scale);
            var badge=(Border)values.Parent;
            Canvas.SetLeft(badge,Math.Max(0,Math.Min(DipWidth-badge.Width,center-badge.Width/2))); Canvas.SetTop(badge,bounds.Bottom+7);
            commands.Measure(new Size(double.PositiveInfinity,50));
            double w=commands.DesiredSize.Width;
            Canvas.SetLeft(commands,Math.Max(2,Math.Min(DipWidth-w-2,center-w/2)));
            Canvas.SetTop(commands,bounds.Bottom+41);
        }

        internal void BeginZoneEdit()
        {
            if(!line.Revealed || Gestures.IsDragging) return;
            CancelKnot();
            Gestures.NotifyInteracting();
            CloseTools(); ArmFileDrop(false);
            if(editor==null) BuildEditor();
            EditingZone=true;
            slider.IsHitTestVisible=false;
            slider.Opacity=.35;
            editor.Visibility=Visibility.Visible;
            DrawEditor();
            SetClickThrough(false);
        }

        internal void EndZoneEdit(bool save)
        {
            if(!EditingZone) return;
            zoneBox.ReleaseMouseCapture();
            if(save) zone.Save(); else zone=DropZone.Read();
            EditingZone=false;
            editor.Visibility=Visibility.Collapsed;
            slider.IsHitTestVisible=true;
            slider.Opacity=1;
            lastWidth=-1;
            PlaceKnot();
            SetClickThrough(true);
        }
    }
}
