using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;
using System.Text;
namespace SuiFu {
    internal static class Win {
        [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr window);
        public static float ScaleAt(Rectangle r){
            try{return Math.Max(1,Math.Min(4,GetDpiForWindow(GetForegroundWindow())/96f));}
            catch{return 1;}
        }
        public static DateTime UtcNow{get{return DateTime.UtcNow;}}
        public static void StartWorker(System.Threading.Thread worker){
            worker.SetApartmentState(System.Threading.ApartmentState.STA);
            worker.Start();
        }
        [DllImport("user32.dll")]internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")]internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")]internal static extern IntPtr WindowFromPoint(Point pt);
        [DllImport("user32.dll")]internal static extern IntPtr GetAncestor(IntPtr h,int flags);
        [DllImport("user32.dll")]internal static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")]internal static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
        [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")]internal static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Rect r);
        [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point point);
        public static Rectangle ClientArea(IntPtr h){
            Rect r;var origin=Point.Empty;
            if(!GetClientRect(h,out r)||!ClientToScreen(h,ref origin))return Rectangle.Empty;
            return new Rectangle(origin.X,origin.Y,r.right-r.left,r.bottom-r.top);
        }
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr h,out Rect r);
        [StructLayout(LayoutKind.Sequential)]internal struct Rect {public int left,top,right,bottom;}
        [DllImport("dwmapi.dll")]internal static extern int DwmFlush();
        [DllImport("user32.dll")]internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")]internal static extern bool SetProcessDPIAware();
        public static IntPtr Root(Point p){IntPtr h=WindowFromPoint(p);return h==IntPtr.Zero?IntPtr.Zero:GetAncestor(h,2);}
        public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
        public static bool ValidTarget(Rectangle r,IntPtr h) {
            if(h==IntPtr.Zero||!IsWindow(h)||IsIconic(h))return false;
            foreach(int y in new[]{r.Top+2,r.Top+r.Height/2,r.Bottom-3})
            foreach(int x in new[]{r.Left+2,r.Left+r.Width/2,r.Right-3})
                if(Root(new Point(x,y))!=h)return false;
            return true;
        }
        public static Bitmap Grab(Rectangle r){
            Bitmap b=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppRgb);
            try{using(Graphics g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size,CopyPixelOperation.SourceCopy);}
            catch{b.Dispose();throw;}return b;
        }
        public static Frame Capture(Rectangle r){
            using(Bitmap b=Grab(r)){
                int[] data=new int[r.Width*r.Height];
                BitmapData bd=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                try{
                    if(bd.Stride==b.Width*4)Marshal.Copy(bd.Scan0,data,0,data.Length);
                    else for(int y=0;y<b.Height;y++)Marshal.Copy(IntPtr.Add(bd.Scan0,y*bd.Stride),data,y*b.Width,b.Width);
                }finally{b.UnlockBits(bd);}
                return new Frame(b.Width,b.Height,data);
            }
        }
        [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
        [DllImport("gdi32.dll")]static extern int IntersectClipRect(IntPtr dc,int left,int top,int right,int bottom);
        // WeChat paints in client coordinates. Keep that origin, restrict the
        // drawing region to a previously identified card, and copy out only
        // its pixels. This runs on the time-limited retrieval worker.
        internal static int[] ClientPatch(IntPtr hwnd,Rectangle rect){
            const uint ClientOnly=1,RenderFullContent=2;
            var client=ClientArea(hwnd);
            if(hwnd!=GetForegroundWindow()||!client.Contains(rect)||rect.Width<18||rect.Height<18||
               (long)client.Width*client.Height>40000000||!ValidTarget(rect,hwnd))return null;
            rect.Offset(-client.Left,-client.Top);
            using(var surface=new Bitmap(client.Width,client.Height,PixelFormat.Format32bppRgb)){
                using(var g=Graphics.FromImage(surface)){
                    var dc=g.GetHdc();
                    try{
                        if(IntersectClipRect(dc,rect.Left,rect.Top,rect.Right,rect.Bottom)<=1||
                           !PrintWindow(hwnd,dc,ClientOnly|RenderFullContent))return null;
                    }finally{g.ReleaseHdc(dc);}
                }
                if(GetForegroundWindow()!=hwnd||ClientArea(hwnd)!=client)return null;
                var data=new int[rect.Width*rect.Height];
                var bits=surface.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                try{
                    for(int y=0;y<rect.Height;y++)
                        Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),data,y*rect.Width,rect.Width);
                }finally{surface.UnlockBits(bits);}
                return data;
            }
        }
        [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint msg,IntPtr arg,IntPtr pos);
        public static bool Scroll(IntPtr window,IntPtr child,Point point,int delta){
            if(GetForegroundWindow()!=window||child==IntPtr.Zero||!IsWindow(child)||
                GetAncestor(child,2)!=window||Pid(child)!=Pid(window))return false;
            var coord=new IntPtr((point.X&65535)|((point.Y&65535)<<16));
            return PostMessage(child,0x20a,new IntPtr(delta<<16),coord);
        }
        public static void Fill(Bitmap b,int[] pixels){
            if(pixels.Length!=checked(b.Width*b.Height))throw new ArgumentException("图像尺寸不符");
            var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            try{
                if(bits.Stride==b.Width*4)Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);
                else for(int y=0;y<b.Height;y++)Marshal.Copy(pixels,y*b.Width,IntPtr.Add(bits.Scan0,y*bits.Stride),b.Width);
            }finally{b.UnlockBits(bits);}
        }
        // Two versions of an image may have the same aspect ratio and still
        // depict different drawings. Compare the displayed scene at a small,
        // common scale before preferring a higher resolution export.
        internal static byte[] PhotoSamples(byte[] bytes,Size size){
            if(size.Width<=0||size.Height<=0||(long)size.Width*size.Height>40000000||
               size.Width>32767||size.Height>32767)return null;
            try{
                using(var input=new MemoryStream(bytes,false))
                using(var source=Image.FromStream(input,false,true))
                using(var preview=new Bitmap(48,48,PixelFormat.Format24bppRgb)){
                    if(source.Size!=size)return null;
                    using(var g=Graphics.FromImage(preview)){
                        g.Clear(Color.White);
                        g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                        g.DrawImage(source,new Rectangle(0,0,48,48),0,0,size.Width,size.Height,GraphicsUnit.Pixel);
                    }
                    var samples=new byte[48*48*3];
                    var bits=preview.LockBits(new Rectangle(0,0,48,48),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
                    try{
                        for(int i=0;i<48;i++)Marshal.Copy(IntPtr.Add(bits.Scan0,i*bits.Stride),samples,i*144,144);
                    }finally{preview.UnlockBits(bits);}
                    return samples;
                }
            }catch(ArgumentException){return null;}
             catch(ExternalException){return null;}
             catch(OutOfMemoryException){return null;}
        }
        public static byte[] Png(int width,int height,int[] output){
            if(output.Length!=checked(width*height))throw new ArgumentException("长图尺寸不符");
            using(var b=new Bitmap(width,height,PixelFormat.Format32bppRgb)){
                Fill(b,output);
                using(var m=new MemoryStream()){b.Save(m,ImageFormat.Png);return m.ToArray();}
            }
        }
        internal static Font Ui(float size,FontStyle style=FontStyle.Regular){return new Font("Microsoft YaHei UI",size,style,GraphicsUnit.Pixel);}
        internal static Color Teal=Color.FromArgb(16,101,83);
        internal static Color Ink=Color.FromArgb(21,48,58);
    }
}
