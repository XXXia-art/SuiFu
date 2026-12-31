using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace SuiFu {
    // Project Windows.Media.Ocr only on Windows 10+ with an installed language.
    // No SDK, service, file or language download is needed on the target PC.
    // The shortcut reads menu commands only. Label OCR is for the classic build.
    internal static class ScreenText {
        internal sealed class Line {
            public string Text;
            public Rectangle Bounds;
        }
        static Type Project(string name) {
            return Type.GetType(name+", Windows, ContentType=WindowsRuntime",true);
        }
        static object Value(object item,string property) {
            return item.GetType().GetProperty(property).GetValue(item,null);
        }
        sealed class Projection {
            readonly Type bitmap=Project("Windows.Graphics.Imaging.SoftwareBitmap");
            readonly Type format=Project("Windows.Graphics.Imaging.BitmapPixelFormat");
            readonly Type engine=Project("Windows.Media.Ocr.OcrEngine");
            readonly Type result=Project("Windows.Media.Ocr.OcrResult");
            readonly MethodInfo asBuffer,asTask;
            readonly object reader;
            public Projection() {
                var runtime=Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                asBuffer=runtime.GetType("System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions",true)
                    .GetMethod("AsBuffer",new[]{typeof(byte[])});
                asTask=runtime.GetType("System.WindowsRuntimeSystemExtensions",true).GetMethods()
                    .Single(m=>m.Name=="AsTask"&&m.IsGenericMethodDefinition&&m.GetGenericArguments().Length==1&&
                            m.GetParameters().Length==1&&m.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1")
                    .MakeGenericMethod(result);
                var language=Project("Windows.Globalization.Language");
                foreach(string tag in new[]{"zh-Hans","zh-Hant","en-US"}){
                    var lang=Activator.CreateInstance(language,new object[]{tag});
                    reader=engine.GetMethod("TryCreateFromLanguage").Invoke(null,new[]{lang});
                    if(reader!=null)break;
                }
                if(reader==null)throw new NotSupportedException("没有已安装的本地文字识别语言。");
            }
            public Line[] Read(byte[] data,int w,int h,int scale) {
                var buffer=asBuffer.Invoke(null,new object[]{data});
                var create=bitmap.GetMethods().Single(m=>m.Name=="CreateCopyFromBuffer"&&m.GetParameters().Length==4);
                using(var image=(IDisposable)create.Invoke(null,new object[]{buffer,Enum.Parse(format,"Bgra8"),w,h})){
                    var operation=engine.GetMethod("RecognizeAsync").Invoke(reader,new object[]{image});
                    var task=(Task)asTask.Invoke(null,new[]{operation});
                    task.GetAwaiter().GetResult();
                    var answer=new List<Line>();
                    foreach(var item in (IEnumerable)Value(Value(task,"Result"),"Lines")){
                        var box=Rectangle.Empty;
                        foreach(var word in (IEnumerable)Value(item,"Words")){
                            var r=Value(word,"BoundingRect");
                            var part=new Rectangle((int)(Convert.ToDouble(Value(r,"X"))/scale),
                                (int)(Convert.ToDouble(Value(r,"Y"))/scale),
                                (int)Math.Ceiling(Convert.ToDouble(Value(r,"Width"))/scale),
                                (int)Math.Ceiling(Convert.ToDouble(Value(r,"Height"))/scale));
                            box=box.IsEmpty?part:Rectangle.Union(box,part);
                        }
                        if(!box.IsEmpty)answer.Add(new Line{Text=(string)Value(item,"Text"),Bounds=box});
                    }
                    return answer.ToArray();
                }
            }
        }
        static readonly Lazy<Projection> local=new Lazy<Projection>(()=>new Projection());
        internal static Line[] Read(Bitmap original,int scale) {
            return ReadAdjusted(original,scale,150);
        }
        internal static Line[] ReadAdjusted(Bitmap original,int scale,int contrast) {
            if(scale<1||scale>4||original.Width*scale>3500||original.Height*scale>3500)
                throw new ArgumentException("菜单或文字区域超出范围。");
            int w=original.Width*scale,h=original.Height*scale;
            var pixels=new byte[checked(w*h*4)];
            using(var b=new Bitmap(w,h,PixelFormat.Format32bppRgb)){
                using(var g=Graphics.FromImage(b)){
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(original,new Rectangle(0,0,w,h));
                }
                var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                try{Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}
                finally{b.UnlockBits(bits);}
            }
            int dark=0;
            for(int i=0;i<pixels.Length;i+=4)if(pixels[i+1]<130)dark++;
            bool invert=dark>w*h/2;
            for(int i=0;i<pixels.Length;i+=4){
                int value=(pixels[i]+2*pixels[i+1]+pixels[i+2])/4;
                if(invert)value=255-value;
                byte level=(byte)Math.Max(0,Math.Min(255,(value-128)*contrast/100+128));
                pixels[i]=pixels[i+1]=pixels[i+2]=level;pixels[i+3]=255;
            }
            return local.Value.Read(pixels,w,h,scale);
        }
    }
}
