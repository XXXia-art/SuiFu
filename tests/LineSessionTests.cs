// Test-only windowing adapters. They run the actual CaptureSession and
// WeChatMenu on Linux, with no application, clipboard or operating-system input.
using System.Drawing;
using System.Windows.Forms;
using SuiFu;
namespace System.Windows.Forms {
    enum Keys{Escape,F6,F8,L,B}
    partial class Control{
        public IntPtr Handle=>new IntPtr(500);
        public bool IsDisposed=>false;
        public void BeginInvoke(Action action)=>action();
    }
    class Timer:IDisposable{
        public static Timer Current;
        public int Interval;
        public bool Enabled;
        public event EventHandler Tick;
        public void Start(){Enabled=true;Current=this;}
        public void Stop(){Enabled=false;}
        public void Dispose()=>Stop();
        public static void Pulse(){
            Win.UtcNow=Win.UtcNow.AddMilliseconds(Current.Interval);
            if(Current.Enabled)Current.Tick(Current,EventArgs.Empty);
        }
    }
}
namespace SuiFu {
    internal static partial class Win {
        public static DateTime UtcNow=DateTime.UtcNow;
        public static readonly HashSet<int> KeysHeld=new();
        public static int[] Written;
        public static (uint mods,uint key) Shortcut;
        public static bool RegisterHotKey(IntPtr h,int id,uint m,uint k){
            if(!KeysHeld.Add(id))return false;
            if(id==414||id==416)Shortcut=(m,k);
            return true;
        }
        public static void UnregisterHotKey(IntPtr h,int id)=>KeysHeld.Remove(id);
        public static void StartWorker(Thread worker)=>worker.Start();
        public static void DwmFlush(){}
        public static byte[] Png(int width,int height,int[] px){
            if(width*height!=px.Length)throw new Exception("wrong raster");
            Written=px;return NativeTests.Encode(width,height,px);
        }
        public static bool Scroll(IntPtr target,IntPtr child,Point p,int delta){
            if(!LineOverlay.Visible||target!=child)throw new Exception("invalid relay");
            return Message(child,0x20a,new IntPtr(delta<<16),IntPtr.Zero);
        }
    }
    sealed class Meter:ICaptureMeter{
        public static Meter Current;
        public event Action<bool> End;
        public Meter(Rectangle r,Rectangle d,bool lines=false){Current=this;}
        public void Press(bool keep)=>End(keep);
        public void Show(){}
        public void Hide(){}
        public void UpdateInfo(string text,bool alert){}
        public void Retrieving(){}
        public void Dispose(){}
    }
    sealed class LineOverlay:IDisposable{
        public static LineOverlay Current;
        public static bool Visible;
        public bool HoldingButton{get;set;}
        public bool ReceivingInput(IntPtr foreground){
            return HoldingButton||Visible&&(foreground==(IntPtr)501||foreground==(IntPtr)502||foreground==(IntPtr)503);
        }
        public event Action<int> Confirm;
        public event Action Cancel;
        public event Action<int> ScrollChat;
        public void Pick(int at)=>Confirm(at);
        public void Wheel(int delta)=>ScrollChat(delta);
        public void RightClick()=>Cancel();
        readonly Rectangle box;
        public LineOverlay(Rectangle a){box=a;Current=this;Visible=false;}
        public int Reads;
        public bool Changed(Frame keep)=>!keep.Pixels.AsSpan().SequenceEqual(Win.px.AsSpan(Win.at*Win.w,Win.w*Win.view));
        public Frame ReadClean(Frame keep){Reads++;return Win.Capture(box);}
        public void Present(ChatLines lines,bool bad){Visible=true;}
        public void Coasting(bool state){}
        public void Guides(ChatLines lines,bool bad){}
        public void Hint(string text){}
        public void Hide(){Visible=false;}
        public void Dispose()=>Hide();
    }
}
static class LineSessionTests {
    static void Must(bool test,string what){
        if(!test)throw new Exception("line session: "+what);
    }
    static CaptureSession Begin(int scroll,bool take=true,bool lines=true){
        Win.front=1;Win.scenario="ok";Win.at=scroll;Win.Refresh();Win.saved.Clear();Win.copied.Clear();Win.Written=null;
        var area=new Rectangle(0,0,Win.w,Win.view);
        return new CaptureSession(new Control(),area,take,null,lines?new IntPtr(1):IntPtr.Zero,()=>new Meter(area,area,lines));
    }
    static void CheckRange(int first,int last){
        Must(Win.Written.AsSpan().SequenceEqual(Win.px.AsSpan(first*Win.w,(last-first)*Win.w)),"exact interval");
    }
    static Outcome GetResult(Task<Outcome> t)=>t.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
    public static void Run(){
        var frozen=Win.Slice(0);
        var probe=(int[])frozen.Pixels.Clone();
        for(int y=0;y<Win.view;y++)for(int x=0;x<Win.w;x++)
            if(Math.Abs(y-70)<7||Math.Abs(y-190)<6)probe[y*Win.w+x]=0xff88bf;
        Must(!MotionProbe.Changed(frozen,probe,70,190,8),"rules triggered idle work");
        Must(MotionProbe.Changed(frozen,Win.Slice(74).Pixels,70,190,8),"missed native scroll");
        var motion=new MotionProbe();
        for(int y=11;y<28;y++)Array.Fill(probe,0x376094,y*Win.w+18,26);
        Must(motion.Wake(frozen,probe,70,190,8),"missed the initial overlay");
        for(int i=0;i<40;i++)Must(!motion.Wake(frozen,probe,70,190,8),"constant pointer kept hiding the picker");
        Must(motion.Wake(frozen,Win.Slice(74).Pixels,70,190,8),"missed scroll after a stationary pointer");
        Must(!motion.Wake(frozen,frozen.Pixels,70,190,8)&&motion.Wake(frozen,probe,70,190,8),"stale wake state");
        var reference=Win.Slice(0);
        Array.Copy(Win.Slice(74).Pixels,reference.Pixels,reference.Pixels.Length);reference.RefreshSamples();
        Must(Stitch.Match(frozen,reference).Delta==74,"stale reused buffer");
        using(var session=Begin(0,false)){
            var capture=session.Run();var picker=LineOverlay.Current;
            for(int i=0;i<20;i++)System.Windows.Forms.Timer.Pulse();
            Must(picker.Reads==0,"premature screenshot");
            picker.Pick(25);
            for(int i=0;i<40;i++)System.Windows.Forms.Timer.Pulse();
            Must(picker.Reads<=2,"idle flash");
            int before=picker.Reads;
            picker.HoldingButton=true;Win.at=177;Win.Refresh();System.Windows.Forms.Timer.Pulse();
            Must(picker.Reads==before&&LineOverlay.Visible,"picker hidden during a pointer gesture");
            picker.HoldingButton=false;System.Windows.Forms.Timer.Pulse();
            Must(picker.Reads==3,"unrouted scroll ignored");
            picker.Pick(235);
            for(int i=0;i<4;i++)System.Windows.Forms.Timer.Pulse();
            GetResult(capture);CheckRange(25,412);
        }
        Console.WriteLine("PASS no pre-mark capture, no idle guide flicker in 40 ticks, native scroll wakeup and refreshed reusable buffers.");
        using(var session=Begin(0,false)){
            var work=session.Run();var picker=LineOverlay.Current;
            picker.Pick(50);
            int reads=picker.Reads;
            Win.front=503;
            picker.Wheel(-120);
            Win.front=0;
            System.Windows.Forms.Timer.Pulse();
            Must(!work.IsCompleted&&Win.at==0&&picker.Reads==reads,"action during activation");
            Win.front=1;
            System.Windows.Forms.Timer.Pulse();
            Must(LineOverlay.Visible&&Win.at==177,"wheel lost after guide focus");
            for(int i=0;i<5;i++)System.Windows.Forms.Timer.Pulse();
            picker.Pick(130);
            GetResult(work);CheckRange(50,307);
        }
        using(var session=Begin(0,false)){
            var work=session.Run();var picker=LineOverlay.Current;
            picker.Pick(50);
            int reads=picker.Reads;
            foreach(int guide in new[]{501,502,503}){
                Win.front=guide;
                System.Windows.Forms.Timer.Pulse();
                Must(!work.IsCompleted&&picker.Reads==reads&&LineOverlay.Visible,"own guide cancelled selection or captured pixels");
            }
            Win.front=1;
            picker.Pick(226);
            GetResult(work);CheckRange(50,226);
        }
        using(var session=Begin(0,false)){
            var work=session.Run();var picker=LineOverlay.Current;
            picker.Pick(50);Win.front=502;System.Windows.Forms.Timer.Pulse();
            Win.front=7;System.Windows.Forms.Timer.Pulse();
            Must(work.IsFaulted&&Win.Written==null&&!LineOverlay.Visible,"foreign window treated as guide");
            Win.front=1;
        }
        Console.WriteLine("PASS focus on either guide defers acquisition, genuine window change still cancels.");
        using(var session=Begin(0,false)){
            var work=session.Run();var picker=LineOverlay.Current;
            picker.Pick(50);Win.front=0;picker.Wheel(-120);
            Win.front=7;
            System.Windows.Forms.Timer.Pulse();
            Must(work.IsFaulted&&Win.at==0,"queued wheel leaked to another window");
            Win.front=1;
        }
        Console.WriteLine("PASS wheel retained across guide activation, no capture during null foreground, focus switch abort.");
        using(var session=Begin(0)){
            var capture=session.Run();var picker=LineOverlay.Current;
            Must(Win.KeysHeld.SetEquals(new[]{411}),"F8 or F6 was captured in line mode");
            session.HotKey(410);Must(!capture.IsCompleted,"F8 finished line mode");
            picker.Pick(50);Meter.Current.Press(true);
            picker.Pick(482);picker.Pick(485);Must(!capture.IsCompleted,"short span");
            for(int i=0;i<5;i++){
                picker.Wheel(-120);System.Windows.Forms.Timer.Pulse();
                System.Windows.Forms.Timer.Pulse();
            }
            Must(Win.at==885,"wheel forwarding");
            picker.Pick(1176-Win.at);
            for(int i=0;i<3;i++)System.Windows.Forms.Timer.Pulse();
            var result=GetResult(capture);
            CheckRange(482,1176);
            Must(!LineOverlay.Visible&&result.CheckedAll&&!result.Warning&&result.LineMode&&result.Files.Count==3,"two clicks did not finish and retrieve");
            Must(Win.KeysHeld.Count==0,"global escape not released");
        }
        using(var session=Begin(533)){
            var capture=session.Run();var picker=LineOverlay.Current;
            picker.Pick(1040-533);picker.Pick(585-533);
            var result=GetResult(capture);
            CheckRange(585,1040);
            Must(result.Files.Count==3&&result.CheckedAll,"same-screen reverse");
        }
        using(var session=Begin(0)){
            var capture=session.Run();var picker=LineOverlay.Current;
            picker.Pick(28);Win.at=918;Win.Refresh();System.Windows.Forms.Timer.Pulse();
            picker.Pick(230);Must(!capture.IsCompleted,"missing section not blocked");
            Win.at=0;Win.Refresh();
            for(int i=0;i<7;i++)System.Windows.Forms.Timer.Pulse();
            Win.seq++;
            picker.Pick(241);
            var result=GetResult(capture);
            CheckRange(28,241);
            Must(result.Warning&&result.Notice.Contains("剪贴板"),"overwrote changed clipboard");
        }
        // Use the actual visible content at each click even when the
        // viewport moved since the previous sample. Test both directions and an endpoint
        // that slides completely out of view during the last scroll.
        using(var session=Begin(918)){
            var capture=session.Run();var picker=LineOverlay.Current;
            Win.at=807;Win.Refresh();picker.Pick(1176-807);
            Win.at=630;Win.Refresh();System.Windows.Forms.Timer.Pulse();
            Win.at=453;Win.Refresh();System.Windows.Forms.Timer.Pulse();
            Win.at=360;Win.Refresh();picker.Pick(482-360);
            Must(!capture.IsCompleted,"committed during inertia");
            Win.at=300;Win.Refresh();
            for(int i=0;i<6;i++)System.Windows.Forms.Timer.Pulse();
            var result=GetResult(capture);
            CheckRange(482,1176);
            Must(result.CheckedAll&&result.Files.Count==3&&!result.Warning,"lost reverse marker or files after inertia");
        }
        using(var session=Begin(0,false)){
            var capture=session.Run();var picker=LineOverlay.Current;
            picker.Pick(35);picker.Wheel(-120);Must(Win.at==177,"wheel delayed until timer");System.Windows.Forms.Timer.Pulse();
            Must(Win.at==177,"frame not advanced while input was pending");
            picker.Pick(125);
            Win.at=242;Win.Refresh();
            for(int i=0;i<6;i++)System.Windows.Forms.Timer.Pulse();
            var result=GetResult(capture);CheckRange(35,177+125);
            Must(result.Files.Count==1,"unexpected after off-screen endpoint");
        }
        using(var session=Begin(0,false)){
            var capture=session.Run();var picker=LineOverlay.Current;
            picker.Pick(60);picker.Wheel(-240);picker.Pick(226);
            for(int i=0;i<4;i++)System.Windows.Forms.Timer.Pulse();
            var result=GetResult(capture);CheckRange(60,177+226);
            Must(Win.at==177,"forwarded outdated wheel movements");
        }
        using(var session=Begin(0,false)){
            var capture=session.Run();var picker=LineOverlay.Current;
            picker.Pick(62);Win.at=918;Win.Refresh();picker.Pick(183);
            for(int i=0;i<4;i++)System.Windows.Forms.Timer.Pulse();
            Must(!capture.IsCompleted&&Win.Written==null,"stale mark after content gap");
            session.HotKey(411);Must(GetResult(capture)==null,"failed to cancel stale capture");
        }
        Console.WriteLine("PASS exact click positions under scroll inertia, prepended rows, off-screen markers, queued input and abrupt jumps.");
        using(var session=Begin(0,false)){
            var capture=session.Run();LineOverlay.Current.Pick(240);LineOverlay.Current.Pick(435);
            var result=GetResult(capture);
            Must(result.Files.Count==1&&result.Warning&&!result.CheckedAll&&Win.copied.Count==0,"ignored disabled option");
            CheckRange(240,435);
        }
        using(var session=Begin(0,false)){
            var task=session.Run();var picker=LineOverlay.Current;
            picker.Wheel(-120);Must(Win.at==177,"wheel before first mark lagged");
            for(int i=0;i<6;i++)System.Windows.Forms.Timer.Pulse();
            picker.Pick(63);picker.Wheel(-120);picker.Wheel(-120);picker.Wheel(-120);
            Must(Win.at==354,"unobserved jump");
            for(int i=0;i<10;i++)System.Windows.Forms.Timer.Pulse();
            Must(Win.at==708,"lost a wheel burst");
            picker.Pick(266);
            GetResult(task);CheckRange(240,974);
        }
        foreach(var how in new[]{"esc","right","button","switch","expiry"}){
            using var session=Begin(0);
            var task=session.Run();LineOverlay.Current.Pick(50);
            if(how=="esc")session.HotKey(411);
            if(how=="right")LineOverlay.Current.RightClick();
            if(how=="button")Meter.Current.Press(false);
            if(how=="switch"){Win.front=10;System.Windows.Forms.Timer.Pulse();}
            if(how=="expiry"){Win.UtcNow=Win.UtcNow.AddMinutes(6);System.Windows.Forms.Timer.Pulse();}
            try{Must(GetResult(task)==null&&how!="switch"&&how!="expiry","cancel");}
            catch(InvalidOperationException){Must(how=="switch"||how=="expiry","unexpected abort");}
            Must(!LineOverlay.Visible&&Win.Written==null&&Win.KeysHeld.Count==0&&Win.saved.Count==0,"unclean cancellation");
        }
        using(var session=Begin(0,false,false)){
            var task=session.Run();
            Must(Win.KeysHeld.SetEquals(new[]{410,411,412}),"legacy mode shortcuts");
            session.HotKey(410);var result=GetResult(task);
            Must(!result.LineMode&&result.Files.Count==1,"legacy F8 capture");
            CheckRange(0,Win.view);
        }
        Console.WriteLine("PASS capture controller. Two clicks, scroll relay, retry, no F8, scope, overlay exclusion, expiry, foreground, clipboard, disabled retrieval, cancel and legacy F8.");
    }
}
