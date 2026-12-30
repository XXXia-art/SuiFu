using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forms=System.Windows.Forms;
using Brush=System.Windows.Media.Brush;
using Point=System.Windows.Point;
using Color=System.Windows.Media.Color;
using Image=System.Windows.Controls.Image;

namespace SuiFu {
    // This is a single modeless desktop window. The hardware button is
    // deliberately non-activating so a click leaves WeChat in front.
    internal sealed class Island:IIsland {
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hgt,uint options);
        readonly ShortcutPort port;
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly Forms.ToolStripMenuItem toggle,reopen;
        readonly Icon icon;
        readonly Window window;
        readonly PocketArt art=new PocketArt();
        readonly StackPanel editKeys,tools,pager,warning;
        readonly Forms.Timer linger=new Forms.Timer();
        readonly TextBlock tip,live;
        readonly Canvas label;
        readonly Grid settings;
        readonly Button edit,reset,head,stud,prev,next;
        readonly ToggleButton power;
        readonly PowerSwitch enabledSwitch;
        readonly TranslateTransform paperOffset=new TranslateTransform(),toolOffset=new TranslateTransform();
        readonly RectangleGeometry paperClip=new RectangleGeometry();
        readonly RotateTransform studTurn=new RotateTransform();
        readonly ScaleTransform studSize=new ScaleTransform();
        readonly TranslateTransform studOffset=new TranslateTransform();
        readonly Canvas cards;
        readonly Image metal;
        HwndSource source;
        ToolTip openTip;
        bool capturing,restore,disposed,placed,clicking,reviewing;
        int page,generation;
        Point? drag;
        System.Drawing.Point anchor;
        PocketBatch displayed;
        PocketState Mode{get{return art.State;}}
        bool Open{get{return Mode==PocketState.Settings;}}
        bool AwaitingPdf{get{return displayed!=null&&displayed.NeedsReference;}}
        bool Announcing{get{return Mode==PocketState.Warning||Mode==PocketState.Loaded||Mode==PocketState.Sealed;}}
        public bool Recording{get;private set;}
        static Brush Paint(byte r,byte g,byte b){
            var brush=new SolidColorBrush(Color.FromRgb(r,g,b));brush.Freeze();return brush;
        }
        T Part<T>(string name) where T:class{return (T)window.FindName(name);}
        static void Place(FrameworkElement part,double x,double y){
            Canvas.SetLeft(part,x);Canvas.SetTop(part,y);
        }
        ToolTip SlipTip(string text){
            var annotation=new ToolTip{Content=new TextBlock{
                Text=text,FontFamily=window.FontFamily,FontSize=12.5,MaxWidth=284,
                TextWrapping=TextWrapping.Wrap,Foreground=SystemParameters.HighContrast?
                    System.Windows.SystemColors.InfoTextBrush:Paint(19,41,74)
            }};
            if(!SystemParameters.HighContrast)annotation.Style=(Style)window.Resources["SlipTip"];
            annotation.Opened+=(s,e)=>{
                if(disposed||capturing||!window.IsVisible)annotation.IsOpen=false;
                else openTip=annotation;
            };
            annotation.Closed+=(s,e)=>{if(openTip==annotation)openTip=null;};
            return annotation;
        }
        void CloseTip(){
            if(openTip!=null)openTip.IsOpen=false;
            openTip=null;
        }
        void Describe(Button btn,string title){
            btn.ToolTip=SlipTip(title);AutomationProperties.SetName(btn,title);
        }
        public Island(ShortcutPort controller){
            port=controller;
            using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("Island"))
                window=(Window)XamlReader.Load(data);
            Part<Canvas>("Root").Children.Insert(0,art);
            editKeys=Part<StackPanel>("EditKeys");cards=Part<Canvas>("Cards");
            label=Part<Canvas>("Label");live=Part<TextBlock>("Live");
            tip=Part<TextBlock>("Tip");power=Part<ToggleButton>("Power");enabledSwitch=new PowerSwitch(power);
            head=Part<Button>("Head");edit=Part<Button>("Edit");stud=Part<Button>("Stud");metal=Part<Image>("Metal");
            settings=Part<Grid>("Settings");tools=Part<StackPanel>("Tools");pager=Part<StackPanel>("Pager");
            prev=Part<Button>("Prev");next=Part<Button>("Next");warning=Part<StackPanel>("Warning");
            reset=Part<Button>("Reset");
            reset.ToolTip=SlipTip("恢复默认快捷键");
            settings.RenderTransform=paperOffset;settings.Clip=paperClip;
            tools.RenderTransform=toolOffset;
            if(SystemParameters.HighContrast){
                TextElement.SetForeground(settings,System.Windows.SystemColors.WindowTextBrush);
                reset.Foreground=System.Windows.SystemColors.HotTrackBrush;
                tip.Foreground=System.Windows.SystemColors.WindowTextBrush;
            }
            var hardware=new TransformGroup();
            hardware.Children.Add(studTurn);hardware.Children.Add(studSize);hardware.Children.Add(studOffset);
            stud.RenderTransform=hardware;stud.RenderTransformOrigin=new Point(.5,.5);
            art.SheetChanged+=PositionSettings;
            edit.ToolTip=SlipTip("按下新的组合键");
            prev.ToolTip=SlipTip("上一页");next.ToolTip=SlipTip("下一页");
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
            window.SourceInitialized+=(s,e)=>{
                source=(HwndSource)PresentationSource.FromVisual(window);source.AddHook(Hook);
            };
            linger.Tick+=(s,e)=>{
                if(clicking||window.IsMouseOver||drag.HasValue)return;
                Fold();
            };
            head.Click+=(s,e)=>{
                if(clicking)return;
                if(Open)CloseSettings();
                else if(Mode==PocketState.Sealed&&port.IsCurrent(displayed))Present(PocketState.Loaded);
                else if(Mode==PocketState.Loaded)Fold();
                else ShowSettings();
            };
            head.PreviewMouseLeftButtonDown+=(s,e)=>drag=e.GetPosition(window);
            head.PreviewMouseLeftButtonUp+=(s,e)=>drag=null;
            head.PreviewMouseMove+=Drag;
            stud.Click+=(s,e)=>PressStud();
            PressFeedback(stud,metal,.93,1.035);
            PressFeedback(edit,editKeys,.97);
            PressFeedback(reset,reset,.92);
            PressFeedback(Part<Button>("Minimize"),Part<Button>("Minimize"),.97);
            PressFeedback(Part<Button>("Quit"),Part<Button>("Quit"),.97);
            prev.Click+=(s,e)=>Turn(-1);next.Click+=(s,e)=>Turn(1);
            window.PreviewMouseWheel+=(s,e)=>{
                if(Mode==PocketState.Loaded&&displayed.Pages>1){
                    Turn(e.Delta<0?1:-1);e.Handled=true;
                }
            };
            window.PreviewMouseRightButtonUp+=(s,e)=>{if(!Open&&!clicking)ShowSettings();e.Handled=true;};
            edit.Click+=(s,e)=>{if(Recording)Sync(null);else Record();};
            power.Click+=(s,e)=>Change(!port.Active,port.Binding);
            reset.Click+=(s,e)=>{
                Change(port.Active,Chord.Default);
                if(!reset.IsVisible)edit.Focus();
            };
            Part<Button>("Minimize").Click+=(s,e)=>Hide();
            Part<Button>("Quit").Click+=(s,e)=>port.Shutdown();
            window.PreviewKeyDown+=KeyDown;
            window.Deactivated+=(s,e)=>{drag=null;if(!capturing&&!disposed&&window.IsVisible&&Open)CloseSettings();};
            window.Closing+=(s,e)=>{if(!disposed){e.Cancel=true;window.Dispatcher.BeginInvoke((Action)Hide);}};
            menu.Items.Add("显示随附",null,(s,e)=>Reveal());
            menu.Items.Add("快捷键设置",null,(s,e)=>ShowSettings());
            reopen=new Forms.ToolStripMenuItem("查看上次复制",null,(s,e)=>ReviewLast());
            menu.Items.Add(reopen);
            toggle=new Forms.ToolStripMenuItem("暂停快捷键",null,(s,e)=>Change(!port.Active,port.Binding));
            menu.Items.Add(toggle);
            menu.Opening+=(s,e)=>{
                reopen.Enabled=port.IsCurrent(port.Last)&&!clicking;
                reopen.Text=port.Last!=null&&port.Last.NeedsReference?"核对待复制的 PDF":"查看上次复制";
            };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出随附",null,(s,e)=>port.Shutdown());
            icon=Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            tray.Icon=icon??SystemIcons.Application;tray.ContextMenuStrip=menu;
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Reveal();};
            tray.Text="随附";tray.Visible=true;
        }
        IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x21&&!Open){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            if(msg==0x84&&!disposed){ // Let the unused reserves and shadows click through.
                var p=window.PointFromScreen(new Point(unchecked((short)(l.ToInt64()&0xffff)),unchecked((short)(l.ToInt64()>>16))));
                bool hit=p.X>=art.X&&p.X<PocketArt.R&&p.Y>=art.Y&&p.Y<PocketArt.B;
                if(Open||art.SheetLevel>0){
                    bool leather=p.X>=art.SheetLeft-17&&p.X<PocketArt.R&&p.Y>=art.Lip-29&&p.Y<PocketArt.B;
                    bool sheet=p.X>=art.SheetLeft&&p.X<=PocketArt.R-17&&p.Y>=art.SheetTop&&p.Y<art.Lip;
                    hit=leather||sheet;
                }else if(!hit&&p.Y<art.Y&&p.Y>=art.Y-art.Above){
                    if(Mode==PocketState.Warning)hit=p.X>=art.X+17&&p.X<=PocketArt.R-17;
                    if(Mode==PocketState.Loaded){
                        foreach(FrameworkElement item in cards.Children){
                            if(p.X>=Canvas.GetLeft(item)&&p.X<=Canvas.GetLeft(item)+item.Width&&p.Y>=Canvas.GetTop(item)){
                                hit=true;break;
                            }
                        }
                    }
                }
                if(!hit){handled=true;return new IntPtr(-1);}
            }
            return IntPtr.Zero;
        }
        void Change(bool enabled,Chord binding){
            if(!capturing&&!disposed&&!clicking)port.Change(enabled,binding);
        }
        void Drag(object sender,MouseEventArgs e){
            if(!drag.HasValue||e.LeftButton!=MouseButtonState.Pressed)return;
            var p=e.GetPosition(window)-drag.Value;
            if(Math.Abs(p.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            drag=null;Mouse.Capture(null);
            try{window.DragMove();}catch(InvalidOperationException){}
            Constrain(true);
        }
        // Constrain the painted area only. The right edge is the anchor. No
        // cursor-following and no moving window on individual animation frames.
        void Constrain(bool moved=false){
            if(!window.IsVisible||source==null)return;
            IntPtr hwnd=source.Handle;
            Win.Rect b;
            if(!Win.GetWindowRect(hwnd,out b))return;
            double s=source.CompositionTarget.TransformToDevice.M11;
            if(moved)anchor=new System.Drawing.Point(b.left+(int)Math.Round(PocketArt.R*s),b.top+(int)Math.Round(PocketArt.B*s));
            int right=anchor.X,bottom=anchor.Y;
            var monitor=placed?Forms.Screen.FromPoint(new System.Drawing.Point(right-(int)(30*s),bottom-(int)(34*s))):Forms.Screen.FromPoint(Forms.Cursor.Position);
            var work=monitor.WorkingArea;
            if(!placed){
                right=work.Right-(int)(32*s);
                bottom=work.Top+(int)((84+PocketArt.SettingsRise+13)*s);
                anchor=new System.Drawing.Point(right,bottom);
            }
            int x=Math.Min(work.Right-(int)(13*s),Math.Max(work.Left+(int)((art.BodyWidth+13)*s),right));
            int y=Math.Min(work.Bottom-(int)(19*s),Math.Max(work.Top+(int)((art.BodyHeight+art.Above+13)*s),bottom));
            if(moved||Open)anchor=new System.Drawing.Point(x,y);
            placed=true;
            SetWindowPos(hwnd,IntPtr.Zero,x-(int)Math.Round(PocketArt.R*s),y-(int)Math.Round(PocketArt.B*s),0,0,0x15);
        }
        static void Fade(FrameworkElement el,int delay,bool animate){
            el.BeginAnimation(UIElement.OpacityProperty,null);el.Opacity=1;
            if(!animate||!PocketArt.Motion)return;
            var frames=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
            frames.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay+105))));
            el.BeginAnimation(UIElement.OpacityProperty,frames);
        }
        static void Visible(UIElement element,bool on){element.Visibility=on?Visibility.Visible:Visibility.Collapsed;}
        static void PressFeedback(Button button,FrameworkElement face,double down,double hover=1){
            var scale=new ScaleTransform();
            face.RenderTransformOrigin=new Point(.5,.5);face.RenderTransform=scale;
            var motion=new Spring(.115,v=>scale.ScaleX=scale.ScaleY=1+v);
            button.MouseEnter+=(s,e)=>motion.To((button.IsPressed?down:hover)-1,true);
            button.MouseLeave+=(s,e)=>motion.To(0,true);
            button.PreviewMouseLeftButtonDown+=(s,e)=>motion.To(down-1,true);
            button.LostMouseCapture+=(s,e)=>motion.To(button.IsMouseOver?hover-1:0,true);
            button.IsVisibleChanged+=(s,e)=>{if(!button.IsVisible)motion.To(0,false);};
        }
        void PositionSettings(){
            double level=art.SheetLevel,expanded=art.Expansion;
            bool drawn=Open||level>0;
            Visible(settings,drawn);Visible(tools,drawn);
            settings.IsHitTestVisible=Open&&level>.5;
            tools.IsHitTestVisible=Open&&expanded>.71;
            settings.IsEnabled=tools.IsEnabled=Open;
            paperOffset.X=art.SheetLeft+18-Canvas.GetLeft(settings);
            paperOffset.Y=art.SheetTop-Canvas.GetTop(settings);
            paperClip.Rect=new Rect(-6,0,286,Math.Max(0,art.Lip-art.SheetTop-1));
            settings.Opacity=Math.Max(0,Math.Min(1,(level-.5)*3));
            toolOffset.X=art.SheetLeft-233;
            toolOffset.Y=art.Lip-177;
            tools.Opacity=Math.Max(0,Math.Min(1,(expanded-.71)*4.5));
            // The plus turns into the close mark around the same pivot.
            if(Open||Mode==PocketState.Idle){
                double size=28+8*expanded;
                studTurn.Angle=45*level;
                studSize.ScaleX=studSize.ScaleY=size/(Open?36:28);
                studOffset.X=6*((Open?1:0)-expanded);
                studOffset.Y=5*((Open?1:0)-expanded);
                metal.Source=PocketArt.Sprite("plus");
            }else{
                studTurn.Angle=studOffset.X=studOffset.Y=0;
                studSize.ScaleX=studSize.ScaleY=1;
            }
        }
        void Turn(int delta){
            if(!clicking&&Mode==PocketState.Loaded&&page+delta>=0&&page+delta<displayed.Pages){
                page+=delta;Present(PocketState.Loaded);
            }
        }
        void LoadPreview(PocketBatch batch,int index,ToolTip tip){
            var task=batch.RequestThumbnail(index);
            if(task==null)return;
            int ticket=generation;
            var dispatcher=window.Dispatcher;
            Action show=()=>{
                if(disposed||capturing||ticket!=generation||batch!=displayed||Mode!=PocketState.Loaded)return;
                var bitmap=batch.Thumbnail(index);
                if(bitmap==null)return;
                var name=(TextBlock)tip.Content;tip.Content=null;
                var panel=new StackPanel();
                var picture=new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxWidth=262,MaxHeight=310,
                    Margin=new Thickness(0,5,0,7),HorizontalAlignment=HorizontalAlignment.Center};
                RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
                name.HorizontalAlignment=HorizontalAlignment.Center;
                panel.Children.Add(picture);panel.Children.Add(name);tip.Content=panel;
                art.InvalidateVisual();
            };
            if(task.IsCompleted)show();
            else task.ConfigureAwait(false).GetAwaiter().OnCompleted(()=>{
                if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(show);
            });
        }
        void DrawCards(bool shown){
            cards.Children.Clear();
            bool many=shown&&displayed.Pages>1;
            Visible(pager,many);
            if(!shown)return;
            var ids=displayed.Visible(page);
            for(int i=0;i<ids.Length;i++){
                var index=ids[i];
                var tip=SlipTip(displayed.Name(index));
                var hit=new Border{Width=76,Height=PocketArt.Rise(index)+30,Background=System.Windows.Media.Brushes.Transparent,ToolTip=tip};
                ToolTipService.SetInitialShowDelay(hit,220);
                AutomationProperties.SetName(hit,displayed.Name(index));
                Place(hit,art.X+PocketBatch.Left(ids.Length,i),art.Y-PocketArt.Rise(index));
                cards.Children.Add(hit);
                LoadPreview(displayed,index,tip);
            }
            if(!many)return;
            prev.IsEnabled=page>0;next.IsEnabled=page+1<displayed.Pages;
            Part<TextBlock>("PageNo").Text=(page+1)+" / "+displayed.Pages;
        }
        void Caption(string text,bool compact=false){
            label.Tag=text;Visible(label,text.Length!=0);
            if(text.Length==0)return;
            var family=new System.Windows.Media.FontFamily("Microsoft YaHei UI, Microsoft YaHei, Noto Sans CJK SC, Segoe UI, DejaVu Sans");
            var face=new Typeface(family,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
            bool narrow=Mode==PocketState.Loaded&&art.BodyWidth<300&&displayed.Pages>1;
            var formatted=new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,face,compact?14:narrow?15:17,System.Windows.Media.Brushes.White,1);
            var g=formatted.BuildGeometry(new Point(0,0));g.Freeze();
            Part<System.Windows.Shapes.Path>("Imprint").Data=g;
            Part<System.Windows.Shapes.Path>("Ivory").Data=g;
            Place(label,art.X+(compact||narrow?19:23)-g.Bounds.Left,(compact?208:202)-g.Bounds.Top-g.Bounds.Height/2);
        }
        void Present(PocketState mode,bool animate=true){
            if(disposed||capturing)return;
            CloseTip();generation++;linger.Stop();drag=null;clicking=false;
            if(mode!=PocketState.Settings)Recording=false;
            if(mode!=PocketState.Loaded)reviewing=false;
            bool sealedBag=mode==PocketState.Sealed,idle=mode==PocketState.Idle;
            bool compact=idle||sealedBag,loaded=mode==PocketState.Loaded,alert=mode==PocketState.Warning;
            art.Show(mode,displayed,page,animate);
            Visible(warning,alert);
            if(!Open)enabledSwitch.Finish();
            if(alert)Fade(warning,135,animate);
            DrawCards(loaded);
            Place(head,art.X,art.Y);head.Width=art.BodyWidth;head.Height=art.BodyHeight;
            Describe(head,Open?"收起设置，拖动可移动":loaded?
                (AwaitingPdf?"未复制。请点金属扣，选择从同一条消息另存的 PDF。":
                reviewing?"收起上次复制，右键设置":"合上文件袋，右键设置"):sealedBag?
                "重新查看本次文件，右键设置":"随附  ·  点袋身设置，拖动可移动");
            string title=idle?(port.Active?"在微信中选段  ·  "+port.Binding:"设置截取快捷键"):loaded?
                (AwaitingPdf?"选择原 PDF 核对，通过后复制全部 "+displayed.Count+" 项":"再次复制全部 "+displayed.Count+" 项"):Open?"收起设置":sealedBag?"查看本次文件":"收起提示";
            stud.IsEnabled=true;
            Describe(stud,title);
            metal.Source=PocketArt.Sprite(idle?"plus":loaded?"copy":sealedBag?"stud":"dismiss");
            metal.Width=metal.Height=compact?28:36;
            Place(stud,compact?512:506,compact?186:181);
            PositionSettings();
            string caption=idle?(port.Active?"":"已暂停"):loaded?(AwaitingPdf?"核对 PDF":"共 "+displayed.Count+" 项"):
                sealedBag?"已复制":alert?"请核对":"";
            Caption(caption,compact);Fade(label,sealedBag?184:98,animate);
            live.Text=loaded?(AwaitingPdf?"尚未复制。点金属扣选择原 PDF 进行核对。":
                (reviewing?"上次复制，共 ":"已复制，共 ")+displayed.Count+" 项"):alert?Part<TextBlock>("Summary").Text:caption;
            if(!window.IsVisible)window.Show();
            Constrain();
            if(Announcing){
                linger.Interval=alert?6200:sealedBag?1850:displayed.Pages>1?6400:3200;
                if(!loaded||!AwaitingPdf)linger.Start();
            }
        }
        string[] PickReferences(PocketBatch batch){
            var slots=batch.ReferenceSlots();
            var refs=new string[slots.Length];
            for(int i=0;i<slots.Length;i++){
                if(!port.IsCurrent(batch))return null;
                var picker=new Microsoft.Win32.OpenFileDialog{
                    Title="选择原件核对 · "+batch.Name(slots[i])+"  ("+(i+1)+"/"+slots.Length+")",
                    Filter="PDF 原件 (*.pdf)|*.pdf",CheckFileExists=true,Multiselect=false,
                    DereferenceLinks=false,RestoreDirectory=true
                };
                if(picker.ShowDialog(window)!=true)return null;
                refs[i]=picker.FileName;
            }
            return refs;
        }
        async void PressStud(){
            if(disposed||capturing||clicking)return;
            switch(Mode){
                case PocketState.Idle:
                    if(port.Active)port.CaptureFromButton();else ShowSettings();
                    break;
                case PocketState.Settings:CloseSettings();break;
                case PocketState.Warning:Finish();break;
                case PocketState.Sealed:Present(PocketState.Loaded);break;
                case PocketState.Loaded:
                    int ticket=generation;
                    clicking=true;stud.IsEnabled=false;Caption("核对中");
                    var dispatcher=window.Dispatcher;
                    var selected=displayed;
                    bool pending=AwaitingPdf;
                    uint before=Win.GetClipboardSequenceNumber();
                    string[] refs=null;
                    if(pending){
                        try{refs=PickReferences(selected);}
                        catch(Exception){
                            if(!disposed&&!capturing&&ticket==generation)Alert("无法打开 PDF 选择框。请从托盘重新核对。");
                            return;
                        }
                        if(disposed||capturing||ticket!=generation)return;
                        if(refs==null){Present(PocketState.Loaded,false);return;}
                    }
                    bool ok=await port.CopyAgain(selected,refs,before).ConfigureAwait(false);
                    // A file check can finish on a pool thread, even when the
                    // button originally belonged to the WinForms message pump.
                    if(dispatcher.HasShutdownStarted)return;
                    _=dispatcher.BeginInvoke((Action)(()=>{
                        if(ticket!=generation||disposed||capturing)return;
                        clicking=false;stud.IsEnabled=true;
                        if(ok)Present(PocketState.Sealed);
                        else if(pending)Alert("原件未能匹配或剪贴板已变。请从托盘重新核对 PDF。");
                        else Alert("文件或剪贴板已变化，未再次复制。请重新选取聊天。");
                    }));
                    break;
            }
        }
        static void DrawKeys(StackPanel host,string[] labels,bool listening){
            host.Children.Clear();
            bool compact=labels.Length==4;
            bool contrast=SystemParameters.HighContrast;
            foreach(var text in labels){
                var label=new TextBlock{
                    Text=text,FontSize=12.5,FontWeight=listening?FontWeights.Normal:FontWeights.Medium,
                    Foreground=contrast?System.Windows.SystemColors.WindowTextBrush:
                        listening?Paint(0,91,196):Paint(39,39,43),
                    TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center
                };
                host.Children.Add(new Border{
                    Background=contrast?System.Windows.SystemColors.WindowBrush:
                        listening?Paint(231,242,255):Paint(255,255,255),
                    BorderBrush=contrast?System.Windows.SystemColors.WindowTextBrush:
                        listening?Paint(60,138,233):Paint(216,217,223),
                    BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),
                    Height=26,MinWidth=compact?24:27,Padding=new Thickness(compact?4:7,0,compact?4:7,0),
                    Margin=new Thickness(2,0,2,0),Child=label,
                    Effect=contrast?null:new System.Windows.Media.Effects.DropShadowEffect{
                        Color=Color.FromRgb(30,36,52),Direction=270,BlurRadius=2,ShadowDepth=1,Opacity=.10
                    }
                });
            }
        }
        void Note(string message){
            tip.Text=message??"";
            Visible(tip,tip.Text.Length>0);
        }
        public void Sync(string error){
            if(disposed||capturing)return;
            Recording=false;
            DrawKeys(editKeys,port.Binding.Labels(),false);
            enabledSwitch.Set(port.Active,Open&&window.IsVisible);
            toggle.Text=port.Active?"暂停快捷键":"启用快捷键";
            power.ToolTip=SlipTip(toggle.Text);
            Visible(reset,!port.Binding.Equals(Chord.Default));
            tray.Text="随附  ·  "+(port.Active?port.Binding.ToString():"已暂停");
            AutomationProperties.SetName(edit,"修改截取快捷键，当前 "+port.Binding);
            Note(error);
            if(error!=null){
                if(!Open)Present(PocketState.Settings);
                return;
            }
            if(!Open&&window.IsVisible)Present(PocketState.Idle,false);
        }
        void ShowSettings(){
            if(disposed||capturing||clicking)return;
            Present(PocketState.Settings);Sync(null);
            window.Activate();power.Focus();
        }
        void CloseSettings(){
            if(Recording)Sync(null);
            Present(PocketState.Idle);
            // A modeless activated WPF editor can otherwise keep focus after
            // it folds. Restore the previous foreground application normally.
            if(window.IsActive){window.Hide();window.Show();Constrain();}
        }
        void Record(){
            Recording=true;
            DrawKeys(editKeys,new[]{"请按组合键"},true);
            Visible(reset,false);
            AutomationProperties.SetName(edit,"请按组合键，按 Esc 取消");
            Note(null);
            window.Activate();edit.Focus();
        }
        void KeyDown(object sender,KeyEventArgs e){
            Key key=e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key;
            if(key==Key.Escape){
                if(Recording)Sync(null);else if(Open)CloseSettings();else if(Announcing)Finish();else Hide();
                e.Handled=true;return;
            }
            if(!Recording){
                if(Mode==PocketState.Loaded&&(key==Key.Left||key==Key.Right)){
                    Turn(key==Key.Right?1:-1);e.Handled=true;
                }
                return;
            }
            e.Handled=true;
            if(e.IsRepeat||key==Key.LeftCtrl||key==Key.RightCtrl||key==Key.LeftShift||key==Key.RightShift||
               key==Key.LeftAlt||key==Key.RightAlt||key==Key.LWin||key==Key.RWin)return;
            var next=new Chord((uint)Keyboard.Modifiers,(uint)KeyInterop.VirtualKeyFromKey(key));
            if(!next.Valid){Note("试试 Ctrl + Alt 加字母、数字或 F 键");return;}
            Change(port.Active,next);
        }
        public void Reveal(){
            if(disposed||capturing||clicking)return;
            if(Open&&window.IsVisible){Constrain();return;}
            Present(PocketState.Idle,false);
        }
        void Hide(){
            if(disposed)return;
            CloseTip();generation++;linger.Stop();drag=null;clicking=false;
            cards.Children.Clear();
            reviewing=false;Recording=false;displayed=null;art.Show(PocketState.Idle,null,0,false);window.Hide();
        }
        void ReviewLast(){
            if(!port.IsCurrent(port.Last)||disposed||clicking||capturing)return;
            if(!Announcing)restore=window.IsVisible;
            displayed=port.Last;page=0;reviewing=true;Present(PocketState.Loaded);
        }
        void Fold(){
            // Opening the history entry must not announce a new clipboard
            // write. The stud can explicitly re-publish a verified set.
            if(Mode==PocketState.Loaded&&!reviewing&&!AwaitingPdf)Present(PocketState.Sealed);
            else Finish();
        }
        void Finish(){
            if(!Announcing||disposed)return;
            displayed=null;
            if(restore)Present(PocketState.Idle);else Hide();
        }
        void Alert(string message){
            Part<TextBlock>("Reason").Text=message.Contains("请在微信")?"先打开微信聊天":message.Contains("仅复制长图")?"附件未经核对":
                message.Contains("已暂存")?"已暂存，未整批复制":"未完成复制";
            Part<TextBlock>("Summary").Text=message.Contains("请在微信")?
                "回到微信，点加号或按 "+port.Binding.ToString().Replace(" ","\u00a0")+"。":message;
            Present(PocketState.Warning);
        }
        public void SetCapturing(bool active,string message=null,bool warn=false){
            if(disposed||capturing==active)return;
            capturing=active;
            if(active){
                if(!Announcing||!window.IsVisible)restore=window.IsVisible;
                menu.Close();toggle.Enabled=false;
                Hide();
            }else{
                toggle.Enabled=true;
                if(!string.IsNullOrEmpty(message)){
                    if(!port.IsCurrent(port.Last)||(warn&&!port.Last.NeedsReference))Alert(message);
                    else{displayed=port.Last;page=0;Present(PocketState.Loaded);}
                }else if(restore)Reveal();
            }
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;CloseTip();generation++;art.SheetChanged-=PositionSettings;art.Stop();enabledSwitch.Finish();
            linger.Stop();linger.Dispose();
            if(source!=null&&!source.IsDisposed)source.RemoveHook(Hook);
            tray.Visible=false;tray.Dispose();menu.Dispose();icon?.Dispose();
            window.Close();
        }
    }
}
