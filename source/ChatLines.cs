using System;
using System.Drawing;

namespace SuiFu {
    // A line is a boundary BETWEEN pixels. [Top, Bottom) always runs from
    // older to newer, including when the user began at the bottom and went up.
    internal struct ChatRange {
        public readonly int Top,Bottom;
        public int Height{get{return Bottom-Top;}}
        public ChatRange(int top,int bottom) {
            if(top<0||bottom<=top)throw new ArgumentOutOfRangeException("top");
            Top=top;Bottom=bottom;
        }
        public Rectangle InImage(Rectangle box,int width) {
            var visible=Rectangle.Intersect(box,new Rectangle(0,Top,width,Height));
            if(visible.IsEmpty)return Rectangle.Empty;
            visible.Offset(0,-Top);
            return visible;
        }
        public int[] Crop(int[] full,int width) {
            if(width<=0||full==null||full.Length%width!=0||full.Length/width<Bottom)
                throw new ArgumentException("截图数据不完整。");
            if(Top==0&&full.Length==Height*width)return full;
            int[] data=new int[checked(Height*width)];
            Array.Copy(full,Top*width,data,0,data.Length);
            return data;
        }
    }

    // The stitcher stores positions relative to the first viewport and may
    // prepend pixels above it. Never pin the start to the same screen Y.
    internal sealed class ChatLines {
        public const int Minimum=18;
        public readonly Stitch Pages;
        readonly int anchor;
        public int StartInView {get{return anchor-Pages.Position;}}
        public int StartInImage {get{return anchor-Pages.MinY;}}
        public bool Connected {get;private set;}
        public ChatLines(Frame first,int at) {
            if(at<0||at>first.Height)throw new ArgumentOutOfRangeException("at");
            Pages=new Stitch(first);anchor=at;Connected=true;
        }
        public Alignment Move(Frame frame) {
            var a=Pages.Push(frame);
            Connected=a.Status==Quality.Aligned||a.Status==Quality.Same;
            return a;
        }
        public bool Select(int at,out ChatRange range) {
            range=default(ChatRange);
            if(at<0||at>Pages.Last.Height)return false;
            return SelectPosition(Pages.Position+at,out range);
        }
        // A release belongs to the exact frame displayed under the pointer.
        // Inertia can move that point off screen, or prepend more rows,
        // before WeChat settles for the attachment pass.
        public bool SelectPosition(int position,out ChatRange range) {
            range=default(ChatRange);
            if(!Connected||position<Pages.MinY||position>Pages.MinY+Pages.Height)return false;
            int a=StartInImage,b=position-Pages.MinY;
            if(Math.Abs(a-b)<Minimum)return false;
            range=new ChatRange(Math.Min(a,b),Math.Max(a,b));
            return true;
        }
    }
}
