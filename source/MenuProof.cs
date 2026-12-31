using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;

namespace SuiFu {
    internal enum DownloadAction { None, Start, Waiting, Blocked }
    internal static class MenuProof {
        // Only complete command labels are actionable. Never click a file
        // body, an Open command, Save As, a URL or a combined action.
        internal static DownloadAction Download(string text){
            switch(VisualCards.Label(text).ToLowerInvariant()){
                case "下载":case "下载文件":case "接收":case "接收文件":
                case "下載":case "下載檔案":case "接收檔案":
                case "download":case "downloadfile":case "receive":case "receivefile":
                    return DownloadAction.Start;
                case "下载中":case "下载中...":case "正在下载":case "正在下载...":
                case "取消下载":case "暂停下载":case "取消接收":case "接收中":
                case "下載中":case "正在下載":case "取消下載":case "暫停下載":
                case "downloading":case "downloading...":case "canceldownload":case "pausedownload":
                    return DownloadAction.Waiting;
                case "已过期":case "文件已过期":case "已過期":case "expired":
                    return DownloadAction.Blocked;
                default:return DownloadAction.None;
            }
        }
        // Each attempt must independently agree at two different scales.
        // A second contrast helps with small or antialiased characters, but
        // cannot override a conflicting transfer command or a compound label.
        internal static bool ReadDirect(Func<int,int,Caption[]> read,bool photo,Size region,double dpi,
                                         out DownloadAction action,out Rectangle box){
            int max=Math.Min(4,3500/Math.Max(1,Math.Max(region.Height,region.Width)));
            box=Rectangle.Empty;action=DownloadAction.None;
            if(max<2)return false;
            var prior=new List<Caption>();
            foreach(int contrast in new[]{150,80,300}){
                int high=Math.Min(max,contrast==300?4:3);
                int low=high>2&&(dpi<1.25||contrast!=150)?2:1;
                var first=read(low,contrast);var second=read(high,contrast);
                if(DirectCommand(first,second,photo,region,dpi,out action,out box)){
                    foreach(var old in prior){
                        var hint=Download(old.Text);
                        if(hint!=DownloadAction.None&&hint!=action)return false;
                        if(old.Box.Bottom<=box.Top||old.Box.Top>=box.Bottom)continue;
                        if(old.Save||old.Context||old.PhotoMenu)return false;
                        if(action==DownloadAction.Start&&hint!=action&&
                           (old.FileCopy||old.Text.Contains("打开")||old.Text.Contains("開啟")||
                            old.Text.Contains("到")||old.Text.Contains("open")||old.Text.Contains("...")||
                            old.Text.StartsWith("downloadto")))return false;
                    }
                    return true;
                }
                prior.AddRange(first);prior.AddRange(second);
            }
            return false;
        }
        // Both OCR passes can miss an entire word (e.g. the prefix of
        // "Cancel download"). Reject extra ink on the command's baseline.
        internal static bool CompleteLine(Rectangle label,Size band,double dpi,Func<int,int,int> pixel){
            if(label.IsEmpty||!new Rectangle(Point.Empty,band).Contains(label))return false;
            int pad=(int)Math.Ceiling(7*dpi),extra=0;
            for(int y=label.Top;y<label.Bottom;y++){
                int background=pixel(band.Width-2,y);
                for(int x=0;x<band.Width;x++){
                    if(x>=label.Left-pad&&x<=label.Right+pad)continue;
                    int rgb=pixel(x,y);
                    if(Math.Abs((rgb&255)-(background&255))+
                       Math.Abs((rgb>>8&255)-(background>>8&255))+
                       Math.Abs((rgb>>16&255)-(background>>16&255))>180&&++extra>=4)return false;
                }
            }
            return true;
        }
        internal struct Caption {
            public readonly string Text;
            public readonly Rectangle Box;
            internal Caption(string text,Rectangle box){
                Text=VisualCards.Label(text).ToLowerInvariant();
                Box=box;
            }
            public bool Copy {get{return Text=="复制"||Text=="複製"||Text=="copy";}}
            public bool FileCopy {get{return Copy||Text=="复制文件"||Text=="複製檔案"||Text=="copyfile";}}
            public bool PhotoMenu {get{return Text=="用窗口打开"||Text=="用視窗開啟"||Text=="openinnewwindow";}}
            public bool Context {
                get{
                    switch(Text){
                        case "转发":case "轉發":case "forward":case "收藏":case "favorite":case "addtofavorites":
                        case "多选":case "多選":case "select":case "删除":case "刪除":case "delete":
                        case "引用":case "reply":return true;
                        default:return false;
                    }
                }
            }
            public bool Save {
                get{
                    // Dots are often segmented as smart punctuation. Permit
                    // it only AFTER a complete, exact "Save as" caption.
                    string name=Text.TrimEnd('.','“','”','·','…');
                    return name.Length+3>=Text.Length&&(name=="另存为"||name=="另存為"||name=="saveas");
                }
            }
        }
        // An undownloaded file may have no "Show in folder" command. Verify
        // the surrounding message menu and both readings of the command. A
        // split or ambiguous label cannot fall through to a premature Copy.
        internal static bool DirectCommand(Caption[] first,Caption[] second,bool photo,Size region,double dpi,
                                           out DownloadAction action,out Rectangle box){
            action=DownloadAction.None;box=Rectangle.Empty;
            if(photo)return ConfirmCopy(first,second,true,region,dpi,out box);
            if(first.Length<4||second.Length<4||dpi<.7||dpi>4||first.Concat(second).Any(c=>c.PhotoMenu))return false;
            var transfer=first.Concat(second).Where(c=>Download(c.Text)!=DownloadAction.None).ToArray();
            if(transfer.Length==0&&ConfirmCopy(first,second,false,region,dpi,out box))return true;
            if(first.Where(c=>c.Context).Select(c=>c.Text)
                .Intersect(second.Where(c=>c.Context).Select(c=>c.Text)).Count()<2)return false;
            if(transfer.Length!=0){
                if(transfer.Length!=2||transfer[0].Text!=transfer[1].Text)return false;
                action=Download(transfer[0].Text);
                if(!Same(first,second,c=>c.Text==transfer[0].Text,dpi,out box))return false;
            }else if(!Same(first,second,c=>c.FileCopy,dpi,out box)||box.Top>=region.Height/3)return false;
            var hit=box;
            // Disallow a second text fragment on the same menu line.
            return hit.Width>=10*dpi&&hit.Height>=5*dpi&&hit.Height<=28*dpi&&
                new Rectangle(Point.Empty,region).Contains(hit)&&
                first.Count(c=>c.Box.Top<hit.Bottom&&c.Box.Bottom>hit.Top)==1&&
                second.Count(c=>c.Box.Top<hit.Bottom&&c.Box.Bottom>hit.Top)==1;
        }
        static bool Same(Caption[] a,Caption[] b,Func<Caption,bool> predicate,double dpi,out Rectangle box){
            box=Rectangle.Empty;
            var one=a.Where(predicate).ToArray();var two=b.Where(predicate).ToArray();
            if(one.Length!=1||two.Length!=1)return false;
            var x=one[0].Box;var y=two[0].Box;
            box=Rectangle.Intersect(x,y);
            return Math.Abs(x.Left-y.Left)<=6*dpi&&Math.Abs(x.Top-y.Top)<=8*dpi&&
                box.Width>=Math.Min(x.Width,y.Width)*.72&&box.Height>=Math.Min(x.Height,y.Height)*.45;
        }
        internal static bool ConfirmCopy(Caption[] first,Caption[] second,bool photo,Size region,double dpi,
                                         out Rectangle copy){
            copy=Rectangle.Empty;
            if(first.Length<5||second.Length<5||dpi<.7||dpi>4)return false;
            var names=first.Concat(second).Select(l=>l.Text).Distinct().ToArray();
            bool file=names.Any(s=>s=="在文件夹中显示"||s=="在資料夾中顯示"||s=="showinfolder");
            bool image=names.Any(s=>s=="用窗口打开"||s=="用視窗開啟"||s=="openinnewwindow");
            if(image==file||image!=photo)return false;
            return Same(first,second,l=>l.Copy,dpi,out copy)&&copy.Width>=10*dpi&&
                copy.Height>=5*dpi&&copy.Height<=28*dpi&&copy.Top<region.Height/4&&
                new Rectangle(Point.Empty,region).Contains(copy);
        }
        internal static bool Confirm(Caption[] first,Caption[] second,bool photo,Size region,double dpi,
                                     out Rectangle copy,out Rectangle save){
            save=Rectangle.Empty;
            if(!ConfirmCopy(first,second,photo,region,dpi,out copy)||!Same(first,second,l=>l.Save,dpi,out save))return false;
            return save.Width>=16*dpi&&save.Height>=5*dpi&&save.Height<=28*dpi&&Math.Abs(copy.Left-save.Left)<=12*dpi&&
                copy.Bottom+40*dpi<save.Top&&save.Bottom<region.Height-6*dpi&&
                new Rectangle(Point.Empty,region).Contains(Rectangle.Union(copy,save));
        }
    }
}
