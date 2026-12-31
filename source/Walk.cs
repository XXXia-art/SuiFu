using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
namespace SuiFu {
    // Coordinates here are relative to the frozen, completed PNG. The screenshot
    // never changes during attachment retrieval, even if the view overshoots it.
    internal sealed class Walk {
        readonly int[] pixels;
        // Download progress and the file icon can repaint. Keep small private
        // reference patches for replay, never write into the captured PNG.
        sealed class DownloadPatch {
            internal Rectangle box;
            internal int[] pixels;
        }
        readonly List<DownloadPatch> downloads=new List<DownloadPatch>();
        readonly int w,h,view;
        Frame previous;
        public int At{get;private set;}
        public int Bottom{get{return h-view;}}
        public int Width{get{return w;}}
        public int Height{get{return h;}}
        public bool TopSeen{get;private set;}
        public bool EndSeen{get;private set;}
        public int Direction{get;private set;}
        public bool Done{get{return TopSeen&&EndSeen;}}
        public int Pages{get;private set;}
        // Verify movement against the complete frozen viewport, but only
        // collect rows that are fully inside the two chosen boundaries.
        public readonly ChatRange Span;
        readonly bool[] readable;
        // The first or final viewport may show only an empty separator or
        // touch a boundary with zero rows. Another page can cover that strip.
        public void MarkReadable(){
            int low=Math.Max(0,At-Span.Top),high=Math.Min(Span.Height,At+view-Span.Top);
            for(int y=low;y<high;y++)readable[y]=true;
        }
        public bool AllReadable {get{return readable.All(x=>x);}}
        public List<VisualCards.Card> FindCards(double scale){
            return VisualCards.Find(pixels,w,Span,scale);
        }
        public Walk(Stitch frozen,int[] bitmap):this(frozen,bitmap,new ChatRange(0,frozen.Height)){}
        public Walk(Stitch frozen,int[] bitmap,ChatRange span){
            if(span.Height<=0||span.Bottom>frozen.Height)throw new ArgumentException("选段已失效");
            Span=span;readable=new bool[span.Height];
            w=frozen.Width;h=frozen.Height;view=frozen.Last.Height;
            if(bitmap.Length!=w*h)throw new ArgumentException("invalid source");
            pixels=bitmap;At=frozen.ViewTop;previous=frozen.Last;
            Direction=At*2+view<=Span.Top+Span.Bottom?-1:1;
        }
        int Expected(int x,int y){
            for(int i=downloads.Count-1;i>=0;i--){
                var patch=downloads[i];var b=patch.box;
                if(b.Contains(x,y))return patch.pixels[(y-b.Top)*b.Width+x-b.Left];
            }
            return pixels[y*w+x];
        }
        internal bool AfterDownload(Frame before,Frame now,Rectangle box){
            if(!Within(box)||box.Top<0||box.Bottom>view||before.Width!=w||before.Height!=view||
               now.Width!=w||now.Height!=view)return false;
            // Do not relax a full-width accessibility row. For a normal
            // file tile keep the upper left (including its title) identical.
            if(box.Width<box.Height*1.45||box.Width>box.Height*3.5)
                return Check(now)&&SamePixels(now,At,box);
            bool changed=false;
            int leftEnd=box.Left+box.Width*7/10,topEnd=box.Top+box.Height*53/100;
            for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++){
                int pos=y*w+x;
                if(((before.Pixels[pos]^now.Pixels[pos])&0xffffff)==0)continue;
                if(x<leftEnd&&y<topEnd)return false;
                changed=true;
            }
            if(!changed)return Check(now)&&SamePixels(now,At,box);
            if(!SamePixels(now,At,new Rectangle(0,0,w,view),box))return false;
            var patch=new int[box.Width*box.Height];
            for(int y=0;y<box.Height;y++)
                Array.Copy(now.Pixels,(box.Top+y)*w+box.Left,patch,y*box.Width,box.Width);
            box.Offset(0,At);
            downloads.RemoveAll(p=>p.box==box);
            downloads.Add(new DownloadPatch{box=box,pixels=patch});
            return true;
        }
        public bool SamePixels(Frame frame,int top,Rectangle area){
            return SamePixels(frame,top,area,Rectangle.Empty);
        }
        bool SamePixels(Frame frame,int top,Rectangle area,Rectangle except){
            if(frame.Width!=w||frame.Height!=view)return false;
            var box=Rectangle.Intersect(area,new Rectangle(0,Math.Max(0,-top),w,Math.Max(0,Math.Min(view,h-top)-Math.Max(0,-top))));
            if(box.Width<18||box.Height<18)return false;
            int n=0,bad=0;
            long error=0;
            for(int y=box.Top+3;y<box.Bottom-3;y+=Math.Max(1,box.Height/103))
            for(int x=box.Left+3;x<box.Right-3;x+=Math.Max(1,box.Width/113)){
                if(except.Contains(x,y))continue;
                int a=frame.Pixels[y*w+x],b=Expected(x,y+top);
                int d=Math.Max(Math.Abs((a&255)-(b&255)),Math.Max(Math.Abs(((a>>8)&255)-((b>>8)&255)),Math.Abs(((a>>16)&255)-((b>>16)&255))));
                n++;if(d>25)bad++;error+=Math.Min(64,d);
            }
            return n>=80&&bad*100<n*3&&error<n*3;
        }
        public bool Check(Frame frame){
            return SamePixels(frame,At,new Rectangle(0,0,w,view));
        }
        // This test only authorises an extra check. It must never grant
        // permission to act on a card without an exact RGB match.
        internal bool ChangedNearPointer(Frame frame,Rectangle box,Point cursor,int pad){
            if(!Within(box)||box.Top<0||box.Bottom>view||frame.Width!=w||frame.Height!=view||
               pad<1||pad>256||box.Contains(cursor)||!Rectangle.Inflate(box,pad,pad).Contains(cursor))return false;
            bool changed=false;
            for(int y=box.Top;y<box.Bottom;y++)
                for(int x=box.Left;x<box.Right;x++){
                    int a=frame.Pixels[y*w+x],b=Expected(x,y+At);
                    if(Math.Abs((a&255)-(b&255))<=25&&Math.Abs((a>>8&255)-(b>>8&255))<=25&&
                       Math.Abs((a>>16&255)-(b>>16&255))<=25)continue;
                    if(Math.Abs(x-cursor.X)>pad||Math.Abs(y-cursor.Y)>pad)return false;
                    changed=true;
                }
            return changed;
        }
        internal int[] Patch(Rectangle box){
            if(!Within(box)||box.Top<0||box.Bottom>view)throw new InvalidOperationException("卡片超出选区。");
            var patch=new int[box.Width*box.Height];
            for(int y=0;y<box.Height;y++)
                Array.Copy(pixels,(At+box.Top+y)*w+box.Left,patch,y*box.Width,box.Width);
            return patch;
        }
        internal bool PatchMatches(Rectangle box,int[] patch){
            if(!Within(box)||box.Top<0||box.Bottom>view||patch==null||patch.Length!=box.Width*box.Height)return false;
            for(int y=0;y<box.Height;y++){
                for(int x=0;x<box.Width;x++)
                    if(((patch[y*box.Width+x]^Expected(box.Left+x,At+box.Top+y))&0xffffff)!=0)return false;
            }
            return true;
        }
        public void Visit(){
            TopSeen|=At<=Span.Top;EndSeen|=At+view>=Span.Bottom;Pages++;
            if(TopSeen)Direction=1;
            if(EndSeen)Direction=-1;
        }
        // Match the full visible part of the frozen shot, not just the strip
        // common to the last two frames. Reject ambiguity even if the direction
        // looks plausible. This matters for many nearly identical chat bubbles.
        double Distance(Frame f,int top,int stride) {
            int low=Math.Max(0,-top)+4, high=Math.Min(view,h-top)-4;
            if(high-low<view*.35)return double.MaxValue;
            long loss=0;int n=0;
            int step=Math.Max(2,w/stride);
            for(int y=low;y<high;y+=Math.Max(1,(high-low)/stride)){
                for(int x=4+(y%step);x<w-4;x+=step) {
                    int a=f.Pixels[y*w+x],b=Expected(x,y+top);
                    loss+=Math.Min(80,Math.Abs((a&255)-(b&255))+Math.Abs(((a>>8)&255)-((b>>8)&255)));
                    n++;
                }
            }
            return loss/(double)Math.Max(1,n);
        }
        public bool Within(Rectangle b){return b.Left>=0&&b.Right<=w&&b.Top+At>=Span.Top&&b.Bottom+At<=Span.Bottom&&b.Width>=20&&b.Height>=18;}
        public bool Move(Frame next){
            if(Done||next.Width!=w||next.Height!=view||Check(next))return false;
            var align=Stitch.Match(previous,next);
            int top;
            if(align.Status==Quality.Aligned&&!align.Repeated&&Distance(next,At+align.Delta,171)<.004){
                if(Math.Sign(align.Delta)!=Direction||Math.Abs(align.Delta)>view*.66)return false;
                top=At+align.Delta;
            }else{
                var options=new List<KeyValuePair<int,double>>();
                for(int d=-(int)(view*.66);d<=view*.66;d++){
                    int t=At+d;
                    if(t>Bottom+view*.62||t< -view*.62)continue;
                    double rough=Distance(next,t,48);
                    if(rough<6)options.Add(new KeyValuePair<int,double>(t,rough));
                }
                var pick=options.OrderBy(x=>x.Value).Take(18)
                    .Select(o=>new KeyValuePair<int,double>(o.Key,Distance(next,o.Key,219)))
                    .OrderBy(x=>x.Value).ToArray();
                if(pick.Length==0||pick[0].Value>2.8||pick.Length>1&&pick[1].Value-pick[0].Value<.035)return false;
                top=pick[0].Key;
                if(Math.Sign(top-At)!=Direction)return false;
            }
            if(top>Bottom+view*.62||top< -view*.62||!SamePixels(next,top,new Rectangle(0,0,w,view)))return false;
            previous=next;At=top;return true;
        }
    }
    internal sealed class AttachmentRow {
        public const string Compared="复制与另存为一致";
        public string name;
        public bool image,video,voice;
        public Rectangle bounds;
        public string issue;
        public Asset asset;
        public string method;
        public bool IsMatch(Rectangle b,bool img,string file){
            if(img!=image||!string.Equals(file,name,StringComparison.OrdinalIgnoreCase))return false;
            var common=Rectangle.Intersect(bounds,b);
            return Math.Abs(bounds.Top-b.Top)<=10&&common.Width>Math.Min(bounds.Width,b.Width)*.6&&common.Height>Math.Min(bounds.Height,b.Height)*.66;
        }
    }
    internal sealed class Ledger {
        public readonly List<AttachmentRow> Rows=new List<AttachmentRow>();
        public bool Overflow,SplitCard;
        // A clipped row may reappear in full on the next view. Do not invoke a
        // menu on the strip, or pull a file whose card extends outside the shot.
        readonly List<Rectangle> strips=new List<Rectangle>();
        public void Partial(Rectangle visible) {
            if(visible.Width<18||visible.Height<8)return;
            if(strips.Count>=750){Overflow=true;return;}
            strips.Add(visible);
        }
        public int Unresolved {
            get{return (SplitCard?1:0)+strips.Count(b=>!Rows.Any(r=>{
                var covered=r.bounds;
                covered.Inflate(6,6);
                return covered.Contains(b);
            }));}
        }
        public AttachmentRow Add(Rectangle b,bool image,string name,bool byPath=false){
            var existing=Rows.FirstOrDefault(r=>r.IsMatch(b,image,name));
            if(existing!=null)return existing;
            if(Rows.Count>=90){Overflow=true;return null;}
            var row=new AttachmentRow{bounds=b,name=name,image=image,issue="未取到原件",method=""};
            if(!byPath&&!image&&(name==null||!Formats.Accepts(name)))row.issue=name==null?"文件名不完整":"暂不支持此格式";
            Rows.Add(row);return row;
        }
        public bool Reliable{
            get{return !Overflow&&Unresolved==0&&Rows.Count>0&&Rows.All(a=>a.asset!=null&&a.issue==null&&!String.IsNullOrEmpty(a.method));}
        }
    }
}
