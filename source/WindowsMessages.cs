using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
namespace SuiFu {
    // The native window messaging boundary. Tests supply a deterministic
    // local implementation and compile the same menu and replay logic.
    sealed partial class WeChatMenu {
        static string WorkingRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SuiFu","Working");}}
        [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point p);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint next);
        public static bool IsWeChat(IntPtr h){
            try{
                string name;
                using(Process p=Process.GetProcessById((int)Win.Pid(h)))name=p.ProcessName;
                return name.Equals("Weixin",StringComparison.OrdinalIgnoreCase)||name.Equals("WeChat",StringComparison.OrdinalIgnoreCase);
            }catch{return false;}
        }
        void Pause(int ms){if(token.WaitHandle.WaitOne(ms))token.ThrowIfCancellationRequested();}
    }
}
