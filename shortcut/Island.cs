using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forms=System.Windows.Forms;
using Brush=System.Windows.Media.Brush;
using Point=System.Windows.Point;
using Color=System.Windows.Media.Color;

namespace SuiFu {
    // Only this small surface takes focus, and only on explicit interaction.
    // The normal WinForms message loop owns all hotkeys, including while hidden.
    internal sealed class Island:IIsland {
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hgt,uint options);
        readonly ShortcutPort port;
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly Forms.ToolStripMenuItem toggle;
        readonly Icon icon;
        readonly Window window;
        readonly Border shell;
        readonly StackPanel editKeys,receipt;
        readonly Grid topLine;
        readonly TextBlock summary;
        readonly Forms.Timer linger=new Forms.Timer();
        readonly TextBlock tip,state;
        readonly Grid settings;
        readonly Button edit,head;
        readonly ToggleButton power;
        readonly System.Windows.Shapes.Path chevron;
        bool open,capturing,restore,disposed,placed;
        Point? drag;
        bool announcing;
        public bool Recording{get;private set;}
        const string Hint="有附件时自动一起复制";
        static Brush Paint(byte r,byte g,byte b,byte a=255){
            var brush=new SolidColorBrush(Color.FromArgb(a,r,g,b));brush.Freeze();return brush;
        }
        T Part<T>(string name) where T:class{return (T)window.FindName(name);}
        public Island(ShortcutPort controller){
            port=controller;
            // Only the read-only resource in this executable is interpreted.
            using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("Island"))
                window=(Window)XamlReader.Load(data);
            shell=Part<Border>("Shell");editKeys=Part<StackPanel>("EditKeys");
            topLine=Part<Grid>("TopLine");receipt=Part<StackPanel>("Receipt");summary=Part<TextBlock>("Summary");
            linger.Tick+=(s,e)=>EndReceipt(false);
            tip=Part<TextBlock>("Tip");state=Part<TextBlock>("State");power=Part<ToggleButton>("Power");
            head=Part<Button>("Head");edit=Part<Button>("Edit");
            settings=Part<Grid>("Settings");chevron=Part<System.Windows.Shapes.Path>("Chevron");
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
            head.Click+=(s,e)=>Expand(!open);
            head.PreviewMouseLeftButtonDown+=(s,e)=>drag=e.GetPosition(window);
            head.PreviewMouseLeftButtonUp+=(s,e)=>drag=null;
            head.PreviewMouseMove+=Drag;
            edit.Click+=(s,e)=>{if(Recording)Sync(null);else Record();};
            power.Click+=(s,e)=>{
                bool old=port.Active;
                Change(!old,port.Binding);
                if(old==port.Active||!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast)return;
                var knob=power.Template.FindName("Knob",power) as FrameworkElement;
                if(knob==null)return;
                var shift=new TranslateTransform(port.Active?-14:14,0);
                knob.RenderTransform=shift;
                shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(145)){
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
                });
            };
            Part<Button>("Reset").Click+=(s,e)=>Change(port.Active,Chord.Default);
            Part<Button>("Minimize").Click+=(s,e)=>Hide();
            Part<Button>("Quit").Click+=(s,e)=>port.Shutdown();
            window.PreviewKeyDown+=KeyDown;
            window.Deactivated+=(s,e)=>{drag=null;if(!capturing&&!disposed&&!announcing)Expand(false);};
            window.Closing+=(s,e)=>{if(!disposed){e.Cancel=true;window.Dispatcher.BeginInvoke((Action)Hide);}};
            menu.Items.Add("显示随附",null,(s,e)=>Reveal());
            toggle=new Forms.ToolStripMenuItem("暂停快捷键",null,(s,e)=>Change(!port.Active,port.Binding));
            menu.Items.Add(toggle);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出随附",null,(s,e)=>port.Shutdown());
            icon=Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            tray.Icon=icon??SystemIcons.Application;tray.ContextMenuStrip=menu;
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Reveal();};
            tray.Text="随附";tray.Visible=true;
        }
        void Change(bool enabled,Chord binding){
            if(!capturing&&!disposed)port.Change(enabled,binding);
        }
        void Drag(object sender,MouseEventArgs e){
            if(!drag.HasValue||e.LeftButton!=MouseButtonState.Pressed)return;
            var p=e.GetPosition(window)-drag.Value;
            if(Math.Abs(p.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            drag=null;Mouse.Capture(null);
            try{window.DragMove();}catch(InvalidOperationException){}
            Constrain(false);
        }
        void Constrain(bool center){
            if(!window.IsVisible)return;
            IntPtr hwnd=new WindowInteropHelper(window).Handle;
            Win.Rect b;
            if(!Win.GetWindowRect(hwnd,out b))return;
            var work=(center?Forms.Screen.FromPoint(Forms.Cursor.Position):Forms.Screen.FromHandle(hwnd)).WorkingArea;
            int w=b.right-b.left,h=b.bottom-b.top;
            int x=center?work.Left+(work.Width-w)/2:Math.Min(work.Right-w,Math.Max(work.Left,b.left));
            int y=center?work.Top+2:Math.Min(work.Bottom-h,Math.Max(work.Top,b.top));
            SetWindowPos(hwnd,IntPtr.Zero,x,y,0,0,0x0015); // no size, Z order or activation change
        }
        static void Animate(FrameworkElement target,DependencyProperty property,double end,bool smooth){
            double start=(double)target.GetValue(property);
            target.BeginAnimation(property,null);target.SetValue(property,end);
            if(!smooth||!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast||Math.Abs(start-end)<0.1)return;
            var motion=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(195)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
            };
            target.BeginAnimation(property,motion);
        }
        void Expand(bool value,bool smooth=true){
            if(disposed)return;
            if(!value&&Recording)Sync(null);
            bool changed=value!=open;
            open=value;
            state.Visibility=value?Visibility.Visible:Visibility.Collapsed;
            settings.Visibility=state.Visibility;
            if(changed&&value){
                settings.Opacity=0;Animate(settings,UIElement.OpacityProperty,1,smooth);
            }
            head.ToolTip=value?"收起设置，拖动可移动":port.Binding+"  ·  点按设置，拖动可移动";
            System.Windows.Automation.AutomationProperties.SetName(head,value?"收起随附设置":"展开随附设置");
            chevron.RenderTransform=new RotateTransform(value?180:0);
            Animate(shell,FrameworkElement.WidthProperty,value?316:150,smooth);
            Animate(shell,FrameworkElement.HeightProperty,value?172:44,smooth);
            if(value)Constrain(false);
        }
        static void DrawKeys(StackPanel host,string[] labels,bool listening){
            host.Children.Clear();
            foreach(var text in labels){
                var label=new TextBlock{
                    Text=text,FontSize=listening?12:11.5,FontWeight=FontWeights.SemiBold,
                    Foreground=listening?Paint(122,238,211):Paint(237,237,241),
                    TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center
                };
                host.Children.Add(new Border{
                    Background=listening?Paint(89,240,196,25):Paint(255,255,255,25),
                    BorderBrush=listening?Paint(89,240,196,132):Paint(255,255,255,32),
                    BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),
                    Height=22,MinWidth=21,Padding=new Thickness(5,0,5,1),
                    Margin=new Thickness(1.5,0,1.5,0),Child=label
                });
            }
        }
        void Note(string message,bool alert){
            tip.Text=message;tip.Foreground=alert?Paint(255,192,111):Paint(177,177,186);
        }
        public void Sync(string warning){
            if(disposed)return;
            if(announcing)EndReceipt(true);
            Recording=false;
            var labels=port.Binding.Labels();
            DrawKeys(editKeys,labels,false);
            power.IsChecked=port.Active;
            power.ToolTip=toggle.Text=port.Active?"暂停快捷键":"启用快捷键";
            state.Text=port.Active?"已启用":"已暂停";
            state.Foreground=port.Active?Paint(106,230,196):Paint(185,185,195);
            tray.Text="随附  ·  "+(port.Active?port.Binding.ToString():"已暂停");
            System.Windows.Automation.AutomationProperties.SetName(edit,"修改截取快捷键，当前 "+port.Binding);
            Note(warning??Hint,warning!=null);
            if(warning!=null){Expand(true);Reveal();}
            else if(!open)Expand(false,false);
        }
        void Record(){
            Expand(true);Recording=true;
            DrawKeys(editKeys,new[]{"请按组合键"},true);
            Note("例如 Ctrl + Alt + L，按 Esc 取消",false);
            window.Activate();edit.Focus();
        }
        void KeyDown(object sender,KeyEventArgs e){
            Key key=e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key;
            if(key==Key.Escape){
                if(Recording)Sync(null);else if(open)Expand(false);else Hide();
                e.Handled=true;return;
            }
            if(!Recording)return;
            e.Handled=true;
            if(e.IsRepeat||key==Key.LeftCtrl||key==Key.RightCtrl||key==Key.LeftShift||key==Key.RightShift||
               key==Key.LeftAlt||key==Key.RightAlt||key==Key.LWin||key==Key.RWin)return;
            var next=new Chord((uint)Keyboard.Modifiers,(uint)KeyInterop.VirtualKeyFromKey(key));
            if(!next.Valid){Note("试试 Ctrl + Alt 加字母、数字或 F 键",true);return;}
            Change(port.Active,next);
        }
        public void Reveal(){
            if(disposed||capturing)return;
            if(announcing)EndReceipt(true);
            if(!window.IsVisible)window.Show();
            Constrain(!placed);placed=true;
        }
        void Hide(){
            if(disposed)return;
            if(announcing)EndReceipt(true);
            Expand(false,false);window.Hide();
        }
        void EndReceipt(bool reveal){
            linger.Stop();
            if(!announcing)return;
            announcing=false;
            receipt.Visibility=Visibility.Collapsed;
            topLine.Visibility=Visibility.Visible;
            if(!reveal&&!restore)window.Hide();
            Expand(false,restore||reveal);
        }
        void Announce(string message,bool warn){
            // Present the result in the same island. No mouse-adjacent popup
            // and no second persistent surface, including when sent to tray.
            announcing=true;
            topLine.Visibility=Visibility.Collapsed;
            receipt.Visibility=Visibility.Visible;
            Part<FrameworkElement>("Check").Visibility=warn?Visibility.Collapsed:Visibility.Visible;
            Part<FrameworkElement>("Alert").Visibility=warn?Visibility.Visible:Visibility.Collapsed;
            summary.Text=message;
            summary.Measure(new System.Windows.Size(284,double.PositiveInfinity));
            double width=Math.Min(352,Math.Max(150,Math.Ceiling(summary.DesiredSize.Width)+70));
            double height=Math.Max(44,Math.Ceiling(summary.DesiredSize.Height)+22);
            Animate(shell,FrameworkElement.WidthProperty,width,true);
            Animate(shell,FrameworkElement.HeightProperty,height,true);
            receipt.Opacity=0;Animate(receipt,UIElement.OpacityProperty,1,true);
            if(!window.IsVisible)window.Show();
            Constrain(!placed);placed=true;
            linger.Interval=warn?5500:1900;linger.Start();
        }
        public void SetCapturing(bool active,string message=null,bool warn=false){
            if(disposed||capturing==active)return;
            capturing=active;
            if(active){
                if(!announcing)restore=window.IsVisible;
                menu.Close();toggle.Enabled=false;
                Hide();
            }else{
                toggle.Enabled=true;
                if(!string.IsNullOrEmpty(message))Announce(message,warn);
                else if(restore)Reveal();
            }
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            linger.Stop();linger.Dispose();
            tray.Visible=false;tray.Dispose();menu.Dispose();icon?.Dispose();
            window.Close();
        }
    }
}
