using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SuiFu {
    // Data crossing the WebView boundary is untrusted. Only a user gesture publishes a batch.
    public sealed class Asset {
        public readonly string Name;
        public readonly byte[] Bytes;
        public Asset(string name,byte[] bytes) { Name=name;Bytes=bytes; }
        // Set only by the local-file reader. Never infer a path from a card,
        // OCR output, a clipboard string or an earlier selection.
        internal readonly LocalAttachment Source;
        internal Asset(LocalAttachment source){Source=source;Name=source.Name;}
        public static bool IsImage(string path) {return Formats.Picture(path);}
        public static bool Valid(string filename,byte[] b){return Formats.Valid(filename,b);}
        public static bool SafeName(string name) {
            if(String.IsNullOrWhiteSpace(name)||name.Length>155||name.StartsWith(".")||name.Trim()!=name||name.EndsWith("."))return false;
            foreach(char c in name)if(c<32||"\\/:*?\"<>|".IndexOf(c)>=0||(c>=0x202a&&c<=0x202e)||(c>=0x2066&&c<=0x2069))return false;
            return true;
        }
    }
    public sealed class Packet {
        public const int Max=120*1024*1024;
        public string Key {get;private set;}
        public bool Ready {get;private set;}
        public int Count {get {return files.Count;}}
        readonly List<Asset> files=new List<Asset>();
        int declared,total; string pendingName;int at;byte[] part;
        public void Clear(){files.Clear();Key="";declared=total=at=0;part=null;pendingName=null;Ready=false;}
        static void Require(bool value){if(!value)throw new InvalidDataException("文件批次无效，请重新勾选。");}
        public void Begin(string key,int count) {
            Clear();Require(!String.IsNullOrEmpty(key)&&key.Length<=64&&count>=1&&count<=31);Key=key;declared=count;
        }
        public void BeginFile(string name,int size) {
            Require(!Ready&&files.Count<declared&&part==null&&Asset.SafeName(name));
            Require(name.StartsWith((Count+1).ToString("00")+"_")&&(Count==0?Asset.IsImage(name):Formats.Accepts(name)));
            Require(size>0&&size<=Formats.Limit(name)&&size+total<=Max);
            part=new byte[size];at=0;pendingName=name;
        }
        // Files collected in-process need no base64 or extra 100 MB copy.
        internal static Packet FromNative(IList<Asset> source){
            var p=new Packet();
            p.Begin("selection",source.Count);
            foreach(var f in source){
                Require(f!=null&&f.Bytes!=null&&Asset.SafeName(f.Name)&&Asset.Valid(f.Name,f.Bytes));
                Require(f.Name.StartsWith((p.Count+1).ToString("00")+"_")&&(p.Count!=0||f.Name=="01_聊天记录.png"));
                Require(f.Bytes.Length<=Max-p.total);
                p.files.Add(f);p.total+=f.Bytes.Length;
            }
            p.Seal();return p;
        }
        public void Add(byte[] bytes) {
            Require(!Ready&&part!=null&&bytes!=null&&bytes.Length>0&&bytes.Length<=768*1024&&bytes.Length<=part.Length-at);
            Buffer.BlockCopy(bytes,0,part,at,bytes.Length);at+=bytes.Length;
            if(at==part.Length) {
                Require(Asset.Valid(pendingName,part));
                files.Add(new Asset(pendingName,part));total+=at;part=null;at=0;
            }
        }
        public void Seal(){Require(!Ready&&part==null&&files.Count>0&&files.Count==declared);Ready=true;}
        // Auto-copy is a one-shot convenience, restricted to the precise set
        // of files returned by the requested capture. Folder matches require review.
        public bool MatchesSingleChat(Asset captured){
            return Ready&&Count==1&&captured!=null&&files[0].Name=="01_聊天记录.png"&&
                files[0].Bytes.SequenceEqual(captured.Bytes);
        }
        public bool MatchesCapture(List<Asset> attachments){
            if(!Ready||attachments==null||attachments.Count==0||attachments.Count+1!=Count)return false;
            var todo=new List<Asset>(attachments);
            for(int i=1;i<Count;i++){
                var posted=files[i];
                int j=todo.FindIndex(src=>src.Bytes.Length==posted.Bytes.Length&&
                    string.Equals(src.Name,posted.Name.Substring(3),StringComparison.OrdinalIgnoreCase)&&
                    src.Bytes.SequenceEqual(posted.Bytes));
                if(j<0)return false;
                todo.RemoveAt(j);
            }
            return todo.Count==0;
        }
        public string[] Publish(string basePath) {
            Require(Ready);
            string dest=Path.Combine(basePath,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,10));
            Require(!Directory.Exists(dest));Directory.CreateDirectory(dest);
            var completed=new List<string>();
            try {
                foreach(var f in files) {
                    string name=f.Name;
                    if(name.Length+dest.Length>248){
                        string ext=Path.GetExtension(name);
                        int available=247-dest.Length-ext.Length;
                        if(available<8)throw new PathTooLongException();
                        name=name.Substring(0,available)+ext;
                    }
                    string path=Path.Combine(dest,name);
                    using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        completed.Add(path);stream.Write(f.Bytes,0,f.Bytes.Length);
                    }
                }
                return completed.ToArray();
            }catch {
                foreach(var p in completed){try{File.Delete(p);}catch{}}
                try{Directory.Delete(dest,false);}catch{}
                throw;
            }
        }
    }
}
