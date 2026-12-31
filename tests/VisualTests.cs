using System.Drawing;
using SuiFu;

// No client or screenshot fixture. The input is generated from geometric
// shapes so that pixel boundaries and OCR failure cases are reproducible.
static class VisualTests {
    static void Must(bool yes,string reason){
        if(!yes)throw new Exception("visible attachments: "+reason);
    }
    static void Cards(double scale,bool right,bool dark){
        int Px(int n)=>(int)Math.Round(n*scale);
        int w=Px(590),h=Px(510);
        int bg=dark?0x1f1f1f:0xf5f5f5;
        int tile=dark?0x303030:0xffffff;
        int[] pixels=Enumerable.Repeat(bg,w*h).ToArray();
        void Block(int x,int y,int width,int height,int c){
            for(int row=y;row<y+height;row++)Array.Fill(pixels,c,w*row+x,width);
        }
        Rectangle Bubble(int top,int width,int height,int colour,bool avatar=true){
            int x=right?w-Px(68)-Px(width):Px(68),y=Px(top);
            if(avatar)Block(right?w-Px(55):Px(19),y,Px(36),Px(36),0x909090);
            Block(x,y,Px(width),Px(height),colour);
            return new Rectangle(x,y,Px(width),Px(height));
        }
        Bubble(18,250,46,right?0x35d08e:tile);
        var image=Bubble(86,240,154,0x1c6095);
        Block(image.X+Px(12),image.Y+Px(18),Px(204),Px(97),0xe2f2fb);
        var doc=Bubble(270,247,86,tile);
        Block(doc.Right-Px(46),doc.Y+Px(10),Px(32),Px(41),0xde4141);
        // A same-size thumbnail-shaped block without its adjacent avatar.
        var other=Bubble(390,180,83,0x327c72,false);
        Block(other.X+Px(9),other.Y+Px(12),Px(137),Px(55),0x693e98);
        List<VisualCards.Card> Find(int start,int end)=>VisualCards.Find(pixels,w,new ChatRange(start,end),scale);
        var rows=Find(0,h);
        Must(rows.Count==2&&!rows.Any(r=>r.Split),$"{scale} {right} {dark} got {rows.Count} hits");
        Must(!rows[0].File&&rows[0].Box==image&&rows[1].File&&rows[1].Box==doc,"wrong identity or coordinates");
        var one=Find(doc.Top-4,doc.Bottom+4);
        Must(one.Count==1&&one[0].Box.Y==4&&one[0].File&&!one[0].Split,"selection origin");
        Must(Find(0,image.Top-3).Count==0,"text confused with an attachment");
        Must(Find(image.Top+Px(12),h).Any(r=>r.Split),"cut picture accepted");
        Must(Find(0,doc.Top+Px(23)).Any(r=>r.Split),"cut file accepted");
        Must(Find(doc.Bottom-3,h).Any(r=>r.Split),"bottom strip accepted");
        Must(Find(0,doc.Top+1).Any(r=>r.Split),"one pixel strip accepted");
        var tail=Find(image.Bottom-1,h);
        Must(tail.Count==1&&tail[0].File&&!tail[0].Split,"stray top edge hid a later file");
        Must(Find(image.Bottom-2,h).Any(r=>r.Split),"two pixel cut accepted");
        Must(Find(image.Bottom-1,doc.Top-4).Any(r=>r.Split),"only clipped picture accepted");
        int marker=image.Bottom*w+image.Left;
        pixels[marker]=tile;
        Must(Find(image.Bottom-1,h).Any(r=>r.Split),"no separating gap");
        pixels[marker]=bg;
        // In the generic file glyph the blue/grey contrast is lower than
        // the colour threshold used for red PDF and orange archive icons.
        int glyph=doc.Right-Px(47);
        Block(doc.Right-Px(46),doc.Y+Px(10),Px(32),Px(41),tile);
        Block(glyph,doc.Y+Px(14),Px(32),Px(40),dark?0x525c77:0xa6b1c4);
        Block(glyph+Px(13),doc.Y+Px(27),Px(6),Px(11),dark?0xa7b5ca:0xf2f4f7);
        var generic=Find(doc.Top-4,doc.Bottom+4);
        Must(generic.Count==1&&generic[0].File&&!generic[0].Split,$"muted file glyph {scale} {right} {dark} "+
            string.Join(" ",generic.Select(c=>c.Box.ToString()+"/"+c.File+"/"+c.Split)));
        var plan=new Walk(new Stitch(new Frame(w,h,pixels)),pixels,new ChatRange(image.Top-9,doc.Bottom+3));
        var all=plan.FindCards(scale);
        Must(all.Count==2&&all[0].Box.Y==9&&all[1].Box.Y==doc.Y-image.Y+9,"walk offsets");
        Block(glyph,doc.Y+Px(14),Px(32),Px(40),tile);
        Block(right?doc.Right:doc.Left-Px(5),doc.Top+Px(10),Px(5),Px(6),tile);
        for(int i=0;i<4;i++)Block(doc.X+Px(9),doc.Y+Px(10+i*15),Px(220),Px(2),0x888888);
        Must(Find(doc.Top-4,doc.Bottom+4).Count==0,$"text with bubble tail at {scale} {right} {dark}");
        Must(VisualCards.Find(pixels,w,new ChatRange(0,h),double.NaN).Count==0,"invalid DPI");
        Array.Fill(pixels,0x159a5d);
        Must(Find(0,h).Count==0,"coloured wallpaper");
    }
    static void MainPane(double scale,bool right,bool dark){
        int Px(int n)=>(int)Math.Round(n*scale);
        int w=Px(562),h=Px(690),bg=dark?0x1e1e1f:0xededed;
        var pixels=Enumerable.Repeat(bg,w*h).ToArray();
        void Fill(int x,int y,int width,int height,int color){
            for(int i=0;i<height;i++)Array.Fill(pixels,color,(y+i)*w+x,width);
        }
        Rectangle Image(int y,int width,int height,int color){
            var b=new Rectangle(right?w-Px(69)-Px(width):Px(69),Px(y),Px(width),Px(height));
            Fill(right?w-Px(55):Px(19),b.Y,Px(36),Px(36),0x888888);
            Fill(b.X,b.Y,b.Width,b.Height,color);
            return b;
        }
        var page=Image(9,228,160,0xffffff);
        for(int i=16;i<148;i+=12)Fill(page.X+Px(9),page.Y+Px(i),Px(196),Px(2),0x535353);
        var phone=Image(189,111,246,0x070809);
        Fill(phone.X+Px(24),phone.Y+Px(15),Px(62),Px(205),0x505052);
        // A vertical seam exactly on the old single-column test and
        // horizontal details matching the surrounding chat background.
        int x=right?w-1-Px(83):Px(83);
        Fill(x,phone.Y+Px(42),Px(2),Px(124),bg);
        for(int y=16;y<238;y+=24)Fill(phone.X+Px(4),phone.Y+Px(y),Px(100),Px(1),bg);
        var prose=Image(455,228,160,0xffffff);
        for(int i=16;i<148;i+=12)Fill(prose.X+Px(9),prose.Y+Px(i),Px(196),Px(2),0x535353);
        Fill(right?prose.Right:prose.Left-Px(5),prose.Top+Px(10),Px(5),Px(6),0xffffff);
        var cards=VisualCards.Find(pixels,w,new ChatRange(0,h),scale);
        Must(cards.Count==2&&cards[0].Box==page&&cards[1].Box==phone&&cards.All(c=>!c.File&&!c.Split),
            $"page/portrait/text at {scale} {right} {dark}: "+string.Join(" ",cards.Select(c=>c.Box)));
        var split=VisualCards.Find(pixels,w,new ChatRange(phone.Y+3,phone.Bottom+4),scale);
        Must(split.Count==1&&split[0].Split,"clipped phone");
    }
    // Incoming group messages have a sender line above the media, while the
    // avatar starts at the sender line. No real names or chat images needed.
    static void GroupMessages(double scale,bool dark){
        int Px(int n)=>(int)Math.Round(n*scale);
        int w=Px(700),h=Px(500),bg=dark?0x1e1e1f:0xededed,tile=dark?0x303030:0xffffff;
        var pixels=Enumerable.Repeat(bg,w*h).ToArray();
        void Block(int x,int y,int width,int height,int color){
            for(int i=0;i<height;i++)Array.Fill(pixels,color,w*(y+i)+x,width);
        }
        Rectangle Incoming(int top,int width,int height,int color,int offset){
            var box=new Rectangle(Px(68),Px(top),Px(width),Px(height));
            int head=box.Top-Px(offset);
            Block(Px(18),head,Px(36),Px(36),0x968278);
            for(int i=0;i<6;i++)Block(box.X+Px(10*i),head+Px(4),Px(6),Px(10),0x888888);
            Block(box.X,box.Y,box.Width,box.Height,color);
            return box;
        }
        var photo=Incoming(38,246,139,0x212635,22);
        Block(photo.X+Px(35),photo.Y+Px(9),Px(184),Px(105),0x316078);
        var doc=Incoming(220,247,105,tile,25);
        Block(doc.Right-Px(47),doc.Y+Px(14),Px(32),Px(40),dark?0x525c77:0xa6b1c4);
        var text=Incoming(368,226,84,tile,22);
        for(int i=0;i<3;i++)Block(text.Left+Px(9),text.Top+Px(12+18*i),Px(194),Px(2),0x888888);
        Block(text.Left-Px(5),text.Top+Px(10),Px(5),Px(6),tile);
        List<VisualCards.Card> Find(int top,int bottom)=>VisualCards.Find(pixels,w,new ChatRange(top,bottom),scale);
        void Check(string label){
            var cards=Find(0,h);
            Must(cards.Count==2&&!cards.Any(c=>c.Split)&&!cards[0].File&&cards[0].Box==photo&&
                 cards[1].File&&cards[1].Box==doc,$"{label} at {scale} dark={dark} "+string.Join(" ",cards.Select(c=>c.Box)));
        }
        Check("group sender row");
        // A few rows hit a patch of the chat colour *inside* the thumbnail.
        // Both outside edges are uninterrupted throughout those rows.
        Block(photo.Left+Px(25),photo.Top+Px(71),Px(7),Px(4)+1,bg);
        Check("interior seam");
        int start=Px(9);
        var walk=new Walk(new Stitch(new Frame(w,h,pixels)),pixels,new ChatRange(start,photo.Bottom+Px(8)));
        var selected=walk.FindCards(scale);
        Must(selected.Count==1&&selected[0].Box.Y==photo.Y-start&&selected[0].Box.Height==photo.Height,
            "sender lookup changed selection origin");
        Must(Find(photo.Top-2,photo.Bottom+Px(8)).Count==0,"borrowed sender pixels above selection");
        Must(Find(photo.Top+Px(10),photo.Bottom+Px(8)).Any(c=>c.Split),"clipped group photo");
        Must(Find(0,doc.Top+Px(10)).Any(c=>c.Split),"clipped group file");
        // A different message's avatar above the photo cannot justify it.
        Block(Px(18),photo.Top+Px(4),Px(36),Px(36),bg);
        Must(Find(0,photo.Bottom+Px(8)).Count==0,"single row of avatar overlap");
        Block(Px(18),photo.Top,Px(36),Px(4),bg);
        Must(Find(0,photo.Bottom+Px(8)).Count==0,"accepted avatar ending before photo");
        Block(Px(18),photo.Top-Px(22),Px(36),Px(22),bg);
        Must(Find(0,photo.Bottom+Px(8)).Count==0,"nickname alone was treated as an avatar");
    }
    static void MediaGap(double scale,bool right,bool dark){
        int Px(int n)=>(int)Math.Round(n*scale);
        int w=Px(600),h=Px(350),bg=dark?0x1e1e1f:0xededed;
        var pixels=Enumerable.Repeat(bg,w*h).ToArray();
        void Block(int x,int y,int width,int height,int color){
            for(int i=0;i<height;i++)Array.Fill(pixels,color,w*(y+i)+x,width);
        }
        int width=Px(246),x=right?w-Px(68)-width:Px(68);
        int avatar=right?w-Px(54):Px(18),gap=Px(4)+1;
        Rectangle Photo(int y){
            Block(avatar,y,Px(36),Px(36),0x907f85);
            Block(x,y,width,Px(139),0x212635);
            Block(x+Px(35),y+Px(9),Px(176),Px(105),0x456799);
            return new Rectangle(x,y,width,Px(139));
        }
        var first=Photo(Px(20));
        var second=Photo(first.Bottom+gap);
        Block(right?first.Right-Px(36):x+Px(25),first.Top+Px(71),Px(11),gap,bg);
        var cards=VisualCards.Find(pixels,w,new ChatRange(0,h),scale);
        Must(cards.Count==2&&cards[0].Box==first&&cards[1].Box==second&&cards.All(c=>!c.Split&&!c.File),
            $"internal patch vs blank message gap {scale} {right} {dark} "+string.Join(" ",cards.Select(c=>c.Box)));
    }
    static void PointerOcclusion(){
        const int w=843,h=824;
        var area=new Rectangle(369,683,371,129);
        var frozen=new Frame(w,h,Enumerable.Range(0,w*h).Select(i=>i&0xffffff).ToArray());
        var stack=new Stitch(frozen);
        var walk=new Walk(stack,stack.Finish(),new ChatRange(277,816));
        var live=new Frame(w,h,(int[])frozen.Pixels.Clone());
        var cursor=new Point(522,816);
        for(int y=776;y<812;y++)Array.Fill(live.Pixels,0x0561fd,y*w+482,90);
        Must(walk.Check(live)&&!walk.SamePixels(live,0,area),"cursor must not pass regular card check");
        Must(walk.ChangedNearPointer(live,area,cursor,78),"local repaint candidate");
        Must(!walk.ChangedNearPointer(live,area,new Point(522,801),78),"inside card");
        Must(!walk.ChangedNearPointer(live,area,new Point(120,816),78),"unrelated pointer");
        live.Pixels[area.Y*w+area.X]^=0xffffff;
        Must(!walk.ChangedNearPointer(live,area,cursor,78),"unrelated pixel changed");
        var clean=walk.Patch(area);
        Must(walk.PatchMatches(area,clean)&&clean[0]==frozen.Pixels[area.Y*w+area.X],"selection offset");
        clean[^1]^=1;
        Must(!walk.PatchMatches(area,clean)&&!walk.PatchMatches(area,null),"non-identical repaint");
        Must(!walk.PatchMatches(new Rectangle(369,690,371,129),clean),"outside selection");
    }
    static void Menus(){
        MenuProof.Caption At(string label,int y,int width=52)=>new(label,new Rectangle(4,y,width,17));
        var menu=new[]{At("复 制",17,36),At("转发",47),At("收藏",78),At("在文件夹中显示",110,114),
                        At("另 存 为 …",145),At("删除",177)};
        var zoom=menu.ToArray();
        zoom[4]=At("另存为...",146);
        bool Ok(MenuProof.Caption[] a,MenuProof.Caption[] b,bool photo=false)=>
            MenuProof.Confirm(a,b,photo,new Size(140,205),1,out _,out _);
        Must(Ok(menu,zoom),"save/copy captions");
        var noSave=menu.Where(x=>!x.Save).ToArray();
        bool Copy(MenuProof.Caption[] a,MenuProof.Caption[] b)=>
            MenuProof.ConfirmCopy(a,b,false,new Size(140,205),1,out _);
        Must(Copy(noSave,noSave)&&!Ok(noSave,noSave),"copy depended on a Save As caption");
        Must(!Copy(noSave,noSave.Append(At("复制",97)).ToArray()),"ambiguous copy-only command");
        Must(!Copy(noSave,noSave.Select(x=>x.Copy?At("复制链接",17):x).ToArray()),"copy link as copy");
        Must(!Copy(noSave,noSave.Select(x=>x.Copy?At("复制",117):x).ToArray()),"moved menu while copying");
        MenuProof.Caption[] Commands(string label)=>new[]{At(label,17,82),At("复制",47),At("转发",77),
            At("多选",107),At("删除",137)};
        bool Action(MenuProof.Caption[] a,MenuProof.Caption[] b,DownloadAction expected)=>
            MenuProof.DirectCommand(a,b,false,new Size(140,205),1,out var state,out var box)&&
            state==expected&&box.Top==17;
        foreach(string label in new[]{"下载","下 载 文 件","接收","下載檔案","Download file","Receive file"})
            Must(Action(Commands(label),Commands(label),DownloadAction.Start),"download command "+label);
        foreach(string label in new[]{"下载中…","正在下载","取消下载","暂停下载","Cancel download"})
            Must(Action(Commands(label),Commands(label),DownloadAction.Waiting),"pending command "+label);
        foreach(string label in new[]{"打开","下载到…","下载并打开","下载全部","复制链接","另存为…","转发","Download to..."})
            Must(MenuProof.Download(label)==DownloadAction.None&&!Action(Commands(label),Commands(label),DownloadAction.Start),
                "unsafe download "+label);
        var get=Commands("下载文件");
        Must(!Action(get,Commands("接收"),DownloadAction.Start)&&
             !Action(get,Commands("打开"),DownloadAction.Start)&&
             !Action(get,get.Append(At("接收",172)).ToArray(),DownloadAction.Start),"ambiguous download");
        var split=Commands("下载").Append(At("并打开",18)).ToArray();
        Must(!Action(split,split,DownloadAction.Start),"split compound command");
        Must(!MenuProof.CompleteLine(new Rectangle(40,5,28,14),new Size(160,40),1,
            (x,y)=>x>8&&x<67?0xffffff:0),"unread cancel prefix");
        Must(!MenuProof.CompleteLine(new Rectangle(6,5,28,14),new Size(160,40),1,
            (x,y)=>x>=6&&x<96?0xffffff:0),"unread open suffix");
        Must(!MenuProof.ReadDirect((z,c)=>c==150?(z==1?Commands("下载并打开"):get):get,
            false,new Size(140,205),1.5,out _,out _),"retry ignored a conflicting command");
        var direct=new[]{At("复制文件",17),At("转发",47),At("多选",77),At("删除",107)};
        Must(Action(direct,direct,DownloadAction.None),"file copy required show-in-folder");
        Must(!MenuProof.DirectCommand(get,get,true,new Size(140,205),1,out _,out _),"file command on photo");
        Must(!Ok(menu,zoom,true),"file menu as picture");
        var image=menu.ToArray();image[3]=At("用窗口打开",110,98);
        Must(Ok(image,image,true)&&!Ok(menu,image),"ambiguous popup");
        Must(!Ok(menu,zoom.Append(At("复制",92)).ToArray()),"duplicate copy");
        Must(!Ok(menu,zoom.Append(At("另存为",103)).ToArray()),"duplicate save");
        foreach(string name in new[]{"删除","另存为到收藏","发送","转发","复制链接","另存为......"}){
            var second=zoom.ToArray();second[4]=At(name,146);
            Must(!Ok(menu,second),"unconfirmed command "+name);
        }
        var moved=zoom.ToArray();moved[4]=At("另存为",168);
        Must(!Ok(menu,moved),"popup moved between observations");
        var outside=menu.ToArray();outside[4]=At("另存为",193);
        Must(!Ok(outside,outside),"out-of-window menu");
        Must(!Ok(menu,menu.Take(3).ToArray()),"clipped menu");
        foreach(string title in new[]{"另存为...","另存為…","Save As...","另存为","保存"})
            Must(WeChatMenu.IsSaveTitle(title),"dialog "+title);
        foreach(string title in new[]{"打开","保存更改","另存为其他","发送","另存为......",""})
            Must(!WeChatMenu.IsSaveTitle(title),"unexpected dialog "+title);
    }
    public static void Run(){
        foreach(double dpi in new[]{1.0,1.25,1.5,1.75,2.0,2.25})
            foreach(bool dark in new[]{false,true}){
                GroupMessages(dpi,dark);
                foreach(bool right in new[]{false,true}){
                    Cards(dpi,right,dark);
                    MainPane(dpi,right,dark);
                    MediaGap(dpi,right,dark);
                }
            }
        PointerOcclusion();
        var name=VisualCards.Filename(new[]{"验 收 要 求 . p d f","179.9K","微信电脑版"});
        Must(name=="验收要求.pdf","local OCR spacing");
        Must(VisualCards.MatchesLabel("验收 要求.PDF",name),"literal file spaces");
        Must(!VisualCards.MatchesLabel("验收要求 (1).pdf",name),"suffix mismatch");
        Must(!VisualCards.MatchesLabel("验收要求.pdf.exe",name),"executable");
        var first=VisualCards.Filename(new[]{"装配 设计","01.stl","24.6M","微信电脑版"});
        var second=VisualCards.Filename(new[]{"装配设计01","总装mm.stl","24.6M"});
        Must(first=="装配设计01.stl"&&second=="装配设计01总装mm.stl","wrapped STL titles lost their prefixes");
        Must(VisualCards.MatchesLabel("装配_设计01_总装_mm.stl",second)&&
             !VisualCards.MatchesLabel("装配_设计02_总装_mm.stl",second)&&
             !VisualCards.MatchesLabel("总装_mm.stl",second),"underscore and revision handling");
        Must(VisualCards.AgreedName(new[]{first,second,first})==first&&VisualCards.AgreedName(new[]{first,second})==null,
             "no consensus on file caption");
        Must(VisualCards.Filename(new[]{"建筑设计_交付","包.zi","p","163.9M"})=="建筑设计_交付包.zip","split extension");
        Must(VisualCards.Filename(new[]{"这是省略…","01.stl","24.6M"})==null,"truncated name recovered as a suffix");
        Must(Formats.Describe("mmui::ChatFileItemView","文件\n装配_设计01_\n总装_mm.stl\n24.6M",out var photo,out var native)&&
             !photo&&native=="装配_设计01_总装_mm.stl","wrapped UIA title");
        Must(VisualCards.Filename(new[]{"a.pdf","b.pdf"})==null,"conflicting names");
        foreach(string bad in new[]{@"C:\tmp\a.pdf","../a.pdf","名…称.pdf","a.exe","a.pdf.exe","文件",""})
            Must(VisualCards.Filename(new[]{bad})==null,"unsafe or incomplete name "+bad);
        Menus();
        Console.WriteLine("PASS 84 visual layouts, group senders, media seams, page and portrait images, pointer and repaint guards, cuts, labels, OCR menus and save titles.");
    }
}
