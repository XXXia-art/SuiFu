using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;

namespace SuiFu {
    // Only CF_HDROP paths from a clipboard operation requested during this capture.
    // Do not deserialize arbitrary clipboard objects or touch network paths.
    internal static partial class FilesIn {
        [DllImport("user32.dll")]static extern bool OpenClipboard(IntPtr h);
        [DllImport("user32.dll")]static extern bool CloseClipboard();
        [DllImport("user32.dll")]static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")]static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern uint DragQueryFile(IntPtr hd,uint idx,StringBuilder buffer,uint len);
        // Explicit bulk capture only. Read CF_HDROP once. Text, HTML, and
        // other clipboard formats are intentionally left untouched.
        public static SelectionBatch Selected(IntPtr initialChat) {
            var seq=Win.GetClipboardSequenceNumber();
            var pid=Win.Pid(Win.GetClipboardOwner());
            if(initialChat!=IntPtr.Zero&&(pid==0||pid!=Win.Pid(initialChat)||Win.GetForegroundWindow()!=initialChat))
                throw new InvalidOperationException("请先在当前微信中多选附件并复制");
            var paths=Paths(initialChat==IntPtr.Zero?0:pid,seq,true);
            if(paths==null)throw new InvalidOperationException("剪贴板正忙或已变化，请在微信重新多选复制。");
            string outbox=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SuiFu","Outbox")+Path.DirectorySeparatorChar;
            if(paths.Any(s=>s.StartsWith(outbox,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("这是随附已导出的材料。请回到微信重新多选复制，避免把上一张聊天长图也带进来。");
            var items=SelectionBatch.Load(paths,seq,pid,initialChat,ReadLocal);
            if(Win.GetClipboardSequenceNumber()!=seq||Win.Pid(Win.GetClipboardOwner())!=pid)
                throw new InvalidOperationException("读取期间剪贴板发生变化，请在微信重新复制。");
            return items;
        }
        static string[] Paths(uint pid,uint expected,bool explicitBatch=false){
            if(!OpenClipboard(IntPtr.Zero))return null;
            try{
                if(Win.GetClipboardSequenceNumber()!=expected)return null;
                if(pid!=0&&Win.Pid(Win.GetClipboardOwner())!=pid)return null;
                var h=GetClipboardData(15);if(h==IntPtr.Zero)return new string[0];
                uint n=DragQueryFile(h,0xFFFFFFFF,null,0);
                if(explicitBatch&&n>Formats.CountMax)throw new InvalidOperationException("所选附件超过 30 份，请分批复制。未导入任何文件。");
                if(n>Formats.CountMax||(!explicitBatch&&pid!=0&&n!=1))return null;
                var paths=new List<string>();
                for(uint i=0;i<n;i++){
                    var s=new StringBuilder(512);uint read=DragQueryFile(h,i,s,512);
                    if(read>0&&read<511)paths.Add(s.ToString());
                    else if(explicitBatch)throw new InvalidOperationException("文件路径过长或不完整，整批未导入。");
                }
                return paths.ToArray();
            }finally{CloseClipboard();}
        }
        // A bitmap-only reply can be transient. Never treat an invalid or
        // mismatched path, multiple paths or a busy clipboard as that reply.
        internal static bool NoFileDrop(uint pid,uint expected){
            if(pid==0||!OpenClipboard(IntPtr.Zero))return false;
            try{
                return Win.GetClipboardSequenceNumber()==expected&&Win.Pid(Win.GetClipboardOwner())==pid&&
                       !IsClipboardFormatAvailable(15);
            }finally{CloseClipboard();}
        }
        public static Asset ReadLocal(string path) {
            if(path==null || path.Length<4 || path.Length>255 || path[1]!=':' || path[2]!='\\' || !Char.IsLetter(path[0]))return null;
            var fi=new FileInfo(path);
            if(!Formats.Accepts(fi.Name))return null;
            if(new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return null;
            for(DirectoryInfo d=fi.Directory;d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            if(!fi.Exists || (fi.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0 || fi.Length>Formats.Limit(fi.Name) || fi.Length<1)return null;
            using(var fs=fi.Open(FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(fs.Length>Formats.Limit(fi.Name))return null;
                byte[] bytes=new byte[fs.Length];int at=0;
                while(at<bytes.Length){int n=fs.Read(bytes,at,bytes.Length-at);if(n==0)return null;at+=n;}
                if(Asset.Valid(fi.Name,bytes))return new Asset(fi.Name,bytes);
            }
            return null;
        }
        public static int FromClipboard(List<Asset> list,uint pid, uint seq, bool image,string expectedName, bool manual,
                                        Action<Asset> link=null,bool fromOcr=false,bool filesOnly=false,bool video=false) {
            string[] paths=Paths(pid,seq);
            if(paths==null)return 0;
            int n=0;
            foreach(var path in paths){
                try{
                    if(!manual){
                        var name=Path.GetFileName(path);
                        if(video?!Formats.Video(name):image?!Asset.IsImage(name):fromOcr?!VisualCards.MatchesLabel(name,expectedName):
                            !String.Equals(name,expectedName,StringComparison.OrdinalIgnoreCase))continue;
                    }
                    var a=filesOnly?LocalAttachment.Capture(path):ReadLocal(path);
                    if(a!=null)n+=Append(list,a,link);
                }catch{}
            }
            // A pasted bitmap is not a source file. Keep it separately labelled,
            // never present it as an original or preselect it without review.
            if(!filesOnly && paths.Length==0 && (manual||image) && Win.GetClipboardSequenceNumber()==seq && (pid==0||Win.Pid(Win.GetClipboardOwner())==pid)){
                try{
                    if(Clipboard.ContainsImage()){
                        using(Image im=Clipboard.GetImage()){
                            if(im!=null && (long)im.Width*im.Height<=24000000 && Win.GetClipboardSequenceNumber()==seq){
                                using(var mem=new MemoryStream()){
                                    im.Save(mem,ImageFormat.Png);
                                    n+=Append(list,new Asset("剪贴板副本-"+(list.Count+1).ToString("00")+".png",mem.ToArray()),link);
                                }
                            }
                        }
                    }
                }catch{}
            }
            return n;
        }
    }
}
