// This file exists only in Checks.csproj. No test provider is compiled into SuiFu.exe.
// The same WeChatMenu, MessageCommands, Walk, Stitch, checking, and ledger run here.
// HWNDs, UIA providers, clock, clipboard and OS dialogs are simulated on Linux.
using System.Drawing;
using System.Windows.Automation;
using SuiFu;
using System.Text.Json;

namespace System.Windows {
    public readonly record struct Point(double X,double Y);
}
namespace System.Windows.Automation {
    class ElementNotAvailableException:Exception{}
    enum TreeScope {Children,Descendants}
    enum ControlType {Window,Menu,MenuItem,Edit,Button,ListItem,List}
    interface ITest {bool Test(AutomationElement e);}
    interface Condition:ITest{}
    record PropertyCondition(string Name,object Value):Condition {
        public bool Test(AutomationElement e)=>Equals(Name switch{
            "pid"=>e.ProcessId,"class"=>e.ClassName,"type"=>e.ControlType,"id"=>e.AutomationId,_=>null},Value);
    }
    class AndCondition:Condition {
        ITest[] tests;public AndCondition(params ITest[] args){tests=args;}
        public bool Test(AutomationElement e)=>tests.All(x=>x.Test(e));
    }
    class OrCondition:Condition {
        ITest[] tests;public OrCondition(params ITest[] args){tests=args;}
        public bool Test(AutomationElement e)=>tests.Any(x=>x.Test(e));
    }
    class TreeWalker{
        public static TreeWalker RawViewWalker=new(),ControlViewWalker=new();
        public AutomationElement GetParent(AutomationElement e)=>e.Parent;
    }
    static class Automation {
        public static bool Compare(AutomationElement a,AutomationElement b)=>ReferenceEquals(a,b);
    }
    class InvokePattern{
        public static object Pattern=new();
        public Action Invoke;
    }
    class ValuePattern{
        public static object Pattern=new();
        public string Value;
        public bool IsReadOnly=>false;
        public ValuePattern Current=>this;
        public void SetValue(string text){Value=text;}
    }
    class AutomationElement {
        public const string ClassNameProperty="class",ProcessIdProperty="pid",ControlTypeProperty="type",AutomationIdProperty="id";
        public static AutomationElement RootElement=>Win.Desktop;
        public static AutomationElement FromHandle(IntPtr h){
            if(Win.scenario=="stalled"){
                Interlocked.Increment(ref PortTests.Probes);
                PortTests.ResumeProvider.Wait(TimeSpan.FromSeconds(6));
            }
            if(Win.scenario=="unavailable")throw new ElementNotAvailableException();
            return Win.Desktop.Children.Single(e=>e.NativeWindowHandle==h.ToInt32());
        }
        public static AutomationElement FromPoint(System.Windows.Point q){
            bool Hit(AutomationElement e)=>e.BoundingRectangle.Contains((int)q.X,(int)q.Y);
            var row=Win.Chat.Children.FirstOrDefault(Hit);
            return LayoutTests.RawHit??row?.Children.FirstOrDefault(Hit)??row;
        }
        public List<AutomationElement> Children=new();
        public AutomationElement Parent;
        public AutomationElement Current=>this;
        public ControlType ControlType=ControlType.Window;
        public int ProcessId=10,NativeWindowHandle;
        public Rectangle BoundingRectangle;
        public string ClassName="",Name="",AutomationId="",File="";
        public bool IsEnabled=true;
        public bool IsOffscreen;
        public AutomationElement Add(AutomationElement e){e.Parent=this;Children.Add(e);return e;}
        public IEnumerable<AutomationElement> FindAll(TreeScope kind,ITest filter)=>Children.Where(e=>filter.Test(e)).ToArray();
        public AutomationElement FindFirst(TreeScope kind,ITest filter)=>FindAll(kind,filter).FirstOrDefault();
        public object Behavior;
        public bool TryGetCurrentPattern(object key,out object full){full=Behavior;return full!=null;}
        public object GetCurrentPattern(object key)=>Behavior;
    }
}
namespace SuiFu {
    static partial class FilesIn {
        public static Asset ReadLocal(string path){
            if(!File.Exists(path))return null;
            var data=File.ReadAllBytes(path);
            return Formats.Valid(Path.GetFileName(path),data)?new Asset(Path.GetFileName(path),data):null;
        }
        internal static bool NoFileDrop(uint pid,uint seq)=>pid==10&&seq==Win.seq&&Win.clipPath==null;
        public static int FromClipboard(List<Asset> list,uint pid,uint seq,bool image,string name,bool manual,Action<Asset> link=null,bool fromOcr=false,
                                        bool filesOnly=false,bool video=false){
            if(seq!=Win.seq||pid!=10||manual)throw new Exception("wrong clipboard owner or sequence");
            var file=Win.clipPath==null?(filesOnly?null:Win.clip):
                filesOnly?LocalAttachment.Capture(Win.clipPath):ReadLocal(Win.clipPath);
            if(file==null)return 0;
            if(!AcceptReply(file.Name,image,video,name,fromOcr,filesOnly))return 0;
            return Append(list,file,link);
        }
    }
    sealed partial class WeChatMenu {
        public static string WorkingRoot=>Path.GetFullPath("build/provider-temp");
        public static bool IsWeChat(IntPtr h)=>h.ToInt32()==1;
        static bool ScreenToClient(IntPtr h,ref Point p)=>h.ToInt32()==1;
        static IntPtr GetWindow(IntPtr h,uint next)=>h.ToInt32()==3&&next==4?new IntPtr(1):IntPtr.Zero;
        static bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l)=>Win.Message(h,msg,w,l);
        void Pause(int ms){token.ThrowIfCancellationRequested();}
    }
    internal static partial class Win {
        public class BitmapStub:IDisposable{
            Rectangle r;
            public BitmapStub(Rectangle b){r=b;}
            public Color GetPixel(int x,int y)=>Color.FromArgb(px[(r.Y+at+y)*w+r.X+x]);
            public void Dispose(){}
        }
        public struct Rect{public int left,top,right,bottom;}
        // The production preview decoder is Windows GDI+. The mock never
        // invents a visual match when it has no decoder.
        public static byte[] PhotoSamples(byte[] data,Size size)=>null;
        public static uint seq=1;
        public static Rectangle ClientArea(IntPtr h)=>LayoutTests.Client;
        public static int at,w,h,view;
        public static string scenario;
        public static int[] px;
        public static Asset clip;
        public static string clipPath;
        public static int front;
        public static AutomationElement Desktop,Chat;
        public static List<string> saved=new(),copied=new();
        public static int saveDialogs;
        // Optional private disk fixture. These paths are supplied only through
        // the simulated WeChat menu, never by an application directory search.
        public static Func<string,bool,string> StorageFile;
        public static IntPtr GetForegroundWindow()=>new IntPtr(front);
        public static bool ValidTarget(Rectangle r,IntPtr handle)=>handle.ToInt32()==1&&front==1;
        public static bool GetWindowRect(IntPtr handle,out Rect bounds){bounds=new Rect{left=0,top=0,right=LayoutTests.Client.IsEmpty?w:LayoutTests.Client.Width,bottom=LayoutTests.Client.IsEmpty?view+(PortTests.On?110:0):LayoutTests.Client.Height};return true;}
        public static uint Pid(IntPtr handle)=>(uint)(handle.ToInt32() is 1 or 2 or 3?10:99);
        public static IntPtr GetClipboardOwner()=>new IntPtr(scenario=="owner"?9:1);
        public static uint GetClipboardSequenceNumber()=>seq;
        public static IntPtr Root(Point p)=>new IntPtr(front);
        public static IntPtr WindowFromPoint(Point p)=>new IntPtr(front);
        public static BitmapStub Grab(Rectangle r)=>new BitmapStub(r);
        public static Frame Capture(Rectangle r){if(LineOverlay.Visible)throw new Exception("guide in screenshot");if(LayoutTests.Image!=null&&r==LayoutTests.Client){LayoutTests.Captures++;return LayoutTests.Image;}
            if(LayoutTests.Image!=null&&(r.Width!=w||r.Height!=view||r.X!=303||r.Y!=62))
                throw new Exception("wrong visual crop "+r);
            return Slice(at);}
        public static Frame Slice(int t){
            var p=new int[w*view];
            Array.Copy(px,t*w,p,0,p.Length);
            return new Frame(w,view,p);
        }
        public static void Refresh(){
            Chat.Children.Clear();
            var list=new AutomationElement{ControlType=ControlType.List,AutomationId="chat_message_list",
                Name=scenario=="contacts"?"会话":"消息",BoundingRectangle=new Rectangle(0,0,w,view)};
            if(scenario=="displaced")list.BoundingRectangle=new Rectangle(240,0,w,view);
            void row(string id,int x,int y,int width,int height,string name,string file){
                var b=new Rectangle(x,y-at,width,height);
                if(b.Bottom<=0||b.Top>=view)return;
                var item=Chat.Add(new AutomationElement{ControlType=ControlType.ListItem,ClassName="mmui::"+id,Name=name,File=file,BoundingRectangle=b});
                if(scenario=="generic"||scenario=="contacts"||scenario=="displaced"||scenario=="mixed"&&file.EndsWith(".pdf")){
                    list.Add(item);
                    item.ClassName=file.Length>0?"mmui::ChatItemView":"";
                    if(item.Name=="图片")item.Name="[图片]";
                }
            }
            if(scenario.StartsWith("xlsx-")){
                row("ChatFileItemView",80,658,268,110,"","first.xlsx");
                row("ChatBubbleItemView",80,845,268,110,"文件\n截断的文件名…\n17K","second.xlsx");
                row("ChatTextItemView",80,1020,268,46,"文件\n第三份.xlsx","");
                DownloadRows();
                return;
            }
            if(scenario=="wrapped-zip"||scenario=="wrapped-stl"){
                if(scenario=="wrapped-zip"){
                    row("ChatBubbleItemView",80,658,268,110,"文件\n工程_完整\n包.zip\n164.0M","工程_完整包.zip");
                    row("ChatImageItemView",80,845,231,150,"图片","效果图.png");
                }else{
                    row("ChatFileItemView",80,658,268,110,"文件\n外壳_\n01.stl\n25.0M","外壳_01.stl");
                    row("ChatFileItemView",80,845,268,110,"文件\n外壳_01_\n总装_mm.stl\n25.0M","外壳_01_总装_mm.stl");
                }
                return;
            }
            row("ChatTextItemView",80,52,301,50,"[文件] 不要打包.pdf","");
            row("ChatTextItemView",80,522,354,45,"等一下，刚才发的是旧图，那张作废。","");
            row("ChatTextItemView",80,583,345,45,"下面这张才是最终版，中间改成长槽了。","");
            row("ChatTextItemView",80,1062,317,43,"交期也改了，6 月 27 日下午五点半前给我。","");
            row("ChatImageItemView",80,256,231,150,"图片","旧方案-A.png");
            row("ChatBubbleReferItemView",80,658,231,150,"图片","导轨座-B.png");
            row("ChatBubbleItemView",80,956,268,81,"文件\n验收要求.pdf\n180 KB","验收要求.pdf");
            row("ChatBubbleItemView",80,1288,268,81,"File\n用料清单.csv\n100 B","用料清单.csv");
            if(scenario=="edge")row("ChatFileItemView",80,1490,268,82,"文件\n超出范围.pdf","超出范围.pdf");
        }
        static void Close(){
            front=1;Desktop.Children.RemoveAll(x=>x!=Chat);
        }
        static void Save(AutomationElement row){
            saveDialogs++;
            Close();front=3;
            var dialog=Desktop.Add(new AutomationElement{ClassName="#32770",NativeWindowHandle=3,Name="保存"});
            var value=new ValuePattern{Value=scenario=="mismatch"?"其他项目.pdf":row.File};
            dialog.Add(new AutomationElement{ControlType=ControlType.Edit,AutomationId="1001",Behavior=value});
            dialog.Add(new AutomationElement{ControlType=ControlType.Button,AutomationId="2",Name="取消",Behavior=new InvokePattern{Invoke=Close}});
            dialog.Add(new AutomationElement{ControlType=ControlType.Button,AutomationId="1",Name="保存(S)",Behavior=new InvokePattern{Invoke=()=>{
                if(!value.Value.StartsWith(WeChatMenu.WorkingRoot+Path.DirectorySeparatorChar)||File.Exists(value.Value))throw new Exception("unsafe target");
                string source=scenario=="pdf-conflict"&&row.File=="验收要求.pdf"?"其他项目.pdf":row.File;
                File.Copy(StorageFile!=null?StorageFile(source,true):"web/media/"+source,value.Value,false);
                saved.Add(row.File);Close();
            }}});
        }
        public static bool Message(IntPtr hWnd,uint msg,IntPtr a,IntPtr b){
            if(msg==0x10&&front==2&&hWnd.ToInt32()==2){Close();return true;}
            if(hWnd.ToInt32()!=1||front!=1)throw new Exception("wrong window");
            if(msg==0x20a){
                var step=Math.Sign(a.ToInt32()>>16);
                if(Math.Abs(a.ToInt32()>>16)!=120)throw new Exception("bad wheel");
                at=Math.Clamp(at-step*177,0,h-view);
                Refresh();if(scenario=="switch")front=9;
                return true;
            }
            if(msg!=0x7b)throw new Exception("unexpected mouse message");
            var p=new Point(b.ToInt32()&65535,b.ToInt32()>>16);
            var hit=Chat.Children.Single(c=>c.ControlType==ControlType.ListItem&&c.BoundingRectangle.Contains(p));
            if(hit.File.Length==0||hit.BoundingRectangle.Top<0||hit.BoundingRectangle.Bottom>view)throw new Exception("touched text or clipped row");
            front=2;
            var menu=Desktop.Add(new AutomationElement{NativeWindowHandle=2,ControlType=ControlType.Menu,ClassName="mmui::XMenu",BoundingRectangle=new Rectangle(p.X,p.Y,220,230)});
            void option(string title,Action action){
                menu.Add(new AutomationElement{ControlType=ControlType.MenuItem,ClassName="mmui::XMenuView",Name=title,Behavior=new InvokePattern{Invoke=action}});
            }
            option("转发",()=>throw new Exception("unexpected command"));
            option("删除",()=>throw new Exception("unexpected command"));
            if(scenario.StartsWith("xlsx-")&&hit.File=="first.xlsx"&&DownloadOptions(hit,option))return true;
            if(scenario=="menu"&&hit.File=="验收要求.pdf")return true;
            bool picture=Formats.Picture(hit.File);
            if(hit.File!="验收要求.pdf"||scenario!="save-only"&&scenario!="mismatch")option("复制",()=>{
                copied.Add(hit.File);
                clipPath=StorageFile?.Invoke(hit.File,false);
                clip=clipPath!=null?null:
                    new Asset(picture?"剪贴板副本-01.png":hit.File,File.ReadAllBytes("web/media/"+hit.File));
                seq++;Close();
            });
            if((scenario!="bitmap"||!picture)&&(scenario!="copy-only"||hit.File!="验收要求.pdf"))
                option("另存为...",()=>Save(hit));
            return true;
        }
    }
}
static class ProviderTest {
    static void Require(bool value,string reason){if(!value)throw new Exception(Win.scenario+"  "+reason);}
    static void Case(string variant,bool backwards=false){
        Win.scenario=variant;Win.front=1;
        Win.saved.Clear();Win.copied.Clear();
        Win.Desktop=new AutomationElement();
        Win.Chat=Win.Desktop.Add(new AutomationElement{NativeWindowHandle=1});
        int last=Win.h-Win.view;
        int start=backwards?last:0,end=backwards?0:last;
        int y=start;
        var stitch=new Stitch(Win.Slice(y));
        while(y!=end){
            y=Math.Clamp(y+(backwards?-148:148),0,last);
            Require(stitch.Push(Win.Slice(y)).Status==Quality.Aligned,"join failed "+y);
        }
        Win.at=end;Win.Refresh();
        var frozen=stitch.Finish();Require(frozen.SequenceEqual(Win.px),"lost pixels");
        var result=new Outcome{Width=Win.w,Height=Win.h};
        var walk=new Walk(stitch,frozen);
        Win.GetWindowRect(new IntPtr(1),out var geom);
        var api=new WeChatMenu(new IntPtr(1),new Rectangle(0,0,Win.w,Win.view),geom,walk,result,CancellationToken.None,s=>{});
        string reason="";
        try{api.Collect();}catch(InvalidOperationException ex){reason=ex.Message;}
        bool success=variant=="ok";
        int n=result.Seen.Rows.Count;
        Console.WriteLine($"{variant} direction={backwards} pages={walk.Pages} seen={n} retrieved={result.Files.Count} ok={result.Seen.Reliable&&result.CheckedAll} {reason}");
        Require(!Directory.Exists(WeChatMenu.WorkingRoot)||!Directory.EnumerateFileSystemEntries(WeChatMenu.WorkingRoot).Any(),"left working copy");
        if(!success){
            Require(!(result.Seen.Reliable&&result.CheckedAll),"false automatic batch");
            if(variant=="edge")Require(reason.Contains("卡片")&&n==4,"edge ignored");
            if(variant=="switch")Require(!result.CheckedAll&&reason.Contains("窗口"),"changed foreground ignored");
            if(variant=="owner")Require(!result.CheckedAll&&reason.Contains("剪贴板"),"clipboard conflict ignored");
            if(variant=="bitmap")Require(result.Seen.Rows.Count(r=>r.method=="剪贴板副本"&&r.issue!=null)==2,"bitmap marked original");
            if(variant=="pdf-conflict")Require(result.Seen.Rows.Any(r=>r.issue!=null&&r.issue.Contains("PDF")),"different PDF content");
            if(variant=="menu")Require(result.Files.Count==3&&n==4,"missing menu not tracked");
            if(variant=="mismatch")Require(Win.saved.Count==0&&n==4,"changed filename");
            return;
        }
        Require(reason.Length==0&&n==4&&result.CheckedAll&&result.Seen.Reliable,"capture not verified");
        Require(Win.saved.Count==3&&Win.copied.Count==4&&result.Files.Count==4,"wrong number of menu invocations");
        var rows=result.Seen.Rows.OrderBy(a=>a.bounds.Top).ToArray();
        Require(rows.Select(r=>r.bounds.Y).SequenceEqual(new[]{256,658,956,1288}),"wrong row");
        Require(rows.Select(r=>r.asset.Name).SequenceEqual(new[]{"旧方案-A.png","导轨座-B.png","验收要求.pdf","用料清单.csv"}),"wrong order");
        foreach(var row in rows)Require(row.asset.Bytes.SequenceEqual(File.ReadAllBytes("web/media/"+row.asset.Name)),"changed attachment");
        if(!backwards){
            result.Files.Insert(0,new Asset("含清单订单.png",File.ReadAllBytes("web/media/含清单订单.png")));
            var msg=new {
               type="shot",id="proofhost",width=Win.w,height=Win.h,frames=stitch.Count,
               items=result.Files.Select(f=>f.Name).ToArray(),anchors=result.Files.Select(result.Anchors).ToArray(),
               warning=false,notice="",autoCopy=true,checkedAll=result.CheckedAll,
               reports=rows.Select(r=>new{r.name,r.image,r.method,r.issue,idx=result.Files.IndexOf(r.asset),box=new[]{r.bounds.X,r.bounds.Y,r.bounds.Width,r.bounds.Height}}).ToArray()
            };
            File.WriteAllText("build/provider.json",JsonSerializer.Serialize(msg));
        }
    }
    public static int Run(){
        using var input=new BinaryReader(File.OpenRead("build/case2.raw"));
        Win.w=input.ReadInt32();Win.h=input.ReadInt32();Win.view=608;
        Win.px=new int[Win.w*Win.h];
        Buffer.BlockCopy(input.ReadBytes(Win.px.Length*4),0,Win.px,0,Win.px.Length*4);
        foreach(var test in new[]{"ok","menu","edge","owner","switch","bitmap","mismatch","pdf-conflict"})Case(test);
        Case("ok",true);
        return 0;
    }
}
