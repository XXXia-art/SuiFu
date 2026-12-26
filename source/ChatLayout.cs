using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace SuiFu {
    // Fallback for WeChat builds with a virtual/empty accessibility tree.
    // Work only on the current WeChat client area. Never look for text,
    // avatars or filenames. A bubble or the window size alone is not a pane.
    internal static class ChatLayout {
        struct Rule {
            public int Left,Right,Top,Bottom;
            public bool Thin;
        }
        static bool Neutral(int c){
            int b=c&255,g=(c>>8)&255,r=(c>>16)&255;
            return Math.Abs(r-g)<=15&&Math.Abs(g-b)<=15&&Math.Abs(r-b)<=18;
        }
        static int Gap(int a,int b){
            return Math.Max(Math.Abs((a&255)-(b&255)),
                   Math.Max(Math.Abs(((a>>8)&255)-((b>>8)&255)),Math.Abs(((a>>16)&255)-((b>>16)&255))));
        }
        // A separator can be a single low-contrast grey line, or a step
        // between the title area and the chat background. Require support
        // across most of the panel, even next to a partially visible photo.
        static List<Rule> Horizontal(Frame f,int start,int end,int minWidth){
            var lines=new List<Rule>();
            var p=f.Pixels;int w=f.Width;
            for(int y=Math.Max(5,start);y<Math.Min(f.Height-5,end);y++){
                int row=y*w,x=0;
                while(x<w){
                    int left=x,c=p[row+x++]&0xffffff;
                    if(!Neutral(c))continue;
                    while(x<w&&(p[row+x]&0xffffff)==c)x++;
                    if(x-left<minWidth||x<w-Math.Max(100,w/12))continue;
                    int above=0,below=0,step=0,total=0;
                    for(int i=left+4;i<x-4;i+=5){
                        int a=p[row+i-w],b=p[row+i+4*w];
                        if(Gap(c,a)>=3){
                            above++;
                            if(Gap(c,b)>=3)below++;
                            else if(Gap(a,p[row+i-4*w])<3)step++;
                        }
                        total++;
                    }
                    if(above*10<total*7||Math.Max(below,step)*10<total*6)continue;
                    bool thin=below>=step;
                    if(!thin){
                        // The trailing edge of a 1-3 px rule is not a
                        // second boundary.
                        if(lines.Any(t=>t.Thin&&y-t.Top<=4&&Math.Abs(t.Left-left)<72))continue;
                    }
                    int bottom=y+1;
                    if(thin){
                        for(;bottom<y+4;bottom++){
                            int same=0;
                            for(int i=left+4;i<x-4;i+=5)if(Gap(c,p[bottom*w+i])<=2)same++;
                            if(same*10<total*7)break;
                        }
                    }
                    if(lines.Count>=72)return new List<Rule>();
                    lines.Add(new Rule{Left=left,Right=x,Top=y,Bottom=bottom,Thin=thin});
                }
            }
            return lines;
        }
        // The vertical split may be just a different shade on each side.
        // It must persist through the chat, well beyond any one bubble.
        static int Divider(Frame f,int near,int top,int bottom,int tolerance){
            var p=f.Pixels;int w=f.Width;
            int left=Math.Max(4,near-tolerance),right=Math.Min(w-5,near+5);
            for(int x=right;x>=left;x--){
                int flat=0,total=0;
                int color=p[(top+7)*w+x];
                if(!Neutral(color))continue;
                for(int y=top+7;y<bottom-5;y+=5){
                    int i=y*w+x;total++;
                    if(Gap(color,p[i])<=2&&Gap(p[i],p[i-1])>=3&&
                       (Gap(color,p[i+4])<3||Gap(p[i],p[i-4])>=3))flat++;
                }
                if(total>0&&flat*100>=total*72)return x;
            }
            return -1;
        }
        static bool Compatible(Rule a,Rule b,int tolerance){
            return Math.Abs(a.Left-b.Left)<=tolerance&&Math.Abs(a.Right-b.Right)<=tolerance;
        }
        public static Rectangle Find(Frame f,Point pointer){
            string why;return Find(f,pointer,out why);
        }
        public static Rectangle Find(Frame f,Point pointer,out string why){
            why="请把鼠标放在右侧的消息之间";
            if(f==null||f.Width<240||f.Height<220||
                !new Rectangle(0,0,f.Width,f.Height).Contains(pointer))return Rectangle.Empty;
            int w=f.Width,h=f.Height;
            int minWidth=Math.Max(196,w/5);
            var headers=Horizontal(f,24,Math.Min(266,h*2/5),minWidth);
            // The rounded text editor in WeChat 4 has both a top and a
            // bottom edge. The bottom edge has no room for a toolbar below
            // it, and must never end up in the captured viewport.
            var footers=Horizontal(f,Math.Max(174,h/3),h-40,minWidth);
            if(headers.Count==0){why="找不到聊天标题下沿，请收起详情栏再试";return Rectangle.Empty;}
            if(footers.Count==0){why="找不到输入框上沿，请退出多选再试";return Rectangle.Empty;}
            bool between=false,inside=false;
            var results=new List<Rectangle>();
            foreach(var a in headers){
                // The input border can be rounded and inset on both sides.
                // Never extrapolate the left edge from a guessed sidebar width.
                if(a.Right<w-Math.Max(26,w/60))continue;
                foreach(var b in footers){
                    if(!a.Thin&&!b.Thin||b.Top-a.Bottom<150||b.Top<=pointer.Y||a.Bottom>pointer.Y)continue;
                    if(h-b.Top<Math.Max(40,Math.Min(82,a.Top*2/3)))continue;
                    between=true;
                    if(pointer.X>=b.Left-25&&pointer.X<b.Right+25)inside=true;
                    int tolerance=Math.Min(100,Math.Max(45,Math.Min(w,h)/10));
                    if(Math.Abs(b.Right-a.Right)>tolerance||b.Left+12<a.Left)continue;
                    int left=a.Left;
                    int split=Divider(f,b.Left,a.Bottom,b.Top,tolerance);
                    if(!Compatible(a,b,tolerance)){
                        // A full-window title bar may cross the conversations
                        // column. An independently observed divider is required.
                        if(split<0||split<a.Left-3||b.Left-split>tolerance)continue;
                        left=split;
                    }else if(split>=left-3&&split<=b.Left+3)left=Math.Max(left,split);
                    if(left>12&&split<0&&Math.Abs((b.Left-left)-(a.Right-b.Right))>28)continue;
                    if(left<=12){
                        if(b.Left>tolerance)continue;
                        // If both rules cross the entire app, an intervening
                        // full-height sidebar makes that window-wide hit unsafe.
                        if(w>=520&&Divider(f,w*2/3,a.Bottom,b.Top,w*2/3-64)>=0)continue;
                    }
                    // Leave the vertical separator and scrollbar out. Both
                    // horizontal coordinates are in physical client pixels.
                    var pane=Rectangle.FromLTRB(left+3,a.Bottom,a.Right-4,b.Top);
                    if(pane.Width<180||pane.Height<150||!pane.Contains(pointer))continue;
                    if(!results.Any(t=>Math.Abs(t.Left-pane.Left)<=5&&Math.Abs(t.Top-pane.Top)<=5&&
                        Math.Abs(t.Right-pane.Right)<=5&&Math.Abs(t.Bottom-pane.Bottom)<=5))results.Add(pane);
                }
            }
            if(results.Count==1){why=null;return results[0];}
            if(results.Count>1)why="检测到多处分隔线，请收起附加面板再试";
            else if(between&&inside)why="消息边界不完整，请最大化微信再试";
            return Rectangle.Empty;
        }
    }
}
