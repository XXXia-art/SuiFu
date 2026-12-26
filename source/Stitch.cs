using System;
using System.Collections.Generic;

namespace SuiFu {
    // Coordinates are physical pixels. A positive delta reveals the bottom.
    public sealed class Frame {
        public readonly int Width, Height;
        public readonly int[] Pixels;
        public readonly int Columns;
        public readonly byte[] Samples;
        public Frame(int w, int h, int[] pixels) {
            if (w < 64 || h < 64 || pixels.Length != checked(w * h)) throw new ArgumentException("无效的截图尺寸");
            Width = w; Height = h; Pixels = pixels;
            Columns = Math.Min(96, w / 2);
            Samples = new byte[Columns*h];
            int edge = Math.Max(2, w/55);
            for (int y=0; y<h; y++) {
                for (int j=0; j<Columns; j++) {
                    int pos = y*w + edge + (2*j+1)*(w-2*edge)/(2*Columns);
                    int a=pixels[pos], b=pixels[pos-1];
                    Samples[y*Columns+j]=(byte)((((a>>16)&255)+((b>>16)&255)+2*((a>>8)&255)+2*((b>>8)&255)+(a&255)+(b&255))>>3);
                }
            }
        }
    }
    public enum Quality { Same, Aligned, Uncertain, Limit }
    public struct Alignment {
        public Quality Status;
        public int Delta;
        public double Error;
        public bool Repeated;
        public Alignment(Quality status, int delta, double error) { Status=status; Delta=delta; Error=error; Repeated=false; }
    }
    public sealed class Stitch {
        public Frame Last {get; private set;}
        public int Width { get { return Last.Width; } }
        public int Height { get { return end-start; } }
        public int ViewTop { get { return offset-start; } }
        public int MinY { get { return start; } }
        public int Position { get { return offset; } }
        public int Count {get; private set;}
        public readonly int MaxHeight;
        private int start, end, offset, lastDelta;
        public int Repeated {get;private set;}
        // Never re-encode the accumulated long image on a scroll event.
        private readonly LinkedList<int[]> chunks=new LinkedList<int[]>();
        public Stitch(Frame first, int heightLimit=28000) {
            Last=first; Count=1; start=offset=0; end=first.Height;
            MaxHeight=Math.Min(heightLimit,40000000/first.Width);
            if (end>MaxHeight) throw new ArgumentException("选区过大");
            chunks.AddLast((int[])first.Pixels.Clone());
        }
        public static Alignment Match(Frame prev, Frame next, int previous=0) {
            if(prev.Width!=next.Width || prev.Height!=next.Height) return new Alignment(Quality.Uncertain,0,100);
            int w=prev.Columns,h=prev.Height;
            byte[] a=prev.Samples,b=next.Samples;
            // Ignore tiny variations such as the scrollbar cursor and avatar animation.
            int changed=0;long sum=0;
            for(int i=0;i<a.Length;i++) {
                int d=Math.Abs(a[i]-b[i]);sum+=Math.Min(d,64);
                if(d>19)changed++;
            }
            if(changed*500L<=a.Length && sum<.18*a.Length) return new Alignment(Quality.Same,0,(double)sum/a.Length);
            int bound=h-Math.Max(55,h/5);
            if(bound<2)return new Alignment(Quality.Uncertain,0,100);
            int[] rank=new int[bound*2+1];
            double best=double.MaxValue,second=double.MaxValue;int winner=0; var choices=new List<Alignment>();
            // Coarse to fine. Sum of truncated absolute differences, with
            // contrast-normalized errors to avoid treating blank strips as evidence.
            for(int d=-bound;d<=bound;d++) {
                int n=h-Math.Abs(d),stride=Math.Max(1,n/42),num=0,acc=0;
                int u=Math.Max(0,d)*w, v=Math.Max(0,-d)*w;
                for(int y=1;y<n;y+=stride) {
                    int i=u+y*w, j=v+y*w;
                    for(int x=(y%3);x<w;x+=3) {
                        acc+=Math.Min(48,Math.Abs(a[i+x]-b[j+x]));num++;
                    }
                }
                rank[bound+d]=acc*1000/Math.Max(1,num);
            }
            int limit=Math.Min(20,rank.Length);
            for(int t=0;t<limit;t++) {
                int k=0;
                for(int i=1;i<rank.Length;i++)if(rank[i]<rank[k])k=i;
                if(rank[k]>=48000 || rank[k]>5200)break;
                rank[k]=int.MaxValue;int d=k-bound;
                int n=h-Math.Abs(d),u=Math.Max(0,d)*w,v=Math.Max(0,-d)*w;
                long err=0,contrast=0;
                int edges=0,bad=0,informative=0;
                for(int y=1;y<n;y++) {
                    int i=u+y*w,j=v+y*w;int row=0;
                    for(int x=0;x<w;x++){
                        int e=Math.Abs(a[i+x]-b[j+x]);err+=Math.Min(60,e);
                        if(e>24)bad++;
                        int edge=Math.Max(Math.Abs(a[i+x]-a[i+x-w]),Math.Abs(b[j+x]-b[j+x-w]));
                        contrast+=Math.Min(edge,60);
                        if(edge>19){edges++;row++;}
                    }
                    if(row>=2)informative++;
                }
                int pixels=(n-1)*w;
                if(edges<28 || informative<6 || contrast<.22*pixels)continue;
                double abs=(double)err/pixels,rel=(double)err/Math.Max(1000.0,contrast);
                if(abs>3.5 || bad>pixels*.045 || rel>.72)continue;
                double score=abs+.35*rel;
                choices.Add(new Alignment(Quality.Aligned,d,score));
                if(score<best){second=best;best=score;winner=d;}
                else if(score<second)second=score;
            }
            if(best==double.MaxValue)return new Alignment(Quality.Uncertain,0,99);
            if(winner==0)return new Alignment(Quality.Same,0,best);
            if(second-best<.08+best*.2) {
                if(previous==0||Math.Abs(previous)>h*.4)return new Alignment(Quality.Uncertain,0,best);
                int found=0;Alignment likely=new Alignment(Quality.Uncertain,0,best);
                foreach(var c in choices) {
                    if(c.Error-best<.08+best*.2 && Math.Abs(c.Delta-previous)<Math.Max(7,.24*Math.Abs(previous))){
                        found++;likely=c;
                    }
                }
                if(found!=1)return new Alignment(Quality.Uncertain,0,best);
                likely.Repeated=true;return likely;
            }
            return new Alignment(Quality.Aligned,winner,best);
        }
        // Reuse a narrow strip inside the overlap instead of stitching against
        // the window's extreme edge, where outlines or shadows often appear.
        void RepairEdge(Frame frame, int from, int rows, bool first) {
            var node=first?chunks.First:chunks.Last;
            int remaining=rows*Width;
            while(node!=null&&remaining>0) {
                int count=Math.Min(remaining,node.Value.Length);
                int src=first?from*Width+(rows*Width-remaining):from*Width+remaining-count;
                Array.Copy(frame.Pixels,src,node.Value,first?0:node.Value.Length-count,count);
                remaining-=count;node=first?node.Next:node.Previous;
            }
        }
        public Alignment Push(Frame next) {
            Alignment a=Match(Last,next,lastDelta);
            if(a.Status!=Quality.Aligned)return a;
            int top=offset+a.Delta, bottom=top+next.Height;
            if(Math.Max(end,bottom)-Math.Min(top,start)>MaxHeight)return new Alignment(Quality.Limit,0,0);
            if(top<start) {
                var prefix=new int[Width*(start-top)];
                RepairEdge(next,start-top,Math.Min(12,(bottom-start)/3),true);
                Array.Copy(next.Pixels,0,prefix,0,prefix.Length);chunks.AddFirst(prefix);start=top;
            }
            if(bottom>end){
                var suffix=new int[Width*(bottom-end)];
                int rows=Math.Min(12,(end-top)/3);RepairEdge(next,end-top-rows,rows,false);
                Array.Copy(next.Pixels,(end-top)*Width,suffix,0,suffix.Length);chunks.AddLast(suffix);end=bottom;
            }
            offset=top;Last=next;Count++;lastDelta=a.Delta;if(a.Repeated)Repeated++;
            return a;
        }
        public int[] Finish() {
            var output=new int[checked(Width*Height)];int at=0;
            foreach(var s in chunks){Array.Copy(s,0,output,at,s.Length);at+=s.Length;}
            if(at!=output.Length)throw new InvalidOperationException("拼接行数异常");
            return output;
        }
    }
}
