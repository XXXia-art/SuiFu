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
    static class Cursor{public static System.Drawing.Point Position=>new System.Drawing.Point(155,155);}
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
            Must(port.ParentOfHandle==(IntPtr)(-3)&&Win.KeysHeld.SetEquals(new[]{414}),"visible or extra key on startup");
            Must(Meter.Current==null&&Feedback.Total==0&&LineOverlay.Current==null&&!Directory.Exists(home),"idle work");
            void Begin(int pos){
                Win.at=pos;Win.Refresh();
                Win.Chat.Add(new AutomationElement{ControlType=ControlType.List,Name="消息",BoundingRectangle=new Rectangle(0,0,Win.w,Win.view)});
                port.Press(414);
                loop.Until(()=>LineOverlay.Visible);
                Must(Feedback.Current==null&&Meter.Current==null&&Win.KeysHeld.SetEquals(new[]{414,411}),"modal UI while marking");
            }
            void WaitForReceipt(){
                loop.Until(()=>Feedback.Current!=null&&!Feedback.Current.Busy);
                Must(!LineOverlay.Visible&&Win.KeysHeld.SetEquals(new[]{414}),"global Esc left registered");
            }
            Begin(535);LineOverlay.Current.Pick(40);port.Press(411);
            loop.Until(()=>!LineOverlay.Visible&&Win.KeysHeld.Count==1);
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
            Begin(0);LineOverlay.Current.Pick(45);port.Shutdown();loop.Until(()=>Application.Exited);
            Must(!LineOverlay.Visible&&Feedback.Current==null&&Win.KeysHeld.Count==0&&FileClipboard.Copies.Count==2,"exit leaked resources");
            Console.WriteLine("PASS actual shortcut dispatch with simulated Windows. Message-only idle port, no toolbar, Esc, receipt, missing card, clipboard conflict, cross-app guard, clean exit.");
        }finally{On=false;SynchronizationContext.SetSynchronizationContext(before);}
    }
}
