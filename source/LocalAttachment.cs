using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SuiFu {
    // A file supplied by this WeChat copy. Its contents never become a byte
    // array, a thumbnail or a new file. Keep a stamp, not an open handle,
    // between the clipboard handoff and a later click on the pocket.
    internal sealed class LocalAttachment {
        internal readonly string FullPath,Name;
        internal readonly long Length;
        readonly long created,modified;
        readonly uint volume;
        readonly ulong index;

        [StructLayout(LayoutKind.Sequential)]
        struct HandleInfo {
            public uint flags,createdLow,createdHigh,accessLow,accessHigh,writeLow,writeHigh;
            public uint serial,sizeHigh,sizeLow,links,indexHigh,indexLow;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle handle,out HandleInfo info);

        static bool Local(string path){
            if(string.IsNullOrEmpty(path)||path.Length>259||!Path.IsPathRooted(path))return false;
            if(Path.DirectorySeparatorChar=='\\'){
                if(path.Length<4||path[1]!=':'||path[2]!='\\'||!Char.IsLetter(path[0])||
                   path.IndexOf(':',2)!=-1||new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return false;
            }
            if(!string.Equals(path,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)||
               !Formats.Accepts(Path.GetFileName(path)))return false;
            var file=new FileInfo(path);
            if(!file.Exists||(file.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Directory))!=0)return false;
            for(var dir=file.Directory;dir!=null;dir=dir.Parent)
                if((dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }
        LocalAttachment(FileStream stream){
            FullPath=stream.Name;
            Name=Path.GetFileName(FullPath);
            Length=stream.Length;
            if(Length==0)throw new InvalidDataException("附件尚未下载。");
            if(Path.DirectorySeparatorChar=='\\'){
                HandleInfo data;
                if(!GetFileInformationByHandle(stream.SafeFileHandle,out data))throw new IOException("无法核对附件。");
                volume=data.serial;
                index=((ulong)data.indexHigh<<32)|data.indexLow;
                created=((long)data.createdHigh<<32)|data.createdLow;
                modified=((long)data.writeHigh<<32)|data.writeLow;
            }else{
                var file=new FileInfo(FullPath);
                created=file.CreationTimeUtc.Ticks;
                modified=file.LastWriteTimeUtc.Ticks;
            }
        }
        internal static Asset Capture(string path){
            if(!Local(path))return null;
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(stream.Length==0)return null;
                return new Asset(new LocalAttachment(stream));
            }
        }
        internal bool Same(LocalAttachment file){
            return file!=null&&Length==file.Length&&created==file.created&&modified==file.modified&&
                volume==file.volume&&index==file.index&&
                string.Equals(FullPath,file.FullPath,StringComparison.OrdinalIgnoreCase);
        }
        internal bool Matches(FileStream stream){
            return Local(stream.Name)&&stream.Length==Length&&Same(new LocalAttachment(stream));
        }
    }
}
