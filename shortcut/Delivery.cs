using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
namespace SuiFu {
    // Native one-way handoff. There is no browser, persisted selection,
    // directory search or previous batch in this path.
    internal sealed class Delivery {
        public readonly List<Asset> Files=new List<Asset>();
        public readonly List<Folio> Pins=new List<Folio>();
        public bool Complete {get;private set;}
        public bool ScreenshotOnly {get;private set;}
        public string Reason {get;private set;}
        public uint Expected {get;private set;}
        public struct Folio{
            public readonly int Middle,Number;
            public Folio(int middle,int number){Middle=middle;Number=number;}
        }
        static bool Inside(Outcome r,AttachmentRow item){
            var b=item.bounds;
            return b.X>=0&&b.Y>=0&&b.Width>=18&&b.Height>=18&&b.Width<=r.Width-b.X&&b.Height<=r.Height-b.Y;
        }
        static bool Verified(Outcome r,AttachmentRow row){
            var file=row.asset;
            if(!Inside(r,row)||file==null||row.issue!=null||row.voice||
               (row.method!="复制"&&row.method!="另存为")||!r.Files.Skip(1).Contains(file)||
               file.Name==null||file.Name.StartsWith("剪贴板副本-",StringComparison.Ordinal)||
               !Asset.Valid(file.Name,file.Bytes)||!r.Rows.TryGetValue(file,out var boxes)||!boxes.Contains(row.bounds))return false;
            if(row.image)return Asset.IsImage(file.Name);
            if(row.video)return Formats.Video(file.Name);
            return !string.IsNullOrEmpty(row.name)&&string.Equals(file.Name,row.name,StringComparison.OrdinalIgnoreCase);
        }
        public static Delivery Prepare(Outcome r){
            if(r==null||!r.LineMode||r.Files.Count<1||r.Files[0]==null||
               r.Files[0].Name!="聊天截图.png"||!Asset.Valid("聊天截图.png",r.Files[0].Bytes)||
               r.Width<180||r.Height<ChatLines.Minimum||r.Height>28000||(long)r.Width*r.Height>40000000)
                throw new InvalidDataException("无法验证选中的聊天截图。");
            var job=new Delivery{Expected=r.ClipboardEnd,Reason=r.Notice??""};
            job.Files.Add(new Asset("01_聊天记录.png",r.Files[0].Bytes));
            var used=new Dictionary<Asset,int>();
            bool ok=r.CheckedAll&&!r.Warning&&String.IsNullOrEmpty(r.Notice)&&!r.Seen.Overflow&&r.Seen.Unresolved==0&&
                r.ExpectedClipboard.HasValue&&r.ClipboardEnd==r.ExpectedClipboard.Value;
            if(r.NoProvider){
                // Separate state: no green/blue success receipt, no sidecars,
                // no fallback if anything was attempted or the view changed.
                job.ScreenshotOnly=r.AllowScreenshotOnly&&!r.CheckedAll&&!r.Warning&&
                    String.IsNullOrEmpty(r.Notice)&&r.Files.Count==1&&r.Rows.Count==0&&
                    r.Seen.Rows.Count==0&&!r.Seen.Overflow&&r.Seen.Unresolved==0&&
                    r.SelectionCount==0&&r.ExplicitBatch==null&&r.ExpectedClipboard==r.ClipboardEnd;
                return job;
            }
            if(r.SelectionCount!=0||r.ExplicitBatch!=null){
                // Explicit selection is an independent mode. Keep the exact
                // order and duplicates, never infer a pin from a filename.
                var batch=r.ExplicitBatch;
                if(!ok||batch==null||!batch.Matches(r)||r.Seen.Rows.Count!=0||r.Rows.Count!=0)return job;
                foreach(var f in r.Files.Skip(1)){
                    if(!Asset.Valid(f.Name,f.Bytes)||f.Name.Length>152)
                        throw new InvalidDataException("附件名称或内容无效");
                    job.Files.Add(new Asset((job.Files.Count+1).ToString("00")+"_"+f.Name,f.Bytes));
                }
                job.Complete=true;
                return job;
            }
            long total=0;
            foreach(var row in r.Seen.Rows.OrderBy(x=>x.bounds.Top).ThenBy(x=>x.bounds.Left)){
                if(!Verified(r,row)){ok=false;continue;}
                var f=row.asset;
                if(!used.TryGetValue(f,out int number)){
                    if(used.Count>=Formats.CountMax||total+f.Bytes.Length>Formats.BatchMax||f.Name.Length>152){ok=false;continue;}
                    number=job.Files.Count+1;used.Add(f,number);
                    job.Files.Add(new Asset(number.ToString("00")+"_"+f.Name,f.Bytes));
                    total+=f.Bytes.Length;
                }
                job.Pins.Add(new Folio(row.bounds.Y+row.bounds.Height/2,number));
            }
            job.Complete=ok&&used.Count==r.Files.Count-1&&r.Files.Skip(1).All(f=>used.ContainsKey(f))&&
                r.Rows.Count==used.Count&&r.Rows.All(pair=>used.ContainsKey(pair.Key)&&pair.Value.All(b=>
                    r.Seen.Rows.Any(row=>row.asset==pair.Key&&row.bounds==b)));
            if(!job.Complete&&job.Reason.Length==0)job.Reason="部分附件无法确认";
            if(job.Complete&&job.Pins.Count>0&&r.ChatPixels!=null){
                // Keep every chat pixel. If there isn't enough room for a
                // margin within the image limits, use the original PNG.
                int width;
                var marked=FolioMargin.Add(r.ChatPixels,r.Width,r.Height,job.Pins,out width);
                if(marked!=null){
                    var bytes=Win.Png(width,r.Height,marked);
                    if(Asset.Valid("聊天记录.png",bytes))job.Files[0]=new Asset("01_聊天记录.png",bytes);
                }
            }
            return job;
        }
        public string[] Save(string home){
            var packet=Packet.FromNative(Files);
            if(written!=null)throw new InvalidOperationException();
            written=packet.Publish(Path.Combine(home,Complete||ScreenshotOnly?"Outbox":"Review"));
            return (string[])written.Clone();
        }
        public bool CopyVerified(string[] paths,Func<uint> sequence,Func<string[],uint,bool> publish){
            if(usedOnce||!Complete&&!ScreenshotOnly||written==null||paths==null||!paths.SequenceEqual(written)||paths.Length!=Files.Count||sequence()!=Expected)return false;
            for(int i=0;i<paths.Length;i++){
                var file=new FileInfo(paths[i]);
                if(!file.Name.StartsWith((i+1).ToString("00")+"_")||!file.Exists||
                   file.Length!=Files[i].Bytes.Length||(file.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            }
            usedOnce=true;
            return publish(paths,Expected);
        }
        string[] written;
        bool usedOnce;
        internal static byte[] EncodeDrop(string[] paths){
            if(paths==null||paths.Length<1||paths.Length>Formats.CountMax+1||
               paths.Any(p=>string.IsNullOrWhiteSpace(p)||p.IndexOf('\0')!=-1||p.Length>260))throw new InvalidDataException();
            // DROPFILES is 20 bytes on both x64 and x86. UTF-16LE list
            // terminates with two NUL characters, including single images.
            var text=Encoding.Unicode.GetBytes(string.Join("\0",paths)+"\0\0");
            var block=new byte[20+text.Length];block[0]=20;block[16]=1;
            Buffer.BlockCopy(text,0,block,20,text.Length);
            return block;
        }
    }
}
