using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
namespace SuiFu {
    internal static class FileClipboard {
        [DllImport("user32.dll")]static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")]static extern bool CloseClipboard();
        [DllImport("user32.dll")]static extern bool EmptyClipboard();
        [DllImport("user32.dll")]static extern IntPtr SetClipboardData(uint format,IntPtr h);
        [DllImport("user32.dll")]static extern IntPtr GetClipboardData(uint format);
        [DllImport("kernel32.dll")]static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
        [DllImport("kernel32.dll")]static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")]static extern bool GlobalUnlock(IntPtr h);
        [DllImport("kernel32.dll")]static extern IntPtr GlobalFree(IntPtr h);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern uint DragQueryFile(IntPtr h,uint i,StringBuilder data,uint length);
        // An attempted copy in WeChat can leave one temporary file in the
        // clipboard. Never clear an earlier or intervening user clipboard.
        public static bool DiscardTransfer(IntPtr owner,uint source,uint initial,uint observed){
            if(owner==IntPtr.Zero||source==0||initial==observed)return false;
            for(int i=0;i<6;i++){
                if(Win.GetClipboardSequenceNumber()!=observed)return false;
                if(!OpenClipboard(owner)){Thread.Sleep(18);continue;}
                try{
                    if(Win.GetClipboardSequenceNumber()!=observed||Win.Pid(Win.GetClipboardOwner())!=source)return false;
                    return EmptyClipboard();
                }finally{CloseClipboard();}
            }
            return false;
        }
        public static bool Publish(IntPtr owner,string[] paths,uint expected){
            if(owner==IntPtr.Zero)return false;
            var block=Delivery.EncodeDrop(paths);
            var mem=GlobalAlloc(0x42,(UIntPtr)block.Length);
            if(mem==IntPtr.Zero)return false;
            try{
                var data=GlobalLock(mem);
                if(data==IntPtr.Zero)return false;
                try{Marshal.Copy(block,0,data,block.Length);}finally{GlobalUnlock(mem);}
                for(int i=0;i<6;i++){
                    if(Win.GetClipboardSequenceNumber()!=expected)return false;
                    if(!OpenClipboard(owner)){Thread.Sleep(18);continue;}
                    try{
                        // Check while holding the OS clipboard, so a new copy
                        // elsewhere never gets overwritten between calls.
                        if(Win.GetClipboardSequenceNumber()!=expected||!EmptyClipboard())return false;
                        if(SetClipboardData(15,mem)==IntPtr.Zero)return false;
                        mem=IntPtr.Zero; // ownership transferred to Windows
                        var h=GetClipboardData(15);
                        if(h==IntPtr.Zero||DragQueryFile(h,uint.MaxValue,null,0)!=paths.Length)return false;
                        var name=new StringBuilder(512);
                        for(int n=0;n<paths.Length;n++){
                            name.Clear();
                            if(DragQueryFile(h,(uint)n,name,512)!=paths[n].Length||
                               !String.Equals(name.ToString(),paths[n],StringComparison.OrdinalIgnoreCase))return false;
                        }
                        return true;
                    }finally{CloseClipboard();}
                }
                return false;
            }finally{if(mem!=IntPtr.Zero)GlobalFree(mem);}
        }
    }
}
