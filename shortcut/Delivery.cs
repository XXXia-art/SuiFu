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
        readonly SortedSet<int> references=new SortedSet<int>();
        public bool NeedsReference {get{return references.Count!=0;}}
        internal int[] ReferenceSlots(){return references.ToArray();}
        internal PocketBatch Snapshot {get;private set;}
        internal string Home {get;private set;}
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
               (row.method!="复制"&&row.method!="另存为"&&row.method!=AttachmentRow.Compared)||!r.Files.Skip(1).Contains(file)||
               file.Name==null||file.Name.StartsWith("剪贴板副本-",StringComparison.Ordinal)||
               !Asset.Valid(file.Name,file.Bytes)||!r.Rows.TryGetValue(file,out var boxes)||!boxes.Contains(row.bounds))return false;
            if(row.image)return PhotoProof.Usable(file,row.bounds);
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
                    r.SelectionCount==0&&r.ExpectedClipboard==r.ClipboardEnd;
                return job;
            }
            if(r.SelectionCount!=0)return job;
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
                // A matching basename (even with matching length) is not a
                // revision check. One-route PDFs need a user-supplied original.
                if(Formats.Extension(f.Name)=="pdf"&&row.method!=AttachmentRow.Compared)
                    job.references.Add(number-1);
                job.Pins.Add(new Folio(row.bounds.Y+row.bounds.Height/2,number));
            }
            bool assembled=ok&&used.Count==r.Files.Count-1&&r.Files.Skip(1).All(f=>used.ContainsKey(f))&&
                r.Rows.Count==used.Count&&r.Rows.All(pair=>used.ContainsKey(pair.Key)&&pair.Value.All(b=>
                    r.Seen.Rows.Any(row=>row.asset==pair.Key&&row.bounds==b)));
            // A partial, changed or untrusted batch must never be unlockable
            // through the reference picker.
            if(!assembled)job.references.Clear();
            job.Complete=assembled&&!job.NeedsReference;
            if(job.NeedsReference)job.Reason="请选择原 PDF 核对";
            if(!assembled){
                var first=r.Seen.Rows.FirstOrDefault(x=>x.issue!=null&&
                    (x.issue.Contains("PDF")||x.issue.Contains("缩略图")||x.issue.Contains("图片")));
                if(first!=null)job.Reason=first.issue;
                if(job.Reason.Length==0)job.Reason="部分附件无法确认";
            }
            if(assembled&&job.Pins.Count>0&&r.ChatPixels!=null){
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
            Home=Path.GetFullPath(home);
            written=packet.Publish(Path.Combine(home,Complete||ScreenshotOnly?"Outbox":"Review"));
            if(Complete||ScreenshotOnly||NeedsReference)Snapshot=new PocketBatch(this,written);
            return (string[])written.Clone();
        }
        internal bool SavedExactly(string[] paths){
            return written!=null&&paths!=null&&paths.SequenceEqual(written)&&paths.Length==Files.Count;
        }
        public bool CopyVerified(string[] paths,Func<uint> sequence,Func<string[],uint,bool> publish){
            if(usedOnce||!Complete&&!ScreenshotOnly||!SavedExactly(paths)||sequence()!=Expected)return false;
            // The first publication needs the same content guard as a re-copy.
            // A same-length substitution in Outbox must not pass.
            using(var lease=Snapshot.Verify()){
                if(lease==null||sequence()!=Expected)return false;
                usedOnce=true;
                return publish((string[])written.Clone(),Expected);
            }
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
