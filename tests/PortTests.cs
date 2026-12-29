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
        public bool InvokeRequired=>false;
        public object Invoke(Delegate action)=>action.DynamicInvoke();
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
        public static bool DiscardTransfer(IntPtr hwnd,uint pid,uint initial,uint observed){
            if(pid!=10||observed==initial||observed!=Win.seq)return false;
            Win.seq++;return true;
        }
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
    sealed class Surface:IIsland{
        public bool Recording{get;set;}
        public bool Visible,Disposed;
        public string Warning;
        public void Reveal()=>Visible=true;
        public void Sync(string warning){Recording=false;Warning=warning;}
        public int Receipts;
        public void SetCapturing(bool active,string message=null,bool warn=false){
            Visible=!active;
            if(active)Feedback.Current?.Dispose();
            if(!active&&message!=null){
                Receipts++;
                new Feedback(Rectangle.Empty,Cursor.Position,message,warn,false,0);
            }
        }
        public void Dispose(){Disposed=true;Visible=false;}
    }
    static void Bindings(string home){
        var ui=new Surface();
        var next=new Chord(6,0x51);
        Must(next.Valid&&next.ToString()=="Ctrl + Shift + Q"&&Chord.Default.ToString()=="Ctrl + Alt + Q","binding labels");
        Must(!new Chord(2,0x43).Valid&&!new Chord(8,0x4c).Valid&&!new Chord(3,0x1b).Valid,"reserved shortcut accepted");
        using(var first=new ShortcutPort(home)){
            first.Enable(ui);
            Must(first.Active&&ui.Visible&&Win.KeysHeld.SetEquals(new[]{414}),"default binding");
            Must(Win.Shortcut==(0x4003u,0x51u),"expected Ctrl Alt Q without auto-repeat at registration");
            Win.KeysHeld.Add(416);
            Must(!first.Change(true,next)&&first.Binding.Equals(Chord.Default)&&ui.Warning.Contains("占用")&&!Directory.Exists(home),"lost key on conflict");
            Win.KeysHeld.Remove(416);
            Must(first.Change(true,next)&&Win.KeysHeld.SetEquals(new[]{416}),"hot swap");
            ui.Recording=true;first.Press(416);Must(!ui.Recording&&ui.Warning==null,"triggered on recording same combination");
            Must(first.Change(false,next)&&!first.Active&&Win.KeysHeld.Count==0,"pause");
            first.Press(416);
        }
        Must(ui.Disposed,"tray leaked on exit");
        using(var again=new ShortcutPort(home)){
            again.Enable(new Surface());
            Must(!again.Active&&again.Binding.Equals(next)&&Win.KeysHeld.Count==0,"lost state at restart");
            Must(again.Change(true,Chord.Default)&&Win.KeysHeld.SetEquals(new[]{416}),"reset default");
            Must(Win.Shortcut==(0x4003u,0x51u)&&Preferences.Read(home).Binding.Equals(Chord.Default),"restored key");
        }
        Win.KeysHeld.Add(414);
        using(var conflict=new ShortcutPort(home)){
            conflict.Enable(ui=new Surface());
            Must(!conflict.Active&&ui.Visible&&ui.Warning!=null,"launch conflict hides controls");
            Must(conflict.Change(true,next)&&conflict.Active,"conflict recovery");
        }
        Win.KeysHeld.Remove(414);
        File.WriteAllText(Path.Combine(home,"settings.ini"),"1,8,00");
        Must(Preferences.Read(home).Binding.Equals(Chord.Default),"invalid preference");
        var blocked=Path.Combine(home,"file");File.WriteAllText(blocked,"");
        using(var port=new ShortcutPort(blocked)){
            port.Enable();
            Must(!port.Change(true,next)&&port.Binding.Equals(Chord.Default)&&Win.KeysHeld.SetEquals(new[]{414}),"settings failure lost old key");
        }
        Must(Win.KeysHeld.Count==0,"key leaked");
        Console.WriteLine("PASS one shortcut, change, atomic conflict rollback, pause, restart, startup conflict, restore, malformed and unwritable settings.");
    }
    public static void Run(){
        On=true;
        var before=SynchronizationContext.Current;
        var loop=new Loop();
        SynchronizationContext.SetSynchronizationContext(loop);
        try{
            string home=Path.Combine("build","test-port",Guid.NewGuid().ToString("N"));
            Bindings(home+"-bindings");
            using var port=new ShortcutPort(home);
            var ui=new Surface();
            Meter.Current=null;LineOverlay.Current=null;Win.front=1;Win.at=535;Win.scenario="ok";
            string sources=Path.GetFullPath(home+"-sources");
            Directory.CreateDirectory(sources);
            var originals=new[]{"导轨座-B.png","验收要求.pdf"};
            foreach(var name in originals)File.Copy(Path.Combine("web","media",name),Path.Combine(sources,name));
            Win.StorageFile=(name,save)=>!save&&originals.Contains(name)?Path.Combine(sources,name):
                throw new Exception("unexpected WeChat command");
            Win.saveDialogs=0;
            Win.saved.Clear();Win.copied.Clear();
            port.Enable(ui);
            Must(port.ParentOfHandle==(IntPtr)(-3)&&Win.KeysHeld.SetEquals(new[]{414}),"visible or extra key on startup");
            Must(Meter.Current==null&&Feedback.Total==0&&LineOverlay.Current==null&&!Directory.Exists(home),"idle work");
            void Begin(int pos){
                Win.at=pos;Win.Refresh();
                Win.Chat.Add(new AutomationElement{ControlType=ControlType.List,Name="消息",BoundingRectangle=new Rectangle(0,0,Win.w,Win.view)});
                port.Press(414);
                loop.Until(()=>LineOverlay.Visible);
                Must(!ui.Visible&&Feedback.Current==null&&Meter.Current==null&&Win.KeysHeld.SetEquals(new[]{414,411}),"modal UI while marking");
            }
            void WaitForReceipt(){
                loop.Until(()=>Feedback.Current!=null&&!Feedback.Current.Busy);
                Must(ui.Visible&&!LineOverlay.Visible&&Win.KeysHeld.SetEquals(new[]{414}),"global Esc left registered");
            }
            Begin(535);LineOverlay.Current.Pick(40);port.Press(411);
            loop.Until(()=>!LineOverlay.Visible&&Win.KeysHeld.Count==1);
            Must(!Directory.Exists(home)&&FileClipboard.Copies.Count==0,"published on cancel");
            Begin(535);LineOverlay.Current.Pick(50);LineOverlay.Current.Pick(505);
            WaitForReceipt();
            Must(ui.Receipts==1&&!Feedback.Current.Alert&&Feedback.Current.Text.Contains("2 份附件"),"missing verified receipt "+Feedback.Current.Text);
            Must(FileClipboard.Copies.Count==1&&FileClipboard.Copies[0].Select(Path.GetFileName).SequenceEqual(new[]{
                "01_聊天记录.png","导轨座-B.png","验收要求.pdf"}),"wrong published set");
            Must(Win.copied.Count==2&&Win.saved.Count==0&&Win.saveDialogs==0,"extra command or Save As dialog");
            Must(FileClipboard.Copies[0].Skip(1).SequenceEqual(originals.Select(n=>Path.Combine(sources,n)))&&
                 Directory.GetFiles(home,"*",SearchOption.AllDirectories).Length==1,"attachment was copied to disk");
            var active=port.Last;
            Must(active!=null&&port.IsCurrent(active)&&active.Count==3&&active.Pages==1&&
                 active.Visible(0).Select(i=>active.Kind(i)).SequenceEqual(new[]{"chat","image","pdf"}),"wrong pocket contents");
            bool Retry(PocketBatch batch,bool conflict=false){
                var copy=port.CopyAgain(batch);
                if(conflict)Win.seq++;
                loop.Until(()=>copy.IsCompleted);
                return copy.GetAwaiter().GetResult();
            }
            var saved=active.Paths();
            Must(Retry(active)&&FileClipboard.Copies.Count==2&&FileClipboard.Copies[1].SequenceEqual(saved),"button changed the selection");
            FileClipboard.Copies.RemoveAt(1); // keep legacy automatic-copy assertions independent
            Must(!Retry(active,true)&&FileClipboard.Copies.Count==1,"recopy overwrote newer clipboard");
            saved[0]="injected.png";
            Must(active.Name(0)=="01_聊天记录.png","replaceable paths");
            var bytes=File.ReadAllBytes(saved[1]);
            bytes[45]^=3; File.WriteAllBytes(saved[1],bytes);
            Must(!Retry(active)&&FileClipboard.Copies.Count==1,"same-size replacement copied");
            bytes[45]^=3; File.WriteAllBytes(saved[1],bytes);
            File.Delete(saved[2]);Must(!Retry(active),"missing attachment copied");
            File.Copy(Path.Combine("web","media",originals[1]),saved[2]);
            Console.WriteLine("PASS pocket button, one verified set, file identity, deleted and changed material, guarded clipboard.");
            Begin(0);Must(!port.IsCurrent(active)&&!Retry(active),"recalled a prior selection");
            LineOverlay.Current.Pick(20);LineOverlay.Current.Pick(247);WaitForReceipt();
            Must(port.Last!=null&&port.Last.Count==1&&port.Last.Kind(0)=="chat"&&!Retry(active),"stale badge after one screenshot");
            Must(Feedback.Current.Text.Contains("已复制长图")&&FileClipboard.Copies.Count==2&&FileClipboard.Copies[1].Length==1,"old files leaked");
            Begin(0);LineOverlay.Current.Pick(20);LineOverlay.Current.Pick(304);WaitForReceipt();
            Must(Feedback.Current.Alert&&FileClipboard.Copies.Count==2&&!Directory.Exists(Path.Combine(home,"Review")),"partial set published");
            Must(port.Last==null,"partial result in pocket");
            Begin(0);LineOverlay.Current.Pick(20);Win.seq++;LineOverlay.Current.Pick(247);WaitForReceipt();
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("剪贴板")&&FileClipboard.Copies.Count==2,"intervening user copy lost");
            Win.front=12;port.Press(414);WaitForReceipt();
            Must(Feedback.Current.Alert&&FileClipboard.Copies.Count==2,"accepted a different app");Win.front=1;
            Must(FilesIn.ExplicitReads==0,"clipboard pre-read by normal mode");
            Win.scenario="copy-only";
            Begin(535);LineOverlay.Current.Pick(50);LineOverlay.Current.Pick(505);WaitForReceipt();
            Must(port.Last!=null&&!port.Last.NeedsReference&&!Feedback.Current.Alert&&
                 FileClipboard.Copies.Count==3&&FileClipboard.Copies[2].SequenceEqual(FileClipboard.Copies[0]),
                 "copy-only PDF prompted for a reference or duplicated the PNG");
            FileClipboard.Copies.RemoveAt(2);
            Win.scenario="save-only";
            Begin(535);LineOverlay.Current.Pick(50);LineOverlay.Current.Pick(505);WaitForReceipt();
            Must(port.Last==null&&Feedback.Current.Alert&&FileClipboard.Copies.Count==2&&Win.saveDialogs==0,
                 "fell back to Save As when Copy was unavailable");
            Win.StorageFile=null;
            Win.scenario="bitmap";
            Begin(535);LineOverlay.Current.Pick(50);LineOverlay.Current.Pick(505);WaitForReceipt();
            Must(port.Last==null&&Feedback.Current.Alert&&FileClipboard.Copies.Count==2&&Win.saveDialogs==0,
                 "published a bitmap or opened Save As instead of rejecting it");
            Win.scenario="ok";
            Console.WriteLine("PASS Ctrl Alt Q, direct PNG and PDF paths, no save dialogs, one reused chat PNG, no bitmap fallback.");
            // The simulated screenshot is the only source of layout here.
            // No other shortcut may consume a previous clipboard batch.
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
            // The click can originate outside WeChat. The fallback must use
            // the cursor after it has moved into the conversation.
            Cursor.Position=new Point(1810,121);
            port.CaptureFromButton();Cursor.Position=new Point(641,277);
            loop.Until(()=>LineOverlay.Visible);
            Must(!ui.Visible&&Win.KeysHeld.Contains(411),"button failed to enter the visual fallback");
            port.Press(411);loop.Until(()=>!LineOverlay.Visible&&ui.Visible);
            Must(FileClipboard.Copies.Count==2&&!Win.KeysHeld.Contains(411),"visual fallback cancel did not release");
            EmptyTree(414);
            var screenshot=FileClipboard.Copies.Last();
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("仅复制长图")&&
                 FileClipboard.Copies.Count==3&&screenshot.Length==1&&FilesIn.ExplicitReads==0,
                 "claimed files with no provider: "+Feedback.Current.Text);
            Must(port.Last==null,"unverified screenshot shown as a complete batch");
            Must(Win.Written.SequenceEqual(Win.px.Skip(585*Win.w).Take(455*Win.w)),
                 "dark client leaked other contacts or altered crop");
            EmptyTree(414,true);
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("剪贴板")&&FileClipboard.Copies.Count==3,
                 "fallback overwrote intervening copy");
            port.Press(415);
            Must(!LineOverlay.Visible&&FilesIn.ExplicitReads==0&&FileClipboard.Copies.Count==3,"old batch key is active");
            Win.scenario="unavailable";EmptyTree(414);
            Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("仅复制长图"),"unavailable UIA pretended to have verified attachments");
            Win.scenario="ok";
            Must(FileClipboard.Copies.Count==4&&FileClipboard.Copies.Last().Length==1&&FilesIn.ExplicitReads==0&&
                 Win.saved.Count+Win.copied.Count==0,"legacy files or unexpected UIA input");
            Console.WriteLine("PASS real shortcut controller with simulated dark main window, absent UIA, screenshot warning, one shortcut, no stale files, owner/sequence guards.");
            Win.scenario="stalled";
            try{
                EmptyTree(414);
                Must(Feedback.Current.Alert&&Feedback.Current.Text.Contains("仅复制长图")&&
                     FileClipboard.Copies.Count==5&&FileClipboard.Copies.Last().Length==1&&Probes==1,
                     "stalled provider blocked selection or started a second probe");
            }finally{Win.scenario="ok";ResumeProvider.Set();}
            // The abandoned read is still allowed to return. Do not dismantle
            // its simulated display before it has released the provider slot.
            Must(SpinWait.SpinUntil(()=>!ChatPane.LookupActive,TimeSpan.FromSeconds(3)),"provider slot not released");
            Console.WriteLine("PASS unresponsive provider: no extra UIA worker and screenshot only after timeout.");
            LayoutTests.Image=null;LayoutTests.Client=Rectangle.Empty;Cursor.Position=new Point(155,155);
            Win.at=0;Win.Refresh();
            Win.Chat.Add(new AutomationElement{ControlType=ControlType.List,Name="消息",BoundingRectangle=new Rectangle(0,0,Win.w,Win.view)});
            port.CaptureFromButton();loop.Until(()=>LineOverlay.Visible);
            Must(!ui.Visible&&Win.KeysHeld.Contains(411),"plus did not open selection");
            LineOverlay.Current.Pick(45);port.Shutdown();loop.Until(()=>Application.Exited);
            Must(!LineOverlay.Visible&&Feedback.Current==null&&Win.KeysHeld.Count==0&&FileClipboard.Copies.Count==5,"exit leaked resources");
            Console.WriteLine("PASS actual shortcut dispatch with simulated Windows. Message-only idle port, no toolbar, Esc, receipt, missing card, clipboard conflict, cross-app guard, clean exit.");
        }finally{Win.StorageFile=null;On=false;SynchronizationContext.SetSynchronizationContext(before);}
    }
}
