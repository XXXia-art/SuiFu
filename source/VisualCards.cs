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
            var matches=lines.Select(Label).Where(s=>s.Length>2&&s.Length<=140&&
                                 !s.Contains("...")&&Formats.Accepts(s))
                             .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return matches.Length==1?matches[0]:null;
        }
        // Windows OCR inserts spaces even between individual Chinese characters.
        // Only compare the visible label. Keep the spelling of the name actually
        // returned by WeChat, and compare the two real PDF names exactly.
        internal static bool MatchesLabel(string name,string label) {
            return Formats.Accepts(name)&&!string.IsNullOrEmpty(label)&&
                   string.Equals(Label(name),label,StringComparison.OrdinalIgnoreCase);
        }
        static int Distance(int a,int b) {
            return Math.Max(Math.Abs((a&255)-(b&255)),Math.Max(Math.Abs((a>>8&255)-(b>>8&255)),Math.Abs((a>>16&255)-(b>>16&255))));
        }
        static int Saturation(int c) {
            int b=c&255,g=c>>8&255,r=c>>16&255;
            return Math.Max(b,Math.Max(g,r))-Math.Min(b,Math.Min(g,r));
        }
        static int Median(List<int> samples) {samples.Sort();return samples[samples.Count/2];}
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
            if(inset*2>=width)return answer;
            foreach(bool right in new[]{false,true}){
                var starts=new List<int>();var ends=new List<int>();
                int first=-1,last=-1;
                for(int y=span.Top;y<=span.Bottom;y++){
                    int left=-1,end=-1;
                    if(y<span.Bottom){
                        int x=right?width-1-inset:inset,offset=y*width;
                        if(Distance(pixels[offset+x],bg)>5){
                            left=x;end=x+1;
                            while(left>0&&Distance(pixels[offset+left-1],bg)>5)left--;
                            while(end<width&&Distance(pixels[offset+end],bg)>5)end++;
                        }
                    }
                    int margin=right?width-end:left;
                    if(end-left>=minimum&&margin>=48*scale&&margin<=82*scale){
                        if(first<0)first=y;
                        last=y;starts.Add(left);ends.Add(end);
                        continue;
                    }
                    if(first<0||y<span.Bottom&&y-last<=Math.Ceiling(3*scale))continue;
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
                        if(Measure(pixels,width,rect,right,scale,bg,touches,out file)||strip){
                            rect.Offset(0,-span.Top);
                            answer.Add(new Card{Box=rect,File=file,Split=touches});
                            if(answer.Count>90)return answer;
                        }
                    }
                    starts.Clear();ends.Clear();first=last=-1;
                }
            }
            return answer.OrderBy(c=>c.Box.Top).ThenBy(c=>c.Box.Left).ToList();
        }
        static bool Measure(int[] pixels,int width,Rectangle r,bool right,double scale,int bg,bool clipped,out bool file) {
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
            if(!clipped&&(ink*2<checks||gap*2<checks))return false;
            // Reject text bubbles, including a file name typed in ordinary
            // prose. A document tile has a distinct icon at its right edge.
            int total=0,flat=0,color=0,icon=0,green=0;
            int skin=pixels[(r.Top+r.Height/2)*width+r.Left+Math.Max(3,(int)(scale*4))];
            int step=Math.Max(1,(int)(scale*2));
            for(int y=r.Top+3;y<r.Bottom-3;y+=step)
                for(int x=r.Left+3;x<r.Right-3;x+=step){
                    int c=pixels[y*width+x];total++;
                    if(Distance(c,skin)<8)flat++;
                    int g=c>>8&255;
                    if(g>130&&g-(c>>16&255)>44&&g-(c&255)>24)green++;
                    if(Saturation(c)>57){
                        color++;
                        if(x>r.Left+r.Width*7/10&&y<r.Top+r.Height*4/5)icon++;
                    }
                }
            if(total<50||green*10>total*6)return false;
            file=r.Width>=148*scale&&r.Width<=390*scale&&r.Height<=150*scale&&
                 r.Width>r.Height*1.55&&flat*10>=total*5&&Saturation(skin)<28&&icon*100>total*2;
            if(file)return true;
            if(r.Height<52*scale||r.Width<52*scale)return false;
            return flat*100<total*70||color*100>total*5&&flat*100<total*89;
        }
    }
}
