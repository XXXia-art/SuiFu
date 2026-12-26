using System.Drawing;
using System.Text.Json;
using System.Windows.Automation;
using SuiFu;

static class LineTests {
    static void Must(bool passed,string message){
        if(!passed)throw new Exception("Chat lines: "+message);
    }
    static void Reject(Action op,string message){
        try{op();}catch(InvalidOperationException){return;}
        throw new Exception("Unexpected acceptance: "+message);
    }
    static void Reset(){
        Win.front=1;Win.scenario="ok";Win.saved.Clear();Win.copied.Clear();
        Win.Desktop=new AutomationElement();
        Win.Chat=Win.Desktop.Add(new AutomationElement{NativeWindowHandle=1});
    }
    static void Panes(){
        Reset();
        var frame=new Rectangle(-1530,31,1420,913);
        var display=new Rectangle(-1600,0,1600,960);
        var pane=new Rectangle(-1130,112,989,595);
        var point=new Point(-778,455);
        AutomationElement Add(string title,Rectangle bounds)=>Win.Chat.Add(new AutomationElement{
            ControlType=ControlType.List,Name=title,BoundingRectangle=bounds
        });
        Rectangle Detect()=>ChatPane.Detect(new IntPtr(1),frame,display,point);
        Add("会话",new Rectangle(-1410,115,280,750));
        Add("聊天记录",new Rectangle(-1250,110,930,510));
        Add("Messages",new Rectangle(-1630,130,762,603));
        Add("Messages",frame);
        Add("消息",pane).IsOffscreen=true;
        Add("Messages",pane).ProcessId=457;
        Reject(()=>Detect(),"session/history/hidden or foreign pane");
        var list=Add("消息",pane);
        foreach(var name in new[]{"消息","訊息","Messages","messages","消息列表"}){
            list.Name=name;Must(Detect()==pane,"wrong pane: "+name);
        }
        list.Name="";
        Reject(()=>Detect(),"unknown list accepted");
        list.Add(new AutomationElement{ClassName="mmui::ChatImageItemView"});
        Must(Detect()==pane,"anonymous message list");
        var other=Add("Messages",new Rectangle(-1190,91,915,589));
        Reject(()=>Detect(),"two overlapping chats");
        other.BoundingRectangle=new Rectangle(-520,275,360,266);
        Must(Detect()==pane,"pointer disambiguation");
        Win.front=9;
        Reject(()=>Detect(),"stale foreground");
        Console.WriteLine("PASS named and unnamed message lists, multiple monitors, sidebar, ambiguity, hidden and stale windows.");
    }
    static void Init(){
        using var input=new BinaryReader(File.OpenRead("build/case2.raw"));
        Win.w=input.ReadInt32();Win.h=input.ReadInt32();Win.view=608;
        Win.px=new int[Win.w*Win.h];
        Buffer.BlockCopy(input.ReadBytes(Win.px.Length*4),0,Win.px,0,Win.px.Length*4);
    }
    static void Traverse(ChatLines lines,int begin,int finish){
        int sign=Math.Sign(finish-begin);
        for(int y=begin;y!=finish;){
            int next=y+sign*Math.Min(153,Math.Abs(y-finish));
            var step=lines.Move(Win.Slice(next));
            Must(step.Status==Quality.Aligned&&step.Delta==next-y,"unexpected transition");
            y=next;
        }
    }
    static void Core(){
        var top=new ChatLines(Win.Slice(0),100);
        Must(!top.Select(101,out _)&&!top.Select(-1,out _)&&!top.Select(610,out _),"bounds");
        Must(!top.Select(100,out _),"same line");
        Must(top.Move(Win.Slice(Win.h-Win.view)).Status==Quality.Uncertain,"gap");
        Must(!top.Select(260,out _),"gap confirmation");
        top.Move(Win.Slice(0));
        Must(top.Select(130,out var narrow)&&narrow.Height==30,"short recovery");
        var random=new Random(972);
        int total=0;
        for(int i=0;i<24;i++){
            int initial=random.Next(0,Win.h-Win.view+1);
            int first=random.Next(Win.view+1);
            var trace=new ChatLines(Win.Slice(initial),first);
            int pos=initial;
            foreach(int point in new[]{i%2==0?0:Win.h-Win.view,random.Next(0,Win.h-Win.view+1)}){
                Traverse(trace,pos,point);pos=point;
                Must(trace.StartInView==initial+first-pos,"start drift");
            }
            int[] pixels=trace.Pages.Finish();
            foreach(int end in new[]{0,58,244,460,Win.view}){
                var a=initial+first;var b=pos+end;
                bool ok=trace.Select(end,out var span);
                Must(ok==(Math.Abs(a-b)>=ChatLines.Minimum),"min distance");
                if(!ok)continue;
                var crop=span.Crop(pixels,Win.w);
                Must(crop.Length==Math.Abs(a-b)*Win.w,"extra rows");
                Must(crop.AsSpan().SequenceEqual(Win.px.AsSpan(Math.Min(a,b)*Win.w,crop.Length)),"incorrect chat pixels");
                total++;
            }
        }
        Console.WriteLine($"PASS {total} precise pixel crops after changing direction. Gap, minimum distance, reverse motion and top/bottom controls verified.");
    }
    static void Pick(int a,int b,int initial,int final,string[] wanted,bool partial=false,string id="",bool detour=false){
        Reset();
        var lines=new ChatLines(Win.Slice(initial),a-initial);
        int pos=initial;
        if(detour){
            Traverse(lines,pos,Win.h-Win.view);Traverse(lines,Win.h-Win.view,0);pos=0;
        }
        Traverse(lines,pos,final);
        Must(lines.Select(b-final,out var span),"invalid test endpoints");
        Win.at=final;Win.Refresh();
        var stack=lines.Pages;
        var raw=stack.Finish();var exact=span.Crop(raw,Win.w);
        int start=Math.Min(a,b);
        Must(exact.Length==Math.Abs(b-a)*Win.w,"height");
        Must(exact.AsSpan().SequenceEqual(Win.px.AsSpan(start*Win.w,exact.Length)),"wrong selected pixels");
        var result=new Outcome{Width=Win.w,Height=span.Height,LineMode=true};
        var plan=new Walk(stack,raw,span);
        Win.GetWindowRect(new IntPtr(1),out var geometry);
        var provider=new WeChatMenu(new IntPtr(1),new Rectangle(0,0,Win.w,Win.view),geometry,plan,result,CancellationToken.None,t=>{});
        string failure="";
        try{provider.Collect();}catch(InvalidOperationException ex){failure=ex.Message;}
        if(partial)Must(!result.CheckedAll&&result.Seen.Unresolved>0&&failure.Contains("卡片"),"split card was not flagged "+failure);
        else Must(result.CheckedAll&&failure.Length==0,"unverified range "+a+" "+b+" "+failure);
        if(initial==final&&!detour)Must(plan.Pages==1,"unnecessary replay");
        var rows=result.Seen.Rows.OrderBy(r=>r.bounds.Y).ToArray();
        Must(rows.All(r=>r.bounds.Top>=0&&r.bounds.Bottom<=span.Height),"outside report");
        Must(rows.Select(r=>r.asset?.Name).SequenceEqual(wanted),"selection had an extra or missing attachment: "+a+".."+b);
        Must(Win.saved.Concat(Win.copied).All(f=>wanted.Contains(f)),"outside menu invoked");
        Must(result.Files.Count==wanted.Length,"attachment count mismatch");
        var yByName=new Dictionary<string,int>{{A,256},{B,658},{Pdf,956},{Csv,1288}};
        foreach(var row in rows){
            Must(row.bounds.Top==yByName[row.asset.Name]-start,"anchor moved");
            Must(result.Anchors(row.asset).Single()[1]==row.bounds.Top,"incorrect protocol y");
            Must(row.asset.Bytes.SequenceEqual(File.ReadAllBytes("web/media/"+row.asset.Name)),"wrong bytes");
        }
        Console.WriteLine($"PASS {a} -> {b}, pages {plan.Pages}, {string.Join(' ',wanted)} {(partial?"partial prevented automatic copy":"")}");
        if(!String.IsNullOrEmpty(id)){
            result.Files.Insert(0,new Asset("聊天截图.png",new byte[]{}));
            var request=new{type="shot",id,lineMode=true,width=Win.w,height=span.Height,frames=stack.Count,
                items=result.Files.Select(t=>t.Name).ToArray(),anchors=result.Files.Select(result.Anchors).ToArray(),
                warning=partial,notice=failure,autoCopy=result.CheckedAll&&!partial,checkedAll=result.CheckedAll,selectionCount=0,
                reports=rows.Select(r=>new{r.name,r.image,r.method,r.issue,idx=result.Files.IndexOf(r.asset),box=new[]{r.bounds.X,r.bounds.Y,r.bounds.Width,r.bounds.Height}}).ToArray()};
            File.WriteAllText("build/"+id+".json",JsonSerializer.Serialize(new{msg=request,top=start,bottom=Math.Max(a,b)}));
            using var file=new BinaryWriter(File.Create("build/"+id+".raw"));
            file.Write(Win.w);file.Write(span.Height);
            byte[] bytes=new byte[exact.Length*4];Buffer.BlockCopy(exact,0,bytes,0,bytes.Length);file.Write(bytes);
        }
    }
    const string A="旧方案-A.png",B="导轨座-B.png",Pdf="验收要求.pdf",Csv="用料清单.csv";
    public static void Run(){
        Panes();WindowTests.Run();LayoutTests.Run();LayoutTests.Resolve();LayoutTests.WideScroll();Init();Core();
        Pick(482,1176,0,918,new[]{B,Pdf},false,"lineDown");
        Pick(1176,482,918,0,new[]{B,Pdf},false,"lineUp");
        Pick(482,1176,320,714,new[]{B,Pdf},false,"lineTurn",true);
        Pick(585,1040,535,535,new[]{B,Pdf},false,"lineShort");
        Pick(1040,585,535,535,new[]{B,Pdf});
        Pick(20,247,0,0,Array.Empty<string>(),false,"lineText");
        Pick(0,Win.h,0,918,new[]{A,B,Pdf,Csv},false,"lineAll");
        Pick(338,1176,0,918,new[]{B,Pdf},true,"lineCut");
        Pick(1017,482,918,0,new[]{B},true);
        Pick(20,257,0,0,Array.Empty<string>(),true);
        Pick(256,406,0,0,new[]{A});
        Pick(413,918,220,918,new[]{B});
        Pick(918,413,660,0,new[]{B});
        Pick(956,1037,820,820,new[]{Pdf});
        var chat=File.ReadAllBytes("web/media/聊天记录.png");
        var packet=new Packet();packet.Begin("exact",1);packet.BeginFile("01_聊天记录.png",chat.Length);packet.Add(chat);
        Must(!packet.MatchesSingleChat(new Asset("聊天截图.png",chat)),"incomplete packet");
        packet.Seal();
        Must(packet.MatchesSingleChat(new Asset("聊天截图.png",chat)),"verified chat rejected");
        var bad=(byte[])chat.Clone();bad[54]^=1;
        Must(!packet.MatchesSingleChat(new Asset("聊天截图.png",bad))&&!packet.MatchesSingleChat(null),"wrong chat");
        Console.WriteLine("PASS exact screenshot-only transfer.");
        LineSessionTests.Run();
        NativeTests.Run();
        PortTests.Run();
    }
}
