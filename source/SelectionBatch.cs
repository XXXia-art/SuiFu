using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SuiFu {
    // One explicit user request, one frozen file list. This path deliberately
    // does not deduplicate on bytes or basenames, nor enumerate text formats.
    internal sealed class SelectionBatch {
        readonly List<Asset> picked;
        readonly uint sequence, owner;
        readonly IntPtr chat;
        public int Count {get{return picked.Count;}}
        public uint Sequence {get{return sequence;}}
        public string Preview {
            get {
                string title=string.Join("、",picked.Take(2).Select(f=>f.Name));
                if(title.Length>38)title=title.Substring(0,35)+"…";
                return Count+" 份附件　"+title+(Count>2?" 等":"");
            }
        }
        SelectionBatch(List<Asset> items,uint seq,uint pid,IntPtr window){
            picked=items;sequence=seq;owner=pid;chat=window;
        }
        internal static SelectionBatch Load(string[] paths,uint seq,uint pid,IntPtr window,Func<string,Asset> read) {
            if(paths==null||paths.Length==0)
                throw new InvalidOperationException("没有读到文件列表。请在微信多选附件并复制后重试。只有位图时，请先保存原图。");
            if(paths.Length>Formats.CountMax)
                throw new InvalidOperationException("本次复制超过 30 份附件，请分批处理。未导入任何文件。");
            var items=new List<Asset>();
            long size=0;
            for(int i=0;i<paths.Length;i++){
                string label="第 "+(i+1)+" 份附件";
                Asset a=null;
                try{
                    var path=paths[i];
                    var name=Path.GetFileName(path);
                    if(Asset.SafeName(name))label="「"+name+"」";
                    if(Formats.Accepts(name)){
                        a=read(path);
                        if(a!=null&&(!string.Equals(name,a.Name,StringComparison.OrdinalIgnoreCase)||!Asset.Valid(a.Name,a.Bytes)))a=null;
                    }
                }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException||e is NotSupportedException||e is System.Security.SecurityException){a=null;}
                if(a==null)throw new InvalidOperationException(label+"未能读取，请检查下载状态、文件格式和大小。本批未导入，不会只带部分文件。");
                size+=a.Bytes.Length;
                if(size>Formats.BatchMax)throw new InvalidOperationException("这批附件合计超过 100 MB，请分批复制。未导入任何文件。");
                items.Add(a);
            }
            return new SelectionBatch(items,seq,pid,window);
        }
        public bool Matches(Outcome result){
            return result.ExplicitBatch==this&&result.SelectionCount==Count&&Count>0&&
                result.ClipboardEnd==sequence&&sequence!=0&&result.Files.Count==Count+1&&
                picked.SequenceEqual(result.Files.Skip(1));
        }
        public void Bind(Outcome result){
            if(result.Files.Count!=0||result.SelectionCount!=0)throw new InvalidOperationException("本轮已有其他材料，请重新框选。");
            result.Files.AddRange(picked);
            result.SelectionCount=Count;
        }
        // Explicitly captured files may lack a visual match. Matching assists
        // placement only. Origin and exact contents gate one-shot publishing.
        public string Check(Outcome result,IntPtr target,uint pid,uint now,bool isChat){
            if(result.SelectionCount!=Count||!picked.SequenceEqual(result.Files))return "附件列表已改变，请先复核。";
            if(sequence==0||now!=sequence)return "剪贴板已更新，保留新内容。请核对后手动复制整批。";
            if(!isChat||pid==0||pid!=owner||(chat!=IntPtr.Zero&&target!=chat))
                return "无法确认文件来自所截的微信窗口。请核对附件后点「全部复制」。";
            return "";
        }
    }
}
