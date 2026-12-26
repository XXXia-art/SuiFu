using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;
using System.Text;
namespace SuiFu {
    internal static class Win {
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
        public static byte[] Png(Stitch image, int[] output){
            using(var b=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppRgb)){
                BitmapData bd=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
                try{
                    if(bd.Stride==b.Width*4)Marshal.Copy(output,0,bd.Scan0,output.Length);
                    else for(int y=0;y<b.Height;y++)Marshal.Copy(output,y*b.Width,IntPtr.Add(bd.Scan0,y*bd.Stride),b.Width);
                }finally{b.UnlockBits(bd);}
                using(var m=new MemoryStream()){b.Save(m,ImageFormat.Png);return m.ToArray();}
            }
        }
        internal static Font Ui(float size,FontStyle style=FontStyle.Regular){return new Font("Microsoft YaHei UI",size,style,GraphicsUnit.Pixel);}
        internal static Color Teal=Color.FromArgb(16,101,83);
        internal static Color Ink=Color.FromArgb(21,48,58);
    }
}
