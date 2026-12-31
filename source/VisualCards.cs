using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;

namespace SuiFu {
    // A visual candidate is a location to verify, never a file or an instruction.
    // Use the frozen selection to keep a stable identity across replayed pages.
    internal static class VisualCards {
        internal sealed class Card {
            public Rectangle Box;
            public bool File,Split;
            public AttachmentRow Row {get;set;}
        }
        internal static string Label(string value) {
            return string.Concat((value??"").Normalize(NormalizationForm.FormKC)
                .Where(c=>!char.IsWhiteSpace(c)));
        }
        internal static string Filename(IEnumerable<string> lines) {
            // A wrapped title can end in a perfectly plausible filename of
            // its own ("01.stl"). Never try just the suffix of the label.
            string name="",complete=null;
            foreach(string line in lines.Select(Label).Where(s=>s.Length!=0)){
                if(Formats.SizeLine(line))break;
                if(complete!=null){
                    if(Formats.Accepts(line))return null;
                    continue;
                }
                name+=line;
                if(name.Length>155||name.Contains("..."))return null;
                if(Formats.Accepts(name))complete=name;
            }
            return complete;
        }
        internal static string AgreedName(IEnumerable<string> readings){
            var names=readings.Where(s=>s!=null).GroupBy(s=>s,StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g=>g.Count()).ToArray();
            if(names.Length==0||names.Length>1&&names[0].Count()*2<=names.Sum(g=>g.Count()))return null;
            return names[0].Key;
        }
        // Windows OCR inserts spaces even between individual Chinese characters.
        // Only compare the visible label. Keep the spelling of the name actually
        // returned by WeChat. OCR also drops low baseline underscores. Permit
        // only those omissions, never a missing digit, a suffix or a revision.
        internal static bool MatchesLabel(string name,string label) {
            if(!Formats.Accepts(name)||String.IsNullOrEmpty(label)||label.Contains("..."))return false;
            var actual=Label(name);
            int i=0;
            foreach(char c in actual){
                if(i<label.Length&&char.ToUpperInvariant(c)==char.ToUpperInvariant(label[i]))i++;
                else if(c!='_')return false;
            }
            return i==label.Length;
        }
        static int Distance(int a,int b) {
            return Math.Max(Math.Abs((a&255)-(b&255)),Math.Max(Math.Abs((a>>8&255)-(b>>8&255)),Math.Abs((a>>16&255)-(b>>16&255))));
        }
        static int Saturation(int c) {
            int b=c&255,g=c>>8&255,r=c>>16&255;
            return Math.Max(b,Math.Max(g,r))-Math.Min(b,Math.Min(g,r));
        }
        static int Median(List<int> samples) {samples.Sort();return samples[samples.Count/2];}
        // A dark screenshot can contain pixels identical to the chat background.
        // Bridge only short holes inside the row, never the gap to an avatar.
        static int Edge(int[] px,int offset,int w,int anchor,int step,int bg,int bridge,int glyphGap=0){
            int last=anchor;
            for(int x=anchor+step;x>=0&&x<w;x+=step){
                if(Distance(px[offset+x],bg)>5)last=x;
                else if(Math.Abs(x-last)>bridge&&
                        (glyphGap==0||anchor-x>glyphGap*5||Math.Abs(x-last)>glyphGap))break;
            }
            return last;
        }
        static int? Background(int[] px,int w,ChatRange span) {
            var common=new Dictionary<int,int>();int count=0;
            for(int y=span.Top;y<span.Bottom;y+=Math.Max(1,span.Height/180))
                for(int x=3;x<w-3;x+=Math.Max(1,w/72)){
                    int c=px[y*w+x]&0xffffff;count++;
                    if(Saturation(c)>20)continue;
                    int n;common.TryGetValue(c,out n);common[c]=n+1;
                }
            if(common.Count==0)return null;
            var best=common.OrderByDescending(p=>p.Value).First();
            return best.Value*4<count?(int?)null:best.Key;
        }
        // A colour matching the chat can interrupt a horizontal scan well
        // inside a photo. Only bridge a longer interruption while BOTH outer
        // edges remain visible on every row. A blank separator breaks it.
        static bool SameSides(int[] px,int offset,int w,int left,int end,int pad,int bg){
            return left>=pad&&end+pad<=w&&
                Distance(px[offset+left-pad],bg)<=5&&Distance(px[offset+end+pad-1],bg)<=5&&
                Distance(px[offset+left+pad],bg)>5&&Distance(px[offset+end-pad-1],bg)>5;
        }
        // The straight outside edge of a media bubble is separated from the
        // adjacent square avatar. Neither the avatar itself nor the scrollbar
        // can be a hit. The two sides are evaluated independently.
        internal static List<Card> Find(int[] pixels,int width,ChatRange span,double scale) {
            var answer=new List<Card>();
            if(!(scale>=.7&&scale<=4)||width<180||pixels==null||span.Height<=0||pixels.Length/width<span.Bottom)return answer;
            var background=Background(pixels,width,span);
            if(!background.HasValue)return answer;
            int bg=background.Value;
            int inset=(int)Math.Round(83*scale),minimum=(int)Math.Round(46*scale);
            int bridge=Math.Max(1,(int)Math.Round(3*scale));
            int gapLimit=(int)Math.Ceiling(3*scale),seamLimit=(int)Math.Ceiling(8*scale);
            int pad=(int)Math.Ceiling(2*scale);
            // A pale question mark can match the light chat background.
            // Cross that small gap only inside the right-hand glyph column,
            // never towards an avatar or outside the message.
            int glyphGap=(int)Math.Round(9*scale);
            if(inset*2>=width)return answer;
            foreach(bool right in new[]{false,true}){
                var starts=new List<int>();var ends=new List<int>();
                int first=-1,last=-1;
                bool sides=false;
                for(int y=span.Top;y<=span.Bottom;y++){
                    int left=-1,end=-1;
                    if(y<span.Bottom){
                        int x=right?width-1-inset:inset,offset=y*width;
                        // Search towards the middle for a nearby ink sample,
                        // then measure the two edges from that same sample.
                        int dir=right?-1:1;
                        for(int i=0;i<=bridge;i++,x+=dir){
                            if(Distance(pixels[offset+x],bg)<=5)continue;
                            left=Edge(pixels,offset,width,x,-1,bg,bridge,right?glyphGap:0);
                            end=Edge(pixels,offset,width,x,1,bg,bridge)+1;
                            break;
                        }
                    }
                    int margin=right?width-end:left;
                    if(end-left>=minimum&&margin>=48*scale&&margin<=82*scale){
                        if(first<0)first=y;
                        last=y;starts.Add(left);ends.Add(end);sides=true;
                        continue;
                    }
                    if(first<0)continue;
                    if(y<span.Bottom&&y-last<=seamLimit){
                        sides=sides&&SameSides(pixels,y*width,width,starts[starts.Count-1],ends[ends.Count-1],pad,bg);
                        if(y-last<=gapLimit||sides)continue;
                    }
                    int a=Median(starts),b=Median(ends);
                    int h=last-first+1;
                    bool touches=first<=span.Top+1||last+2>=span.Bottom;
                    if((touches||h>=Math.Max(12,34*scale))&&starts.Count*10>=h*7&&b-a>=minimum&&
                        a>8*scale&&b<width-8*scale){
                        var rect=Rectangle.FromLTRB(a,first,b,last+1);
                        bool file;
                        // A narrow cut through a picture or file can contain
                        // only a few rows of pixels and no avatar or icon. Mark
                        // it unresolved. No text read or click is allowed here.
                        bool strip=touches&&h<52*scale&&rect.Width>=104*scale&&rect.Width<=390*scale;
                        if(Measure(pixels,width,rect,right,scale,bg,span.Top,touches,out file)||strip){
                            rect.Offset(0,-span.Top);
                            answer.Add(new Card{Box=rect,File=file,Split=touches});
                            if(answer.Count>90)return answer;
                        }
                    }
                    starts.Clear();ends.Clear();first=last=-1;
                }
            }
            // A rounded bubble just above the selection can leave a single
            // pixel row above a full empty separator. It cannot be targeted.
            // Only discard that top remnant when a complete card follows.
            if(answer.Any(c=>!c.Split)&&answer.Any(c=>c.Split&&c.Box.Y==0&&c.Box.Height==1)){
                int gap=(int)Math.Ceiling(9*scale);
                bool separated=span.Height>gap;
                for(int y=span.Top+1;separated&&y<=span.Top+gap;y++)
                    for(int x=pad;x<width-pad;x++)
                        if(Distance(pixels[y*width+x],bg)>5){separated=false;break;}
                if(separated)answer.RemoveAll(c=>c.Split&&c.Box.Y==0&&c.Box.Height==1);
            }
            return answer.OrderBy(c=>c.Box.Top).ThenBy(c=>c.Box.Left).ToList();
        }
        // The generic folded-file glyph is slate grey in both themes. Look
        // for its solid rectangular body and the blank gutters on both sides.
        // Text rows and grey photos must not become files just by losing colour.
        static bool DocumentIcon(int[] px,int width,Rectangle r,double scale,int skin){
            int cx=r.Right-(int)Math.Round(31*scale);
            int middle=r.Top+(int)Math.Round(r.Height*.4);
            int x0=cx-(int)Math.Round(10*scale);
            if(x0<r.Left||middle>=r.Bottom)return false;
            int fill=px[middle*width+x0];
            if(Distance(fill,skin)<20)return false;
            int solid=0,clear=0;
            for(int row=-14;row<=14;row+=4){
                int y=middle+(int)Math.Round(row*scale);
                if(y<r.Top||y>=r.Bottom)return false;
                for(int col=-12;col<=12;col+=4){
                    int x=cx+(int)Math.Round(col*scale);
                    if(Distance(px[y*width+x],fill)<15)solid++;
                }
                int outside=(int)Math.Round(20*scale);
                if(Distance(px[y*width+cx-outside],skin)<12)clear++;
                if(Distance(px[y*width+cx+outside],skin)<12)clear++;
            }
            return solid>=40&&clear>=13;
        }
        // In a group, an incoming avatar starts beside the sender line,
        // about 22 logical pixels above the media. Check the avatar's width
        // and gutter both above and alongside the card, inside the selection.
        // A label alone, or an avatar from a previous row, is insufficient.
        static bool GroupAvatar(int[] px,int width,Rectangle r,double scale,int bg,int top){
            int outer=r.Left-(int)Math.Round(42*scale),middle=r.Left-(int)Math.Round(32*scale);
            int inner=r.Left-(int)Math.Round(22*scale),gap=r.Left-(int)Math.Round(10*scale);
            if(outer<0)return false;
            int above=0,beside=0;
            for(int dy=-18;dy<=10;dy+=4){
                int y=r.Top+(int)Math.Round(dy*scale);
                if(y<top||y>=r.Bottom)continue;
                int offset=y*width;
                if(Distance(px[offset+gap],bg)>5)continue;
                int ink=(Distance(px[offset+outer],bg)>6?1:0)+(Distance(px[offset+middle],bg)>6?1:0)+
                        (Distance(px[offset+inner],bg)>6?1:0);
                if(ink<2)continue;
                if(y<r.Top)above++;else beside++;
            }
            return above>=2&&beside>=2&&above+beside>=5;
        }
        static bool Measure(int[] pixels,int width,Rectangle r,bool right,double scale,int bg,int top,bool clipped,out bool file) {
            file=false;
            // A neighbouring avatar must begin with this message. On a split
            // edge we can only report an incomplete selection, never click.
            int near=right?r.Right:r.Left,ink=0,gap=0,checks=0;
            for(int i=3;i<=28;i+=3){
                int y=r.Top+(int)(scale*i);
                if(y>=r.Bottom)break;
                int d=right?1:-1;
                int a=near+d*(int)(scale*32),s=near+d*(int)(scale*10);
                if(a<0||a>=width)return false;
                checks++;
                if(Distance(pixels[y*width+a],bg)>6)ink++;
                if(Distance(pixels[y*width+s],bg)<=5)gap++;
            }
            if(!clipped&&(ink*2<checks||gap*2<checks)&&
               (right||!GroupAvatar(pixels,width,r,scale,bg,top)))return false;
            // Reject text bubbles, including a file name typed in ordinary
            // prose. A document tile has a distinct icon at its right edge.
            int total=0,flat=0,color=0,icon=0,green=0,paper=0,inkOnPaper=0;
            int skin=pixels[(r.Top+r.Height/2)*width+r.Left+Math.Max(3,(int)(scale*4))];
            int step=Math.Max(1,(int)(scale*2));
            for(int y=r.Top+3;y<r.Bottom-3;y+=step)
                for(int x=r.Left+3;x<r.Right-3;x+=step){
                    int c=pixels[y*width+x];total++;
                    if(Distance(c,skin)<8)flat++;
                    int g=c>>8&255;
                    if(g>=230&&(c&255)>=230&&(c>>16&255)>=230)paper++;
                    if(g<164&&(c&255)<164&&(c>>16&255)<164)inkOnPaper++;
                    if(g>130&&g-(c>>16&255)>44&&g-(c&255)>24)green++;
                    if(Saturation(c)>57){
                        color++;
                        if(x>r.Left+r.Width*7/10&&y<r.Top+r.Height*4/5)icon++;
                    }
                }
            if(total<50||green*10>total*6)return false;
            file=r.Width>=148*scale&&r.Width<=390*scale&&r.Height<=150*scale&&
                 r.Width>r.Height*1.55&&flat*10>=total*5&&Saturation(skin)<28&&
                 (icon*100>total*2||DocumentIcon(pixels,width,r,scale,skin));
            if(file)return true;
            if(r.Height<52*scale||r.Width<52*scale)return false;
            // White page previews have almost no saturation. Require the
            // dimensions of a WeChat photo, visible ink and a straight edge:
            // an incoming text bubble has a tail next to the avatar.
            bool page=paper*10>=total*7&&inkOnPaper*200>=total&&
                r.Width<=250*scale&&r.Height<=250*scale&&
                (Math.Abs(r.Height-160*scale)<=2*scale||Math.Abs(r.Width-160*scale)<=2*scale||
                 Math.Abs(Math.Max(r.Width,r.Height)-246*scale)<=2*scale);
            if(page){
                int probe=near+(right?1:-1)*Math.Max(2,(int)Math.Round(2*scale));
                for(int y=r.Top;y<Math.Min(r.Bottom,r.Top+40*scale);y++)
                    if(Distance(pixels[y*width+probe],bg)>5)return false;
                return true;
            }
            return flat*100<total*70||color*100>total*5&&flat*100<total*89;
        }
    }
}
