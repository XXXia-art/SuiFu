using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SuiFu {
    // Control points from the site owner's own sqrt3-handwritten-c.svg.
    // A single pen path is used for both the cursor and the receipt.
    internal static class Penmanship {
        public static readonly Color Ink=Color.FromArgb(28,36,55),Blue=Color.FromArgb(37,99,235),
            Paper=Color.FromArgb(245,241,232),Ochre=Color.FromArgb(143,82,24);
        [DllImport("user32.dll")]static extern bool SystemParametersInfo(uint code,uint arg,out int value,uint setting);
        public static bool Animate {
            get{
                int enabled;
                return !SystemInformation.HighContrast&&SystemParametersInfo(0x1042,0,out enabled,0)&&enabled!=0;
            }
        }
        static float Mix(float a,float b,float t){return a+(b-a)*t;}
        internal static GraphicsPath Root(float t){
            var p=new GraphicsPath();
            p.AddBezier(Mix(16,30,t),Mix(108,94,t),Mix(25,36,t),Mix(108,100,t),
                        Mix(35,42,t),Mix(108,106,t),Mix(43,48,t),Mix(108,112,t));
            p.AddBezier(Mix(43,48,t),Mix(108,112,t),Mix(47,52,t),Mix(108,116,t),
                        Mix(49,56,t),Mix(111,120,t),Mix(51,60,t),Mix(115,124,t));
            p.AddLine(Mix(51,60,t),Mix(115,124,t),Mix(62,82,t),Mix(140,146,t));
            p.AddBezier(Mix(62,82,t),Mix(140,146,t),Mix(65,86,t),Mix(149,150,t),
                        Mix(72,90,t),Mix(151,150,t),Mix(76,94,t),Mix(142,146,t));
            p.AddLine(Mix(76,94,t),Mix(142,146,t),Mix(109,178,t),48);
            p.AddBezier(Mix(109,178,t),48,Mix(112,181,t),Mix(38,44,t),Mix(118,184,t),Mix(32,41,t),
                        Mix(128,188,t),Mix(32,36,t));
            p.AddLine(Mix(128,188,t),Mix(32,36,t),Mix(206,188,t),Mix(32,36,t));
            return p;
        }
        static Pen Round(Color c,float w){
            return new Pen(c,w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        }
        public static void Draw(Graphics g,float x,float y,float width,Color color,float done=0,bool halo=false){
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(x,y);
            float scale=width/220;
            g.ScaleTransform(scale,scale);
            using(var path=Root(done)){
                if(halo)using(var pen=Round(Color.FromArgb(240,Paper),28))g.DrawPath(pen,path);
                using(var pen=Round(color,10+8*done))g.DrawPath(pen,path);
            }
            if(done<1){
                using(var three=new GraphicsPath()){
                    three.AddBezier(145,59,154,50,166,48,174,54);
                    three.AddBezier(174,54,181,59,180,69,171,75);
                    three.AddBezier(171,75,183,80,191,89,191,99);
                    three.AddBezier(191,99,191,115,178,126,163,126);
                    three.AddBezier(163,126,153,126,144,122,138,114);
                    if(halo)using(var pen=Round(Paper,25))g.DrawPath(pen,three);
                    Color number=Color.FromArgb((int)(color.A*(1-done)),color);
                    using(var pen=Round(number,9.5f))g.DrawPath(pen,three);
                    using(var pen=Round(number,6.5f))g.DrawBezier(pen,172,75,164,79,157,81,149,81);
                }
            }
            g.Restore(state);
        }
    }
}
