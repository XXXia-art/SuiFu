using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SuiFu {
    // A transient, click-through receipt. Neither this nor the guide takes
    // focus. The marker for ongoing work must remain OUTSIDE captured pixels.
    internal sealed class Feedback:Form {
        [StructLayout(LayoutKind.Sequential,Pack=1)]
        struct Blend {public byte operation,flags,alpha,format;}
        [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr window,IntPtr screen,ref Point dest,
            ref Size size,IntPtr source,ref Point origin,uint key,ref Blend alpha,int flags);
        [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
        readonly Timer animation=new Timer{Interval=16};
        readonly Stopwatch clock=new Stopwatch();
        readonly bool motion=SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast;
        readonly string message;
        readonly bool warning,busy;
        readonly int duration;
        readonly float d;
        readonly Point location;
        readonly Font face;
        public Feedback(Rectangle pane,Point pointer,string text,bool alert,bool loading,int ms){
            message=text;warning=alert;busy=loading;duration=ms;
            FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;
            d=1;try{d=Math.Max(1,Math.Min(3,GetDpiForWindow(Win.GetForegroundWindow())/96f));}catch{}
            face=new Font("Microsoft YaHei UI",14*d,FontStyle.Regular,GraphicsUnit.Pixel);
            var screen=Screen.FromPoint(pointer).WorkingArea;
            var measure=TextRenderer.MeasureText(message,face);
            int w=Math.Min(screen.Width-16,measure.Width+(int)(84*d)),h=(int)(60*d);
            int x=Math.Max(screen.Left+6,Math.Min(screen.Right-w-6,pointer.X-w/2));
            int y=pointer.Y+(int)(12*d);
            if(y+h>screen.Bottom)y=pointer.Y-h-(int)(12*d);
            if(loading){
                x=Math.Max(screen.Left,Math.Min(screen.Right-w,pane.Right-w));
                y=pane.Top-h-2;
                if(y<screen.Top)y=pane.Bottom+2;
            }
            y=Math.Max(screen.Top,Math.Min(screen.Bottom-h,y));
            location=new Point(x,y);Bounds=new Rectangle(location,new Size(w,h));
            if(loading&&Bounds.IntersectsWith(pane))return;
            animation.Tick+=(s,e)=>Frame();
            clock.Start();
            if(busy){
                // The common, fast case doesn't flash a progress message.
                animation.Interval=310;animation.Start();
            }else Frame();
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{
            var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80000|0x80|0x20;return cp;
        }}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            base.WndProc(ref m);
        }
        static float Ease(float t){
            t=Math.Max(0,Math.Min(1,t));return 1-(1-t)*(1-t)*(1-t);
        }
        static GraphicsPath Capsule(RectangleF b){
            var p=new GraphicsPath();
            p.AddArc(b.X,b.Y,b.Height,b.Height,90,180);
            p.AddArc(b.Right-b.Height,b.Y,b.Height,b.Height,-90,180);
            p.CloseFigure();return p;
        }
        void Frame(){
            int t=(int)clock.ElapsedMilliseconds;
            if(!busy&&t>=duration){Dispose();return;}
            float progress=!motion||warning?1:Ease(t/235f);
            float opacity=!motion||busy?1:Math.Min(Ease((t+30)/110f),Ease((duration-t)/230f));
            if(!Visible)Show();
            using(var image=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb))
            using(var g=Graphics.FromImage(image)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                var box=new RectangleF(9*d,7*d,Width-18*d,Height-20*d);
                bool high=SystemInformation.HighContrast;
                Color text=high?SystemColors.WindowText:Color.FromArgb(255,248,237);
                Color color=high?text:warning?Color.FromArgb(255,204,126):Color.FromArgb(235,228,215);
                for(int i=7;i>0&&!high;i--){
                    var shadow=box;shadow.Inflate(i*d,i*d);shadow.Offset(0,3*d);
                    using(var path=Capsule(shadow))
                    using(var brush=new SolidBrush(Color.FromArgb(3+(8-i),9,11,22)))g.FillPath(brush,path);
                }
                using(var path=Capsule(box))
                using(var paper=new LinearGradientBrush(box,high?SystemColors.Window:Color.FromArgb(40,70,169),
                          high?SystemColors.Window:Color.FromArgb(6,25,85),90f))
                using(var rim=new Pen(high?text:Color.FromArgb(54,255,255,255),d)){
                    g.FillPath(paper,path);g.DrawPath(rim,path);
                    if(!high){
                        var edge=box;edge.Inflate(-3.6f*d,-3.6f*d);
                        using(var inset=Capsule(edge))
                        using(var seam=new Pen(Color.FromArgb(162,6,17,55),1.65f*d))
                        using(var stitching=new Pen(Color.FromArgb(212,94,144,249),d)){
                            stitching.DashPattern=new float[]{3.8f,2.1f};
                            stitching.DashCap=DashCap.Round;
                            g.DrawPath(seam,inset);g.DrawPath(stitching,inset);
                        }
                    }
                }
                float mid=box.Y+box.Height/2;
                if(warning){
                    using(var stroke=new Pen(color,2.3f*d){StartCap=LineCap.Round,EndCap=LineCap.Round}){
                        g.DrawEllipse(stroke,box.Left+14*d,mid-8*d,16*d,16*d);
                        g.DrawLine(stroke,box.Left+22*d,mid-4*d,box.Left+22*d,mid+.5f*d);
                        g.DrawLine(stroke,box.Left+22*d,mid+4*d,box.Left+22*d,mid+4.1f*d);
                    }
                }else if(busy){
                    using(var dot=new SolidBrush(color))for(int i=0;i<3;i++)
                        g.FillEllipse(dot,box.Left+(14+i*6)*d,mid-2*d,4*d,4*d);
                }else{
                    // A short, fixed check. The line itself never animates.
                    var a=new PointF(box.Left+15*d,mid);
                    var b=new PointF(box.Left+20*d,mid+5*d);
                    var c=new PointF(box.Left+30*d,mid-6*d);
                    using(var stroke=new Pen(color,2.6f*d){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                        float u=Math.Min(1,progress*3),v=Math.Max(0,(progress-1f/3)*1.5f);
                        g.DrawLine(stroke,a,new PointF(a.X+(b.X-a.X)*u,a.Y+(b.Y-a.Y)*u));
                        if(v>0)g.DrawLine(stroke,b,new PointF(b.X+(c.X-b.X)*v,b.Y+(c.Y-b.Y)*v));
                    }
                }
                var label=new RectangleF(box.Left+43*d,box.Top,box.Width-53*d,box.Height);
                using(var brush=new SolidBrush(text))
                using(var format=new StringFormat{LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,
                    Trimming=StringTrimming.EllipsisCharacter})g.DrawString(message,face,brush,label,format);
                Present(image,(byte)(255*opacity));
            }
            animation.Stop();
            if(busy)return;
            animation.Interval=motion&&(t<250||duration-t<240)?16:Math.Max(1,duration-t-(motion?230:0));
            animation.Start();
        }
        void Present(Bitmap image,byte opacity){
            IntPtr hdc=CreateCompatibleDC(IntPtr.Zero),bitmap=IntPtr.Zero,prev=IntPtr.Zero;
            try{
                bitmap=image.GetHbitmap(Color.FromArgb(0));
                prev=SelectObject(hdc,bitmap);
                var blend=new Blend{alpha=opacity,format=1};
                var position=location;var size=image.Size;var origin=Point.Empty;
                UpdateLayeredWindow(Handle,IntPtr.Zero,ref position,ref size,hdc,ref origin,0,ref blend,2);
            }finally{
                if(prev!=IntPtr.Zero)SelectObject(hdc,prev);
                if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
                if(hdc!=IntPtr.Zero)DeleteDC(hdc);
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){animation.Dispose();if(face!=null)face.Dispose();}
            base.Dispose(disposing);
        }
    }
}
