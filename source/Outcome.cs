using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
namespace SuiFu {
    internal static partial class FilesIn {
        // Only the legacy comparison workflow has an expected filename.
        // DirectCopy trusts the file drop tied to the current menu command.
        internal static bool AcceptReply(string name,bool image,bool video,string label,bool fromOcr,bool direct){
            if(video)return Formats.Video(name);
            if(image)return Asset.IsImage(name);
            if(direct)return Formats.Accepts(name);
            return fromOcr?VisualCards.MatchesLabel(name,label):String.Equals(name,label,StringComparison.OrdinalIgnoreCase);
        }
        internal static int Append(List<Asset> list,Asset item,Action<Asset> link){
            if(item.Source!=null){
                if(list.Any(f=>f.Source==null))return 0;
                var prior=list.FirstOrDefault(f=>String.Equals(f.Source.FullPath,item.Source.FullPath,StringComparison.OrdinalIgnoreCase));
                if(prior!=null){
                    if(prior.Source.Same(item.Source))link?.Invoke(prior);
                    return 0;
                }
                if(list.Count>=Formats.CountMax)return 0;
                list.Add(item);
                link?.Invoke(item);
                return 1;
            }
            if(list.Any(f=>f.Source!=null))return 0;
            if(!Asset.SafeName(item.Name)||!Asset.Valid(item.Name,item.Bytes))return 0;
            var previous=list.FirstOrDefault(f=>(String.Equals(f.Name,item.Name,StringComparison.OrdinalIgnoreCase)||Asset.IsImage(f.Name)&&Asset.IsImage(item.Name))&&f.Bytes.Length==item.Bytes.Length&&f.Bytes.SequenceEqual(item.Bytes));
            if(previous!=null){if(link!=null)link(previous);return 0;}
            if(list.Count>=Formats.CountMax||list.Sum(f=>f.Bytes.Length)+item.Bytes.Length>Formats.BatchMax)return 0;
            list.Add(item);if(link!=null)link(item);return 1;
        }
    }
    sealed class Outcome {
        public List<Asset> Files=new List<Asset>();
        public readonly Dictionary<Asset,List<Rectangle>> Rows=new Dictionary<Asset,List<Rectangle>>();
        public int Top;
        public readonly Ledger Seen=new Ledger();
        public int SelectionCount;
        // Only the shortcut path may offer a clearly labelled screenshot
        // when no attachment provider responds and no operation was attempted.
        public bool AllowScreenshotOnly,NoProvider;
        // The hotkey workflow can use only files copied by this WeChat session.
        public bool DirectCopy;
        public bool CheckedAll,LineMode;
        public uint ClipboardEnd;
        // May advance only for an explicit WeChat copy from this capture.
        public uint? ExpectedClipboard;
        public void Link(Asset file,Rectangle row){
            List<Rectangle> hits;
            if(!Rows.TryGetValue(file,out hits))Rows[file]=hits=new List<Rectangle>();
            hits.Add(row);
        }
        public int[][] Anchors(Asset file) {
            var boxes=new List<int[]>();
            List<Rectangle> hits;
            if(Rows.TryGetValue(file,out hits))foreach(var r in hits){
                int y=r.Top-Top;
                if(y>=0&&y+r.Height<=Height&&r.Left>=0&&r.Right<=Width)
                    boxes.Add(new[]{r.Left,y,r.Width,r.Height});
            }
            return boxes.ToArray();
        }
        // The shortcut build keeps the unscaled crop for an outside margin.
        public int[] ChatPixels;
        public int Frames,Height,Width;
        public string Notice;
        public bool Warning;
    }
}
