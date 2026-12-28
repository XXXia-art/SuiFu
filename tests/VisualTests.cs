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
        var plan=new Walk(new Stitch(new Frame(w,h,pixels)),pixels,new ChatRange(image.Top-9,doc.Bottom+3));
        var all=plan.FindCards(scale);
        Must(all.Count==2&&all[0].Box.Y==9&&all[1].Box.Y==doc.Y-image.Y+9,"walk offsets");
        Must(VisualCards.Find(pixels,w,new ChatRange(0,h),double.NaN).Count==0,"invalid DPI");
        Array.Fill(pixels,0x159a5d);
        Must(Find(0,h).Count==0,"coloured wallpaper");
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
            foreach(bool dark in new[]{false,true})
                foreach(bool right in new[]{false,true})Cards(dpi,right,dark);
        var name=VisualCards.Filename(new[]{"验 收 要 求 . p d f","179.9K","微信电脑版"});
        Must(name=="验收要求.pdf","local OCR spacing");
        Must(VisualCards.MatchesLabel("验收 要求.PDF",name),"literal file spaces");
        Must(!VisualCards.MatchesLabel("验收要求 (1).pdf",name),"suffix mismatch");
        Must(!VisualCards.MatchesLabel("验收要求.pdf.exe",name),"executable");
        Must(VisualCards.Filename(new[]{"a.pdf","b.pdf"})==null,"conflicting names");
        foreach(string bad in new[]{@"C:\tmp\a.pdf","../a.pdf","名…称.pdf","a.exe","a.pdf.exe","文件",""})
            Must(VisualCards.Filename(new[]{bad})==null,"unsafe or incomplete name "+bad);
        Menus();
        Console.WriteLine("PASS 24 visual layouts, cuts, label checks, paired OCR menu hypotheses and save dialog titles.");
    }
}
