using System;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
[assembly:AssemblyTitle("随附")]
[assembly:AssemblyProduct("SuiFu")]
[assembly:AssemblyDescription("随附 · 两条横线，一次粘贴")]
[assembly:AssemblyVersion("0.7.0.0")]
[assembly:AssemblyFileVersion("0.7.0.0")]
namespace SuiFu {
    internal static class Entry {
        [STAThread]
        static void Main(){
            try{Win.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{try{Win.SetProcessDPIAware();}catch{}}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // A second launch only signals the first process to stop. No
            // registry startup entries, services, taskbar or tray menus.
            string user;
            using(var ident=WindowsIdentity.GetCurrent())user=ident.User.Value;
            bool first;
            using(var exit=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\SuiFu.Shortcut."+user,out first)){
                if(!first){exit.Set();return;}
                using(var port=new ShortcutPort(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SuiFu"))){
                    port.Enable();
                    var wait=ThreadPool.RegisterWaitForSingleObject(exit,(o,t)=>{
                        try{port.BeginInvoke((Action)port.Shutdown);}catch(InvalidOperationException){}
                    },null,Timeout.Infinite,true);
                    try{Application.Run();}
                    finally{wait.Unregister(null);}
                }
            }
        }
    }
}
