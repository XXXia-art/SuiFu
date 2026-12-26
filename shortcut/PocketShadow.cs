using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace SuiFu {
    // Analytic penumbrae. The diagonal cut is part of the outline, so a
    // folded sheet never casts a rectangular shadow above its free corner.
    internal static class PocketShadow {
        const int Pad=28,Top=12,End=32,Full=532,Height=84;
        static readonly BitmapSource sleeve=Bake(Full,Height,22,false,true);
        static readonly BitmapSource slip=Bake(76,96,9,false,false);
        static readonly BitmapSource folded=Bake(76,96,9,true,false);
        static double Distance(double x,double y,double w,double h,double r,bool cut){
            double dx=Math.Abs(x-w*.5)-w*.5+r,dy=Math.Abs(y-h*.5)-h*.5+r;
            double d=Math.Min(0,Math.Max(dx,dy))+Math.Sqrt(Math.Max(dx,0)*Math.Max(dx,0)+Math.Max(dy,0)*Math.Max(dy,0))-r;
            return cut?Math.Max(d,(x-y-w+21)*.70710678):d;
        }
        static double Falloff(double d,double blur){
            double k=Math.Min(1,Math.Max(0,(d/blur+1)*.5));
            return 1-k*k*(3-2*k);
        }
        static BitmapSource Bake(int width,int height,int radius,bool cut,bool body){
            const int scale=2;
            int w=(width+Pad*2)*scale,h=(height+Top+End)*scale;
            var pixels=new byte[w*h*4];
            for(int j=0;j<h;j++){
                double y=(j+.5)/scale-Top;
                for(int i=0;i<w;i++){
                    double x=(i+.5)/scale-Pad;
                    double a,b,c;
                    if(body){
                        a=.65*Falloff(Distance(x-2,y-5,width-4,height-3,radius,false),5.3);
                        b=.39*Falloff(Distance(x-4,y-10,width-8,height-4,radius,false),13.5);
                        c=.27*Falloff(Distance(x-6,y-16,width-12,height-6,radius,false),23);
                    }else{
                        a=.27*Falloff(Distance(x,y-1,width,height,radius,cut),3.6);
                        b=.21*Falloff(Distance(x,y-4,width,height,radius,cut),10);
                        c=.10*Falloff(Distance(x,y-9,width,height,radius,cut),15);
                    }
                    int k=(j*w+i)*4;
                    double alpha=1-(1-a)*(1-b)*(1-c);
                    pixels[k]=(byte)(alpha*15);pixels[k+1]=(byte)(alpha*31);
                    pixels[k+2]=(byte)(alpha*55);pixels[k+3]=(byte)Math.Round(alpha*255);
                }
            }
            var img=BitmapSource.Create(w,h,96*scale,96*scale,PixelFormats.Pbgra32,null,pixels,w*4);img.Freeze();
            return img;
        }
        internal static void Paper(DrawingContext dc,Rect rect,string kind){
            dc.DrawImage(kind=="chat"||kind=="image"?slip:folded,new Rect(rect.X-Pad,rect.Y-Top,rect.Width+Pad*2,rect.Height+Top+End));
        }
        internal static void Body(DrawingContext dc,Rect rect){
            double w=rect.Width,x=rect.X-Pad,y=rect.Y-Top;
            double strip=Full+2*Pad,high=rect.Height+Top+End;
            if(w>=Full-.1){
                dc.DrawImage(sleeve,new Rect(x,y,strip,high));return;
            }
            dc.PushClip(new RectangleGeometry(new Rect(x,y,Pad+60,high)));
            dc.DrawImage(sleeve,new Rect(x,y,strip,high));dc.Pop();
            dc.PushClip(new RectangleGeometry(new Rect(rect.X+60,y,w+Pad-60,high)));
            dc.DrawImage(sleeve,new Rect(x+w-Full,y,strip,high));dc.Pop();
        }
    }
}
