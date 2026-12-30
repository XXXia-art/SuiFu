using System;
using System.IO;
using System.Security.Cryptography;
using System.Linq;

namespace SuiFu {
    // The clipboard path never depends on the optional presentation layer.
    // Thumbnail failures cannot change the entries, order or verification.
    internal sealed partial class PocketBatch {
        readonly string[] paths;
        readonly long[] lengths;
        readonly byte[][] hashes;
        readonly LocalAttachment[] sources;
        readonly System.Drawing.Rectangle[] cards;
        readonly int[] references;
        readonly string home;
        bool confirmed;
        public bool NeedsReference {get{return references.Length!=0&&!confirmed;}}
        public int[] ReferenceSlots(){return (int[])references.Clone();}
        public int Count {get{return paths.Length;}}
        public int Pages {get{return Math.Max(1,(Count+2)/4);}}
        public string Name(int index){return Path.GetFileName(paths[index]);}
        public string Kind(int index){return KindOf(index,paths[index]);}
        public static string KindOf(int index,string name){
            if(index==0)return "chat";
            if(Formats.Picture(name))return "image";
            switch(Formats.Extension(name)){
                case "doc":case "docx":case "odt":case "rtf":return "word";
                case "xls":case "xlsx":case "ods":case "csv":case "tsv":return "sheet";
                case "ppt":case "pptx":case "odp":return "slides";
                case "pdf":return "pdf";
                case "zip":case "rar":case "7z":return "archive";
                case "mp4":case "mov":case "m4v":return "video";
                case "mp3":case "m4a":case "wav":case "flac":case "ogg":case "aac":return "audio";
            }
            return Formats.Drawings.Split(' ').Contains(Formats.Extension(name))?"cad":"document";
        }
        public int[] Visible(int page){
            if(page<0||page>=Pages)throw new ArgumentOutOfRangeException("page");
            // Keep the long chat pinned to the left on every page.
            int first=page*4+1;
            return new[]{0}.Concat(Enumerable.Range(first,Math.Min(4,Count-first))).ToArray();
        }
        public static int Width(int shown){
            switch(shown){
                case 1:return 164;
                case 2:return 244;
                case 3:return 324;
                case 4:return 420;
                case 5:return 532;
                default:throw new ArgumentOutOfRangeException("shown");
            }
        }
        public static double Step(int shown){return shown==5?97:shown==4?94:93;}
        public static double Left(int shown,int slot){
            return (Width(shown)-76-(shown-1)*Step(shown))*.5+slot*Step(shown);
        }
        internal PocketBatch(Delivery job,string[] saved){
            home=job.Home;
            references=job.ReferenceSlots();
            paths=(string[])saved.Clone();
            sources=job.Files.Select(f=>f.Source).ToArray();
            cards=job.Cards.ToArray();
            lengths=job.Files.Select(f=>f.Source==null?f.Bytes.LongLength:f.Source.Length).ToArray();
            using(var sha=SHA256.Create())hashes=job.Files.Select(f=>f.Source==null?sha.ComputeHash(f.Bytes):null).ToArray();
        }
        public static PocketBatch Prepare(Delivery job,string[] saved){
            if((!job.Complete&&!job.NeedsReference)||!job.SavedExactly(saved))return null;
            return job.Snapshot;
        }
        // Do not use a copy of our own output as independent evidence. The
        // selected paths never become part of the batch or retained history.
        bool MatchesReferences(string[] originals){
            if(originals==null||originals.Length!=references.Length||String.IsNullOrEmpty(home))return false;
            var root=home.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
            using(var sha=SHA256.Create()){
                for(int i=0;i<references.Length;i++){
                    int index=references[i];
                    var p=originals[i];
                    if(string.IsNullOrWhiteSpace(p)||!Path.IsPathRooted(p))return false;
                    p=Path.GetFullPath(p);
                    if(p.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Formats.Extension(p)!="pdf")return false;
                    var file=FilesIn.ReadLocal(p);
                    if(file==null||file.Bytes.LongLength!=lengths[index]||
                       !sha.ComputeHash(file.Bytes).SequenceEqual(hashes[index]))return false;
                }
            }
            return true;
        }
        // Explicit user gesture only. Always publish the original, ordered
        // batch under a read lease, never the file picked for comparison.
        public bool Republish(string[] originals,Func<string[],bool> publish){
            if(NeedsReference&&!MatchesReferences(originals))return false;
            using(var lease=Verify()){
                if(lease==null||!publish(Paths()))return false;
                confirmed=true;
                return true;
            }
        }
        // Keep these handles until the explicit copy command has either
        // verified the OS clipboard or failed. A modified batch is rejected
        // even if someone replaced a file with another of the same size.
        internal sealed class Lease:IDisposable {
            readonly FileStream[] handles;
            internal Lease(int count){handles=new FileStream[count];}
            internal FileStream Open(int i,string path){
                return handles[i]=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
            }
            public void Dispose(){foreach(var file in handles)file?.Dispose();}
        }
        bool Matches(int i,FileStream file){
            if(sources[i]!=null)return sources[i].Matches(file);
            using(var sha=SHA256.Create())return sha.ComputeHash(file).SequenceEqual(hashes[i]);
        }
        bool Available(int i){
            var fi=new FileInfo(paths[i]);
            if(!fi.Exists||fi.Length!=lengths[i]||
               (fi.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return false;
            for(var dir=fi.Directory;dir!=null;dir=dir.Parent)
                if((dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }
        // Only open an item in this batch. Verify and decode using the same
        // read handle so a path substitution cannot change the preview.
        internal FileStream OpenPreview(int index){
            if(NeedsReference||index<0||index>=Count||!Available(index))return null;
            var file=new FileStream(paths[index],FileMode.Open,FileAccess.Read,FileShare.Read,32768);
            try{
                if(!Matches(index,file))return null;
                file.Position=0;
                var result=file;file=null;return result;
            }finally{file?.Dispose();}
        }
        internal System.Drawing.Rectangle Card(int index){
            return index>0&&index<=cards.Length?cards[index-1]:System.Drawing.Rectangle.Empty;
        }
        public Lease Verify(){
            var lease=new Lease(Count);
            try{
                for(int i=0;i<Count;i++)
                    if(!Available(i)||!Matches(i,lease.Open(i,paths[i])))return null;
                var valid=lease;lease=null;return valid;
            }catch(IOException){return null;}
             catch(UnauthorizedAccessException){return null;}
             catch(System.Security.SecurityException){return null;}
            finally{lease?.Dispose();}
        }
        public string[] Paths(){return (string[])paths.Clone();}
    }
}
