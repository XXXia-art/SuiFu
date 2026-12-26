// Use the actual shortcut dispatcher with a single-threaded fake Windows
// message loop. The render surfaces and native OS boundary are the only fakes.
using System.Collections.Concurrent;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Automation;
using SuiFu;
using Clock=System.Windows.Forms.Timer;
namespace System.Windows.Forms {
    class CreateParams {public IntPtr Parent;public int Style,ExStyle;}
    struct Message {public int Msg;public IntPtr WParam;}
    partial class Control:IDisposable{
        protected virtual CreateParams CreateParams=>new CreateParams();
        protected virtual void WndProc(ref Message m){}
        public IntPtr ParentOfHandle=>CreateParams.Parent;
        public void Press(int id){
            var m=new Message{Msg=0x312,WParam=(IntPtr)id};WndProc(ref m);
        }
        protected virtual void Dispose(bool disposing){}
        public void Dispose(){Dispose(true);}
    }
    static class Cursor{public static System.Drawing.Point Position=new System.Drawing.Point(155,155);}
    class Screen{
        public Rectangle Bounds=>new Rectangle(0,0,1920,1080);
        public static Screen FromPoint(System.Drawing.Point a)=>new Screen();
        public static Screen FromHandle(IntPtr h)=>new Screen();
    }
    static class Application{
        public static bool Exited;
        public static void ExitThread(){Exited=true;}
    }
}
namespace SuiFu {
    internal static partial class FilesIn{
        public static int ExplicitReads;
        public static SelectionBatch Selected(IntPtr hwnd){
            ExplicitReads++;
            if(Win.scenario=="empty")throw new InvalidOperationException("请重新多选复制");
            return SelectionBatch.Load(new[]{"验收要求.pdf","导轨座-B.png"},Win.seq,10,hwnd,
                name=>new Asset(name,File.ReadAllBytes("web/media/"+name)));
        }
    }
    static class FileClipboard {
        public static readonly List<string[]> Copies=new();
        public static bool Publish(IntPtr hwnd,string[] paths,uint seq){
            if(!paths.All(File.Exists)||seq!=Win.seq||hwnd.ToInt32()!=500)throw new Exception("bad handoff");
            Copies.Add(paths);Win.seq++;return true;
        }
    }
    class Feedback:IDisposable {
        public static Feedback Current;
        public static int Total;
        public bool IsDisposed,Alert,Busy;
        public string Text;
        public Feedback(Rectangle r,Point point,string text,bool alert,bool busy,int ms){
            if(LineOverlay.Visible)throw new Exception("receipt overlaps live guide");
            if(Current!=null)throw new Exception("feedback duplicated");
            Total++;Current=this;Text=text;Alert=alert;Busy=busy;
        }
        public void Dispose(){IsDisposed=true;Current=null;}
    }
}
static class PortTests {
    public static bool On;
    public static readonly ManualResetEventSlim ResumeProvider=new(false);
    public static int Probes;
    static void Must(bool value,string reason){if(!value)throw new Exception("shortcut port: "+reason);}
    class Loop:SynchronizationContext{
        readonly BlockingCollection<Action> queue=new();
        public override void Post(SendOrPostCallback f,object state)=>queue.Add(()=>f(state));
        public void Until(Func<bool> exit){
            for(int i=0;!exit();i++){
                if(i>25||!queue.TryTake(out var next,TimeSpan.FromSeconds(4)))throw new Exception("shortcut loop stalled");
                next();
            }
        }
    }
    public static void Run(){
        On=true;
        var before=SynchronizationContext.Current;
        var loop=new Loop();
        SynchronizationContext.SetSynchronizationContext(loop);
        try{
            string home=Path.Combine("build","test-port",Guid.NewGuid().ToString("N"));
            using var port=new ShortcutPort(home);
            Meter.Current=null;LineOverlay.Current=null;Win.front=1;Win.at=535;Win.scenario="ok";
            Win.saved.Clear();Win.copied.Clear();
            port.Enable();
            Must(port.ParentOfHandle==(IntPtr)(-3)&&Win.KeysHeld.SetEquals(new[]{414,415}),"visible or extra key on startup");
            Must(Meter.Current==null&&Feedback.Total==0&&LineOverlay.Current==null&&!Directory.Exists(home),"idle work");
            void Begin(int pos){
                Win.at=pos;Win.Refresh();
                Win.Chat.Add(new AutomationElement{ControlType=ControlType.List,Name="消息",BoundingRectangle=new Rectangle(0,0,Win.w,Win.view)});
                port.Press(414);
                loop.Until(()=>LineOverlay.Visible);
                Must(Feedback.Current==null&&Meter.Current==null&&Win.KeysHeld.SetEquals(new[]{414,415,411}),"modal UI while marking");
            }
            void WaitForReceipt(){
                loop.Until(()=>Feedback.Current!=null&&!Feedback.Current.Busy);
                Must(!LineOverlay.Visible&&Win.KeysHeld.SetEquals(new[]{414,415}),"global Esc left registered");
            }
            Begin(535);LineOverlay.Current.Pick(40);port.Press(411);
            loop.Until(()=>!LineOverlay.Visible&&Win.KeysHeld.Count==2);
            Must(!Directory.Exists(home)&&FileClipboard.Copies.Count==0,"published on cancel");
            Begin(535);LineOverlay.Current.Pick(50);LineOverlay.Current.Pick(505);
            WaitForReceipt();
            Must(!Feedback.Current.Alert&&Feedback.Current.Text.Contains("2 份附件"),"missing verified receipt "+Feedback.Current.Text);
            Must(FileClipboard.Copies.Count==1&&FileClipboard.Copies[0].Select(Path.GetFileName).SequenceEqual(new[]{
                "01_聊天记录.png","02_导轨座-B.png","03_验收要求.pdf"}),"wrong published set");
            Begin(0);LineOverlay.Current.Pick(20);LineOverlay.Current.Pick(247);WaitForReceipt();
            Must(Feedback.Current.Text.Contains("仅长图")&&FileClipboard.Copies.Count==2&&FileClipboard.Copies[1].Length==1,"old files leaked");
            Begin(0);LineOverlay.Current.Pick(20);LineOverlay.Current.Pick(304);WaitForReceipt();
            Must(Feedback.Current.Alert&&FileClipboard.Copies.Count==2&&Directory.Exists(Path.Combine(home,"Review")),"partial set published");
            Begin(0);LineOverlay.Current.Pick(20);Win.seq++;LineOverlay.Current.Pick(247);WaitForReceipt();
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("剪贴板")&&FileClipboard.Copies.Count==2,"intervening user copy lost");
            Win.front=12;port.Press(414);WaitForReceipt();
            Must(Feedback.Current.Alert&&FileClipboard.Copies.Count==2,"accepted a different app");Win.front=1;
            Must(FilesIn.ExplicitReads==0,"clipboard pre-read by normal mode");
            // The simulated screenshot is the only source of layout here.
            // The message provider is deliberately empty for both modes.
            LayoutTests.Client=new Rectangle(0,0,300+Win.w+7,Win.view+185);
            LayoutTests.Image=LayoutTests.Make(LayoutTests.Client.Width,LayoutTests.Client.Height,
                300,61,62+Win.view,18,1,true);
            Cursor.Position=new Point(641,277);
            Win.at=535;Win.Chat.Children.Clear();Win.copied.Clear();Win.saved.Clear();
            void EmptyTree(int shortcut,bool change=false){
                port.Press(shortcut);loop.Until(()=>LineOverlay.Visible);
                LineOverlay.Current.Pick(50);
                if(change)Win.seq++;
                LineOverlay.Current.Pick(505);WaitForReceipt();
            }
            EmptyTree(414);
            var screenshot=FileClipboard.Copies.Last();
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("仅复制长图")&&
                 FileClipboard.Copies.Count==3&&screenshot.Length==1&&FilesIn.ExplicitReads==0,
                 "claimed files with no provider: "+Feedback.Current.Text);
            Must(Win.Written.SequenceEqual(Win.px.Skip(585*Win.w).Take(455*Win.w)),
                 "dark client leaked other contacts or altered crop");
            EmptyTree(414,true);
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("剪贴板")&&FileClipboard.Copies.Count==3,
                 "fallback overwrote intervening copy");
            Win.scenario="owner";port.Press(415);WaitForReceipt();
            Must(Feedback.Current.Alert&&FilesIn.ExplicitReads==0,"accepted files from another process");
            Win.scenario="empty";port.Press(415);WaitForReceipt();
            Must(Feedback.Current.Alert&&FilesIn.ExplicitReads==1&&FileClipboard.Copies.Count==3,"empty batch");
            Win.scenario="ok";
            EmptyTree(415,true);
            Must(Feedback.Current.Alert&&FileClipboard.Copies.Count==3,"changed selection published");
            EmptyTree(415);
            var set=FileClipboard.Copies.Last();
            Must(!Feedback.Current.Alert&&Feedback.Current.Text.Contains("2 份已选附件")&&FileClipboard.Copies.Count==4,
                 "couldn't copy selected batch: "+Feedback.Current.Text);
            Must(set.Select(Path.GetFileName).SequenceEqual(new[]{"01_聊天记录.png","02_验收要求.pdf","03_导轨座-B.png"}),
                 "explicit order changed");
            Must(File.ReadAllBytes(set[0]).SequenceEqual(File.ReadAllBytes(screenshot[0])),"batch changed screenshot");
            foreach(var path in set.Skip(1))
                Must(File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes("web/media/"+Path.GetFileName(path)[3..])),
                     "original file changed");
            Win.scenario="unavailable";EmptyTree(414);
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("仅复制长图"),"unavailable UIA pretended to have verified attachments");
            Win.scenario="ok";
            Must(FileClipboard.Copies.Count==5&&FileClipboard.Copies.Last().Length==1&&FilesIn.ExplicitReads==3&&
                 Win.saved.Count+Win.copied.Count==0,"legacy files or unexpected UIA input");
            Console.WriteLine("PASS real shortcut controller with simulated dark main window, absent UIA, screenshot warning, explicit PNG + PDF, no stale files, owner/sequence guards.");
            Win.scenario="stalled";
            try{
                EmptyTree(414);
                Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("仅复制长图")&&
                     FileClipboard.Copies.Count==6&&FileClipboard.Copies.Last().Length==1&&Probes==1,
                     "stalled provider blocked selection or started a second probe");
            }finally{Win.scenario="ok";ResumeProvider.Set();}
            // The abandoned read is still allowed to return. Do not dismantle
            // its simulated display before it has released the provider slot.
            Must(SpinWait.SpinUntil(()=>!ChatPane.LookupActive,TimeSpan.FromSeconds(3)),"provider slot not released");
            Console.WriteLine("PASS unresponsive provider: no extra UIA worker and screenshot only after timeout.");
            LayoutTests.Image=null;LayoutTests.Client=Rectangle.Empty;Cursor.Position=new Point(155,155);
            Begin(0);LineOverlay.Current.Pick(45);port.Shutdown();loop.Until(()=>Application.Exited);
            Must(!LineOverlay.Visible&&Feedback.Current==null&&Win.KeysHeld.Count==0&&FileClipboard.Copies.Count==6,"exit leaked resources");
            Console.WriteLine("PASS actual shortcut dispatch with simulated Windows. Message-only idle port, no toolbar, Esc, receipt, missing card, clipboard conflict, cross-app guard, clean exit.");
        }finally{On=false;SynchronizationContext.SetSynchronizationContext(before);}
    }
}
