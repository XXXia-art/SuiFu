using System.Drawing;
using SuiFu;
using System.Windows.Automation;

static class LayoutTests {
    public static Rectangle Client;
    public static Frame Image;
    public static int Captures;
    public static AutomationElement RawHit;
    public static void Resolve(){
        Win.front=1;Win.Desktop=new AutomationElement();Win.Chat=Win.Desktop.Add(new AutomationElement{NativeWindowHandle=1});
        var win=new IntPtr(1);
        var frame=new Rectangle(-2570,-10,2580,1460);
        var display=new Rectangle(-2560,0,2560,1440);
        var p=new Point(-1350,485);
        Client=display;
        Captures=0;
        Image=Make(2560,1440,512,92,1206,22,2,true);
        var bounds=Rectangle.FromLTRB(-2045,94,-4,1206);
        ChatPane.Located Detect()=>ChatPane.Resolve(win,frame,display,p).GetAwaiter().GetResult();
        void Refuse(string cause){
            try{Detect();}
            catch(InvalidOperationException){return;}
            throw new Exception("layout should refuse "+cause);
        }
        var fallback=Detect();
        Must(fallback.FromLayout&&fallback.Area==bounds&&Captures==1,"no UIA or negative monitor offset");
        var node=Win.Chat.Add(new AutomationElement{ControlType=ControlType.Window,AutomationId="chat_message_list",BoundingRectangle=bounds});
        Must(!Detect().FromLayout&&Detect().Area==bounds&&Captures==1,"id only");
        node.AutomationId="";node.ClassName="mmui::ChatMsgListView";
        Must(!Detect().FromLayout&&Captures==1,"raw chat class");
        Win.Chat.Children.Clear();node.Parent=Win.Chat;
        RawHit=node.Add(new AutomationElement{ClassName="mmui::ChatImageItemView"});
        Must(Detect().Area==bounds&&Captures==1,"virtualised point ancestor");
        RawHit=null;
        Win.Chat.Children.Add(node);
        Win.Chat.Add(new AutomationElement{ControlType=ControlType.List,Name="消息",BoundingRectangle=Rectangle.Inflate(bounds,-44,-44)});
        Refuse("overlapping message views");
        var saved=p;
        p=new Point(-2265,507);Refuse("pointer outside both overlapping lists");p=saved;
        Must(Captures==1,"bypassed overlap guard by capture");
        Win.Chat.Children.Clear();
        Client=new Rectangle(-2590,0,2590,1440);
        Refuse("cross-display");Must(Captures==1,"captured cross-monitor window");
        Client=display;
        Win.front=7;Refuse("foreground");Win.front=1;
        Must(Captures==1,"captured another app");
        Client=Rectangle.Empty;Image=null;
        Console.WriteLine("PASS id/class UIA, raw point path, geometry fallback on left monitor, ambiguity and display guards.");
    }
    static void Must(bool ok,string what){
        if(!ok)throw new Exception("Layout: "+what);
    }
    // Synthetic colours and flat blocks only. Deliberately no real chat data.
    public static Frame Make(int width,int height,int split,int title,int entry,int inset,int stroke,bool dark,
                bool full=false,bool header=true,bool footer=true,bool divider=true,bool extra=false,bool chunky=false,bool editor=false){
        int bg=dark?0x1f1f1f:0xf5f5f5,side=dark?0x272727:0xededed;
        int border=dark?0x262626:0xe7e7e7,input=dark?0x303030:0xdddddd;
        int[] p=new int[checked(width*height)];
        Array.Fill(p,bg);
        void Block(int x,int y,int w,int h,int col){
            if(w<=0||h<=0)return;
            for(int i=y;i<y+h;i++)Array.Fill(p,col,i*width+x,w);
        }
        if(split>0){
            Block(0,0,split,height,divider?side:bg);
            Block(0,0,split/6,height,side);
            for(int i=title;i<height-60;i+=80){
                Block(split/5,i+4,34,34,0x468eb7);Block(split/5+40,i+8,split/3,11,0x747474);
            }
            if(divider)Block(split-2,0,2,height,dark?0x363636:0xd9d9d9);
        }
        int l=split+(width-split)/20;
        if(chunky)Block(split,0,width-split,title,side);
        if(header)Block(full?0:split,title,(full?width:width-split),stroke,border);
        if(footer)Block(split+inset,entry,width-split-2*inset,stroke,input);
        if(editor){
            int tail=height-12-inset/3;
            Block(split+inset,tail,width-split-2*inset,stroke,input);
            Block(split+inset-9,entry+9,stroke,tail-entry-18,input);
            Block(width-inset+7,entry+9,stroke,tail-entry-18,input);
        }
        if(extra)Block(split+inset,entry-135,width-split-2*inset,stroke,input);
        Block(split+14,title/3,39,9,0x777777);
        Block(width-100,title/3,65,11,0x787878);
        Block(width-91,title+stroke,65,22,0x35d08e);
        Block(l,title+50,Math.Min(313,(width-split)/3),Math.Min(231,(entry-title)/4),0x8765c3);
        Block(width-123,entry-89,72,51,0x35d08e);
        Block(l,entry-45,Math.Min(210,(width-split)/3),45,0x934534);
        return new Frame(width,height,p);
    }
    public static void WideScroll(){
        const int w=2036,h=1112,extent=2830;
        var p=new int[w*extent];
        Array.Fill(p,0x1f1f1f);
        var random=new Random(633);
        int count=0;
        for(int y=32;y<extent-95;){
            bool left=(count%4)<2;
            int side=left?30:w-84;
            bool picture=count%8==0;
            int width=picture?312:random.Next(54,232),height=picture?235:54;
            int start=left?105:w-105-width;
            for(int j=0;j<height&&y+j<extent;j++){
                int row=(y+j)*w;
                if(j<54)for(int x=0;x<54;x++)p[row+x+side]=(x+j*6)%13<4?0x255986:0xe0d09a;
                for(int x=0;x<width;x++){
                    int background=left?0x2e2e2e:0x35d08e;
                    bool glyph=x>=12&&x<width-12&&j>=18&&j<36&&random.Next(3)==0;
                    p[row+start+x]=picture?random.Next(0x1000000):glyph?(left?0xe3e3e3:0x000000):background;
                }
            }
            y+=height+random.Next(27,85);count++;
        }
        Frame Page(int pos){
            var a=new int[w*h];Array.Copy(p,pos*w,a,0,w*h);
            return new Frame(w,h,a);
        }
        var trace=new ChatLines(Page(0),40);
        int place=0;
        foreach(int at in new[]{157,320,480,685,876,1033,1201,1366,1567,1673,1400,1234,1440}){
            var step=trace.Move(Page(at));
            Must(step.Status==Quality.Aligned&&trace.Pages.Position==at,
                $"wide dark conversation {place}->{at}, got {trace.Pages.Position} {step.Status} {step.Error}");
            place=at;
        }
        Must(trace.Select(915,out var span),"wide dark selection");
        var shot=span.Crop(trace.Pages.Finish(),w);
        Must(shot.AsSpan().SequenceEqual(p.AsSpan(40*w,(place+915-40)*w)),"wide dark stitched image differs");
        Console.WriteLine("PASS wide dark scrolling with sparse messages, 13 moves, reversals and pixel-exact output.");
    }
    public static void Run(){
        int count=0;
        foreach(bool dark in new[]{false,true})
        foreach(int scale in new[]{100,125,150,175,200,225})
        foreach(bool standalone in new[]{false,true})
        foreach(bool full in new[]{true,false}){
            int w=(standalone?690:1530)*scale/100,h=845*scale/100,left=standalone?0:306*scale/100;
            int top=52*scale/100,bottom=690*scale/100,inset=15*scale/100,stroke=(scale+50)/100;
            var screen=Make(w,h,left,top,bottom,inset,stroke,dark,full,editor:true);
            var r=ChatLayout.Find(screen,new Point(left+Math.Max(100,(w-left)/3),h/2));
            Must(!r.IsEmpty&&r.Left>=left&&r.Left<=left+6&&r.Right==w-4&&r.Top==top+stroke&&r.Bottom==bottom,
                 $"bad layout {r} for {w} {h} {left} {top} {bottom} {inset} {stroke} {dark} {full}");
            if(!standalone)Must(ChatLayout.Find(screen,new Point(left/2,h/2)).IsEmpty,"sidebar accepted");
            count++;
        }
        var pt=new Point(1024,444);
        Frame Wide(bool top=true,bool bottom=true,bool line=true,bool extra=false,bool all=false,bool stepped=false)
            =>Make(2560,1440,512,92,1206,22,2,true,all,top,bottom,line,extra,stepped);
        Must(ChatLayout.Find(Wide(),pt)==Rectangle.FromLTRB(515,94,2556,1206),"wide dark main window");
        Must(ChatLayout.Find(Wide(false,true,true,false,false,true),pt).Top==92+1,"flat header change");
        Must(ChatLayout.Find(Wide(false),pt).IsEmpty,"missing header");
        var entire=Wide();
        for(int y=0;y<entire.Height;y++)if(y==92||y==93||y==1206||y==1207)
            Array.Fill(entire.Pixels,0x2c2c2c,y*entire.Width,entire.Width);
        Must(ChatLayout.Find(entire,pt).IsEmpty,"whole window with a contacts list accepted");
        var cropped=Make(2560,1394,490,90,1203,32,1,true,false,true,true,true,false,false,true);
        Must(ChatLayout.Find(cropped,new Point(1946,715))==Rectangle.FromLTRB(493,91,2556,1203),"input outline leaked");
        var lowerOnly=Make(2560,1394,490,90,1203,32,1,true,false,true,false,true,false,false,true);
        Must(ChatLayout.Find(lowerOnly,pt).IsEmpty,"bottom border accepted as composer top");
        Must(ChatLayout.Find(Wide(true,false),pt).IsEmpty,"missing composer");
        foreach(bool rims in new[]{true,false}){
            var covered=Make(900,960,0,118,547,25,2,true,editor:rims);
            for(int y=506;y<547;y++)Array.Fill(covered.Pixels,0x303030,y*900+420,372);
            var bounds=ChatLayout.Find(covered,new Point(101,314));
            Must(rims?bounds==Rectangle.FromLTRB(3,120,896,547):bounds.IsEmpty,
                "a file touching the input border needs both editor rims");
        }
        Must(ChatLayout.Find(Wide(true,true,false,false,true),pt).IsEmpty,"invented divider");
        Must(ChatLayout.Find(Wide(extra:true),pt).IsEmpty,"competing dividers");
        Must(ChatLayout.Find(Wide(),new Point(80,512)).IsEmpty,"left contacts");
        Must(ChatLayout.Find(Wide(),new Point(690,25)).IsEmpty,"title bar");
        Must(ChatLayout.Find(Wide(),new Point(1436,1295)).IsEmpty,"text editor");
        Must(ChatLayout.Find(new Frame(1024,768,new int[1024*768]),new Point(400,200)).IsEmpty,"empty window");
        Console.WriteLine($"PASS {count} DPI, dark/light, main/detached layout tests. No sidebar or input area. Ambiguous, incomplete and blank panes refused.");
    }
}
