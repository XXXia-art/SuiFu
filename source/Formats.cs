using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace SuiFu {
    // Data-only transport. Nothing in the batch is executed or unpacked.
    public static class Formats {
        public const int ImagesMax=20*1024*1024, BatchMax=100*1024*1024, CountMax=30;
        public const string Images="jpg jpeg png webp gif bmp";
        public const string Documents="pdf doc docx xls xlsx ppt pptx odt ods odp rtf txt csv tsv md json xml yaml yml log";
        public const string Packages="zip 7z rar";
        public const string Drawings="dwg dxf step stp stl obj igs iges 3mf blend sldprt sldasm fbx glb gltf 3dm skp";
        public const string Media="mp4 mov m4v mp3 wav m4a aac flac ogg";
        static readonly HashSet<string> supported=new HashSet<string>((Images+" "+Documents+" "+Packages+" "+Drawings+" "+Media).Split(' '),StringComparer.OrdinalIgnoreCase);
        public static string Extension(string path){return Path.GetExtension(path).TrimStart('.').ToLowerInvariant();}
        public static bool Accepts(string name){return Asset.SafeName(name)&&supported.Contains(Extension(name));}
        public static bool Picture(string name){return Images.Split(' ').Contains(Extension(name));}
        public static bool Video(string name){
            return Accepts(name)&&new[]{"mp4","mov","m4v"}.Contains(Extension(name));
        }
        public static int Limit(string name){return Picture(name)?ImagesMax:BatchMax;}
        static bool Prefix(byte[] data,params byte[] magic){
            if(data.Length<magic.Length)return false;
            for(int i=0;i<magic.Length;i++)if(data[i]!=magic[i])return false;
            return true;
        }
        public static bool Valid(string name,byte[] data) {
            if(!Accepts(name)||data==null||data.Length==0||data.Length>Limit(name))return false;
            string ext=Extension(name);
            string header=Encoding.ASCII.GetString(data,0,Math.Min(1024,data.Length));
            if(Prefix(data,0x4d,0x5a)||Prefix(data,0x7f,0x45,0x4c,0x46))return false;
            switch(ext) {
                case "png":return ContentChecks.Png(data);
                case "jpg":case "jpeg":return data.Length>=12&&Prefix(data,255,216,255);
                case "webp":return header.StartsWith("RIFF")&&header.Length>=12&&header.Substring(8,4)=="WEBP";
                case "bmp":return header.StartsWith("BM")&&data.Length>=26;
                case "gif":return header.StartsWith("GIF89a")||header.StartsWith("GIF87a");
                case "pdf":return ContentChecks.Pdf(data);
                case "docx":case "xlsx":case "pptx":case "odt":case "ods":case "odp":case "zip":case "3mf":
                    return Prefix(data,80,75,3,4)||Prefix(data,80,75,5,6);
                case "7z":return Prefix(data,55,122,188,175,39,28);
                case "rar":return header.StartsWith("Rar!");
                case "dwg":return header.StartsWith("AC10");
                case "step":case "stp":return header.Contains("ISO-10303-21");
                case "glb":return header.StartsWith("glTF");
                case "flac":return header.StartsWith("fLaC");
                case "ogg":return header.StartsWith("OggS");
                case "wav":return header.StartsWith("RIFF")&&header.Length>=12&&header.Substring(8,4)=="WAVE";
                case "mp4":case "mov":case "m4a":case "m4v":return header.Length>=12&&header.Substring(4,4)=="ftyp";
                default:return true;
            }
        }
        // UIA text is used only as a label to check a file returned by WeChat.
        // It is never interpreted as a path, command, pattern or URL.
        static readonly Regex fileTag=new Regex(@"(?im)(?:^|\n)\s*(?:\[(?:文件|檔案|File)\]|(?:文件|檔案|File)[ \t]*\r?\n|文件名[：:]|文件[：:]|檔案[：:])\s*");
        static readonly Regex imgTag=new Regex(@"(?i)^\s*(?:\[(?:图片|圖片|Photo|Image)\]|图片|圖片|Photo|Image)\s*$");
        static readonly Regex videoTag=new Regex(@"(?i)^\s*(?:\[(?:视频|影片|Video)\]|视频|影片|Video)(?:\s+\d{1,2}:\d{2})?\s*$");
        public static bool VideoMessage(string cls,string text) {
            return cls=="mmui::ChatVideoItemView"||
              cls=="mmui::ChatBubbleReferItemView"&&videoTag.IsMatch(text??"");
        }
        static readonly Regex fileName=new Regex(@"^(?<name>[^\\/:*?""<>|\r\n]{1,140}\.[\p{L}0-9]{1,12})(?:$|\s+\d+(?:[.,]\d+)?\s*(?:B|[KMG]B)\b|\s*\|)",RegexOptions.IgnoreCase);
        static readonly Regex cardHeader=new Regex(@"(?i)^\[?(?:文件|檔案|File)\]?[ \t]*\r?\n");
        static readonly Regex sizeLine=new Regex(@"^\s*\d{1,12}(?:[.,]\d{1,3})?\s*(?:B|[KMGT](?:i?B)?)\s*$",RegexOptions.IgnoreCase);
        internal static bool SizeLine(string text){return sizeLine.IsMatch(text);}
        internal static bool FileCard(string text){return cardHeader.IsMatch(text);}
        // A shortcut only needs the kind of the message. Never parse the
        // displayed filename or turn prose about a file into a target.
        internal static bool DirectMessage(string cls,string text,bool generic,out bool image){
            image=cls=="mmui::ChatImageItemView";
            if(image||cls=="mmui::ChatFileItemView")return true;
            if(cls!="mmui::ChatBubbleItemView"&&cls!="mmui::ChatBubbleReferItemView")return false;
            text=(text??"").Trim();
            if(imgTag.IsMatch(text)){image=true;return true;}
            if(FileCard(text))return true;
            if(generic)return false;
            var tag=fileTag.Match(text);
            return tag.Success&&tag.Index==0||new[]{"文件","檔案","File"}.Contains(text,StringComparer.OrdinalIgnoreCase);
        }
        public static bool Describe(string cls,string text,out bool image,out string name){
            name=null;image=cls=="mmui::ChatImageItemView";
            if(image)return true;
            if(cls!="mmui::ChatBubbleItemView"&&cls!="mmui::ChatBubbleReferItemView"&&cls!="mmui::ChatFileItemView")return false;
            text=(text??"").Trim();
            if(imgTag.IsMatch(text)){image=true;return true;}
            var m=fileTag.Match(text);
            if(!m.Success&&cls!="mmui::ChatFileItemView")return new[]{"文件","檔案","File"}.Contains(text,StringComparer.OrdinalIgnoreCase);
            string title="";
            foreach(var part in text.Substring(m.Success?m.Index+m.Length:0).Split('\r','\n')){
                var line=part.Trim();
                if(SizeLine(line))break;
                title+=line;
                if(title.Length>180||title.Contains("…")||title.Contains("..."))break;
                var n=fileName.Match(title);
                if(!n.Success)continue;
                string s=n.Groups["name"].Value.Trim();
                if(Asset.SafeName(s))name=s;
                break;
            }
            return true; // a missing/unsupported name is tracked, never guessed
        }
    }
}
