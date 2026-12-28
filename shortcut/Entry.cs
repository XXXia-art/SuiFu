using System;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
[assembly:AssemblyTitle("随附")]
[assembly:AssemblyProduct("SuiFu")]
[assembly:AssemblyDescription("随附 · 两条横线，一次粘贴")]
[assembly:AssemblyVersion("0.9.2.1")]
[assembly:AssemblyFileVersion("0.9.2.1")]
namespace SuiFu {
    internal static class Entry {
        [STAThread]
        static void Main(){
            try{Win.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{try{Win.SetProcessDPIAware();}catch{}}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Reopening the app returns the island to the desktop, even
            // when the shortcut is paused or the user sent it to the tray.
            string user;
            using(var ident=WindowsIdentity.GetCurrent())user=ident.User.Value;
            bool first;
            using(var reveal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\SuiFu.Island."+user,out first)){
                if(!first){reveal.Set();return;}
                using(var port=new ShortcutPort(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SuiFu"))){
                    var owner=port.Handle;
                    port.Enable(new Island(port));
                    var wait=ThreadPool.RegisterWaitForSingleObject(reveal,(o,t)=>{
                        try{port.BeginInvoke((Action)port.Reveal);}catch(InvalidOperationException){}
                    },null,Timeout.Infinite,false);
                    try{Application.Run();}
                    finally{wait.Unregister(null);}
                }
            }
        }
    }
}
