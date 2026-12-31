using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;
namespace SuiFu {
    sealed partial class WeChatMenu {
        const uint CancelPopup=0x10;
        static readonly string[] SaveNames={"另存为...","另存为…","另存为","另存為...","另存為…","另存為","Save as...","Save as…","Save as"};
        enum Command { Copy, Save, Download }
        class Popup {
            public AutomationElement copy,save,download;
            public DownloadAction transfer;
            public IntPtr handle;
            public Func<Command,bool> Select {get;set;}
            public Action Cancel {get;set;}
            public bool CanCopy {get{return copy!=null||Select!=null;}}
            public bool CanSave {get{return save!=null||Select!=null;}}
        }
        partial void OpenRendered(TargetRow row,ref Popup menu);
        partial void CheckRenderedPhoto(TargetRow row,Asset photo,ref bool matches);
        Popup FindPopup(Point at){
            var windows=AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,(int)pid));
            foreach(AutomationElement top in windows) {
                var info=top.Current;
                var hwnd=new IntPtr(info.NativeWindowHandle);
                if(hwnd==target||!Owner(hwnd,pid)||info.IsOffscreen||info.ClassName=="#32770")continue;
                if(info.ClassName!="mmui::XMenu"&&info.ControlType!=ControlType.Menu)continue;
                var b=Box(top);b.Inflate(64,64);
                if(!b.Contains(at)||b.Width>1300||b.Height>1850)continue;
                var menu=new Popup{handle=hwnd};
                var nodes=top.FindAll(TreeScope.Descendants,new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem),
                    new PropertyCondition(AutomationElement.ClassNameProperty,"mmui::XMenuView")));
                foreach(AutomationElement button in nodes){
                    var d=button.Current;
                    if(d.IsOffscreen||d.ProcessId!=(int)pid)continue;
                    var caption=Compact(d.Name);
                    var action=MenuProof.Download(caption);
                    if(result.DirectCopy&&action!=DownloadAction.None){
                        if(menu.transfer!=DownloadAction.None||!d.IsEnabled&&action==DownloadAction.Start)
                            menu.transfer=DownloadAction.Blocked;
                        else{menu.transfer=action;menu.download=button;}
                        continue;
                    }
                    if(!d.IsEnabled)continue;
                    if(CopyNames.Contains(caption,StringComparer.OrdinalIgnoreCase)){
                        if(menu.copy!=null)return null;menu.copy=button;
                    }
                    if(SaveNames.Contains(caption,StringComparer.OrdinalIgnoreCase)){
                        if(menu.save!=null)return null;menu.save=button;
                    }
                }
                return menu;
            }
            return null;
        }
        Popup OpenMenu(TargetRow hit,Frame frame){
            Guard();
            if(hit.element==null){
                Popup visual=null;
                if(rendered)OpenRendered(hit,ref visual);
                return visual;
            }
            var point=Inside(hit.rect,area,frame);
            if(point.IsEmpty||FindPopup(point)!=null)return null;
            for(int attempt=0;attempt<2;attempt++){
                Guard();
                var child=Win.WindowFromPoint(point);
                if(!Owner(child,pid)||Win.Root(point)!=target||!AtPoint(hit.element,point,pid)||!Fresh(area,point,frame))return null;
                token.ThrowIfCancellationRequested();
                if(attempt==0)PostMessage(child,0x007B,child,XY(point.X,point.Y));
                else{
                    // Deliver a context click to this verified client only, without moving the pointer.
                    var c=point;
                    if(!ScreenToClient(child,ref c))return null;
                    if(!PostMessage(child,0x0204,new IntPtr(2),XY(c.X,c.Y)))return null;
                    PostMessage(child,0x0205,IntPtr.Zero,XY(c.X,c.Y));
                }
                for(int k=0;k<6;k++){
                    Pause(72);
                    if(!Owner(Win.GetForegroundWindow(),pid))return null;
                    var menu=FindPopup(point);
                    if(menu!=null)return menu;
                }
            }
            return null;
        }
        void Dismiss(Popup menu){
            if(menu!=null&&menu.Cancel!=null){menu.Cancel();return;}
            if(menu!=null&&Owner(menu.handle,pid)&&menu.handle!=target){
                try{
                    var top=AutomationElement.FromHandle(menu.handle).Current;
                    if(top.ClassName=="mmui::XMenu"||top.ControlType==ControlType.Menu)
                        PostMessage(menu.handle,CancelPopup,IntPtr.Zero,IntPtr.Zero);
                }catch{}
            }
        }
        bool InvokeMenu(Popup menu,Command command){
            bool save=command==Command.Save,download=command==Command.Download;
            if(save&&result.DirectCopy)return false;
            if(download&&(!result.DirectCopy||menu.transfer!=DownloadAction.Start))return false;
            if(menu.Select!=null)return menu.Select(command);
            var node=download?menu.download:save?menu.save:menu.copy;
            if(node==null||!Owner(menu.handle,pid))return false;
            var foreground=Win.GetForegroundWindow();
            if(foreground!=menu.handle&&foreground!=target)return false;
            var current=node.Current;
            string label=Compact(current.Name);
            if(!current.IsEnabled||current.IsOffscreen||current.ProcessId!=(int)pid||!Owner(menu.handle,pid)||
               (download?MenuProof.Download(label)!=DownloadAction.Start:
                !(save?SaveNames:CopyNames).Contains(label,StringComparer.OrdinalIgnoreCase)))return false;
            token.ThrowIfCancellationRequested();CheckClipboard();
            object invoke;
            if(node.TryGetCurrentPattern(InvokePattern.Pattern,out invoke)){
                ((InvokePattern)invoke).Invoke();
                return true;
            }
            // Some WeChat builds use XMenuView without an Invoke provider.
            var box=Box(node);
            if(box.Width<20||box.Height<8||box.Height>140)return false;
            var pt=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
            if(Win.Root(pt)!=menu.handle||!AtPoint(node,pt,pid))return false;
            var child=Win.WindowFromPoint(pt);
            if(!Owner(child,pid)||!ScreenToClient(child,ref pt))return false;
            token.ThrowIfCancellationRequested();
            if(!PostMessage(child,0x201,new IntPtr(1),XY(pt.X,pt.Y)))return false;
            return PostMessage(child,0x202,IntPtr.Zero,XY(pt.X,pt.Y));
        }
        bool Back(bool afterSave=false){
            // WeChat 4 displays a centred save confirmation over the chat.
            // Wait for it to clear. Never mask it out or relax pixel checks.
            for(int i=0;i<(afterSave?88:24);i++){
                Pause(55);
                token.ThrowIfCancellationRequested();
                if(!Owner(Win.GetForegroundWindow(),pid))return false;
                CheckClipboard();
                if(Foreground()&&Win.ValidTarget(area,target)&&walk.Check(Win.Capture(area)))return true;
            }
            return false;
        }
        void Take(TargetRow hit,Frame frame,bool allowPhotoRetry=true){
            var item=hit.item;
            bool waited;
            Popup popup=FileMenu(hit,frame,out waited);
            if(popup==null){
                item.issue=result.DirectCopy&&!item.image&&!item.video?"微信未提供可用的复制或下载命令":"无法定位这条消息的菜单";
                return;
            }
            Asset chosen=null,bitmap=null;
            bool allowSave=!result.DirectCopy&&popup.CanSave;
            string method="复制";
            var before=Win.GetClipboardSequenceNumber();
            bool invoked=false;
            try{CheckClipboard();}catch{Dismiss(popup);throw;}
            if(popup.CanCopy&&(!item.video||result.DirectCopy)){
                if(InvokeMenu(popup,Command.Copy)){
                    invoked=true;
                    for(int i=0;i<(waited?80:18);i++){
                        Pause(65);var after=Win.GetClipboardSequenceNumber();
                        if(after==before)continue;
                        if(!Owner(Win.GetClipboardOwner(),pid))throw new InvalidOperationException("剪贴板已被其他程序更改，停止取件。");
                        if(result.ExpectedClipboard.HasValue){
                            if(result.ExpectedClipboard.Value!=before&&result.ExpectedClipboard.Value!=after)
                                throw new InvalidOperationException("取件期间剪贴板多次变化，已停止。");
                            result.ExpectedClipboard=after;
                        }
                        var temp=new List<Asset>();
                        int count=FilesIn.FromClipboard(temp,pid,after,item.image,item.name,false,
                            fromOcr:rendered,filesOnly:result.DirectCopy,video:item.video);
                        if(count==0)continue;
                        if(Win.GetClipboardSequenceNumber()!=after||!Owner(Win.GetClipboardOwner(),pid))
                            throw new InvalidOperationException("剪贴板已变化，已停止取件。");
                        if(temp[0].Source==null&&temp[0].Name.StartsWith("剪贴板副本-",StringComparison.Ordinal))bitmap=temp[0];
                        else chosen=temp[0];
                        break;
                    }
                }else Dismiss(popup);
                if(!Back())throw new InvalidOperationException("微信菜单没有关闭或聊天位置已改变。");
                popup=null;
            }
            if(result.DirectCopy){
                if(popup!=null){
                    Dismiss(popup);
                    if(!Back())throw new InvalidOperationException("微信菜单没有关闭或聊天位置已改变。");
                }
                if(chosen==null||chosen.Source==null){
                    // The first Copy can return only a bitmap while WeChat
                    // prepares its local image. Retry just this confirmed
                    // card once, never a mismatching file or an old clipboard.
                    var seq=Win.GetClipboardSequenceNumber();
                    if(allowPhotoRetry&&item.image&&invoked&&seq!=before&&result.ExpectedClipboard==seq&&
                       Owner(Win.GetClipboardOwner(),pid)&&FilesIn.NoFileDrop(pid,seq)){
                        Pause(125);Guard();
                        var current=Win.Capture(area);
                        if(!walk.Check(current))throw new InvalidOperationException("当前聊天已离开截图位置。");
                        Take(hit,frame,false);
                        return;
                    }
                    item.issue=item.image?"未取得图片文件，请先在微信查看原图":"微信未提供文件路径，请在微信中确认下载";
                    return;
                }
                Guard();
                Attach(item,chosen,"复制");
                return;
            }
            bool pdf=!item.image&&!item.video&&item.name!=null&&Formats.Extension(item.name)=="pdf";
            Asset saved=null;bool saving=false;
            if(allowSave&&(chosen==null||pdf||item.image)){
                // Use the same verified card again. Opening a different popup
                // or switching chats must not silently confirm the first copy.
                if(popup==null)popup=OpenMenu(hit,frame);
                if(popup!=null){
                    if(InvokeMenu(popup,Command.Save)){saving=true;saved=SaveFromDialog(item);}
                    else Dismiss(popup);
                }
            }else if(popup!=null)Dismiss(popup);
            if((popup!=null||saving)&&!Back(saving))throw new InvalidOperationException("未回到同一处消息，已停止取件。");
            if(item.image&&(saved!=null||chosen!=null)){
                string issue;
                chosen=PhotoProof.Choose(chosen,saved,item.bounds,out issue);
                if(chosen==null){item.issue=issue;return;}
                if(ReferenceEquals(chosen,saved))method="另存为";
            }else if(pdf&&chosen!=null&&saved!=null){
                if(!string.Equals(chosen.Name,saved.Name,StringComparison.OrdinalIgnoreCase)){
                    item.issue="同一张卡片的两份 PDF 文件名不同";return;
                }
                if(!chosen.Bytes.SequenceEqual(saved.Bytes)){
                    item.issue="同一张卡片的两份 PDF 内容不同";return;
                }
                method=AttachmentRow.Compared;
            }else if(chosen==null&&saved!=null){
                chosen=saved;method="另存为";
            }
            if(chosen==null&&bitmap!=null){
                method="剪贴板副本";
                chosen=new Asset("剪贴板副本-"+(result.Files.Count+1).ToString("00")+".png",bitmap.Bytes);
            }
            if(chosen==null){
                item.issue=pdf?"PDF 未取到或不完整，请重新下载":
                    item.image?"图片未取到或不完整，请查看原图":"微信未提供文件，可能未下载或已过期";
                return;
            }
            if(Formats.Extension(chosen.Name)=="png"&&!ContentChecks.PngPixels(chosen.Bytes)){
                item.issue="图片下载不完整，请下载后重试";return;
            }
            if(rendered&&item.image){
                bool matches=false;
                CheckRenderedPhoto(hit,chosen,ref matches);
                if(!matches){item.issue="取得的图片和消息画面无法核对";return;}
            }else if(rendered){
                if(!VisualCards.MatchesLabel(chosen.Name,item.name)){item.issue="文件名与消息卡片不符";return;}
                item.name=chosen.Name;
            }
            Attach(item,chosen,method);
        }
        void Attach(AttachmentRow item,Asset chosen,string method){
            FilesIn.Append(result.Files,chosen,file=>{
                result.Link(file,item.bounds);
                item.asset=file;item.method=method;
                item.issue=method=="剪贴板副本"?"只有位图副本，请核对":null;
            });
            if(item.asset==null)item.issue="附件无效或本批超过限制";
        }
        bool OwnedDialog(IntPtr dialog){
            if(dialog==IntPtr.Zero||dialog==target||!Owner(dialog,pid)||Win.GetForegroundWindow()!=dialog)return false;
            IntPtr root=dialog;
            for(int i=0;i<5;i++){
                root=GetWindow(root,4);
                if(root==target)return true;
                if(root==IntPtr.Zero||!Owner(root,pid))break;
            }
            return false;
        }
        static AutomationElement FileEdit(AutomationElement dialog){
            var fields=dialog.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
            foreach(AutomationElement field in fields){
                var c=field.Current;
                if(!c.IsEnabled||c.IsOffscreen)continue;
                var parent=TreeWalker.ControlViewWalker.GetParent(field);
                var id=parent==null?"":parent.Current.AutomationId;
                if(c.AutomationId=="1148"||c.AutomationId=="1001"||id=="1148"||id=="FileNameControlHost")return field;
            }
            return null;
        }
        Asset SaveFromDialog(AttachmentRow item){
            AutomationElement dialog=null;
            IntPtr popup=IntPtr.Zero;
            for(int i=0;i<30;i++){
                Pause(80);popup=Win.GetForegroundWindow();
                if(!Owner(popup,pid))throw new InvalidOperationException("已离开微信，未继续保存。");
                if(!OwnedDialog(popup))continue;
                var d=AutomationElement.FromHandle(popup);
                var c=d.Current;
                if(c.ClassName=="#32770"&&IsSaveTitle(c.Name)){
                    dialog=d;break;
                }
            }
            if(dialog==null)return null;
            string folder=null,path=null;bool created=false,submitted=false;
            try{
                AutomationElement edit=null,ok=null;
                for(int i=0;i<10&&OwnedDialog(popup);i++){
                    edit=FileEdit(dialog);
                    ok=dialog.FindFirst(TreeScope.Descendants,new AndCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                        new PropertyCondition(AutomationElement.AutomationIdProperty,"1")));
                    if(edit!=null&&ok!=null)break;
                    Pause(65);
                }
                if(edit==null||ok==null||!OwnedDialog(popup)||!ok.Current.IsEnabled||ok.Current.IsOffscreen)return null;
                if(!new[]{"保存","保存(S)","儲存","儲存(S)","Save"}.Contains(Compact(ok.Current.Name),StringComparer.OrdinalIgnoreCase))return null;
                var value=edit.GetCurrentPattern(ValuePattern.Pattern) as ValuePattern;
                var button=ok.GetCurrentPattern(InvokePattern.Pattern) as InvokePattern;
                if(value==null||button==null||value.Current.IsReadOnly)return null;
                var original=Path.GetFileName(value.Current.Value??"");
                // Never consume a path or a directory suggested by an untrusted message.
                string name=item.image||item.video?original:item.name;
                if(rendered&&!item.image&&VisualCards.MatchesLabel(original,item.name))name=original;
                if(!Formats.Accepts(name)||item.image&&!Asset.IsImage(name)||item.video&&!Formats.Video(name))return null;
                if(!item.image&&!string.IsNullOrEmpty(original)&&!string.Equals(original,name,StringComparison.OrdinalIgnoreCase)&&
                   !string.Equals(original,Path.GetFileNameWithoutExtension(name),StringComparison.OrdinalIgnoreCase))return null;
                folder=Path.Combine(WorkingRoot,Guid.NewGuid().ToString("N"));
                if(Directory.Exists(folder))return null;
                Directory.CreateDirectory(folder);created=true;
                for(var q=new DirectoryInfo(folder);q!=null;q=q.Parent)
                    if((q.Attributes&FileAttributes.ReparsePoint)!=0)return null;
                path=Path.Combine(folder,"saved"+Path.GetExtension(name));
                if(path.Length>=240||!OwnedDialog(popup)||File.Exists(path))return null;
                token.ThrowIfCancellationRequested();
                value.SetValue(path);
                if(!OwnedDialog(popup)||!string.Equals(value.Current.Value,path,StringComparison.OrdinalIgnoreCase)||File.Exists(path))return null;
                token.ThrowIfCancellationRequested();
                submitted=true;button.Invoke();
                long length=-1;
                for(int i=0;i<38;i++){
                    Pause(110);
                    var f=new FileInfo(path);
                    if(!f.Exists||f.Length<=0||!Foreground())continue;
                    if(length!=f.Length){length=f.Length;continue;}
                    if(length>Formats.Limit(name))return null;
                    try{
                        var read=FilesIn.ReadLocal(path);
                        if(read!=null)return new Asset(name,read.Bytes);
                    }catch(IOException){}
                }
                return null;
            }finally{
                if(OwnedDialog(popup)){
                    try{
                        var cancel=dialog.FindFirst(TreeScope.Descendants,new AndCondition(
                            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                            new PropertyCondition(AutomationElement.AutomationIdProperty,"2")));
                        if(cancel!=null&&OwnedDialog(popup)&&new[]{"取消","Cancel"}.Contains(Compact(cancel.Current.Name),StringComparer.OrdinalIgnoreCase))
                            ((InvokePattern)cancel.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                    }catch{}
                }
                // Only this operation's generated path, never a recursive delete.
                try{if(submitted&&path!=null&&File.Exists(path))File.Delete(path);}catch{}
                try{if(created&&folder!=null)Directory.Delete(folder,false);}catch{}
            }
        }
        internal static bool IsSaveTitle(string text){
            string title=Compact(text);
            if(title.EndsWith("...",StringComparison.Ordinal))title=title.Substring(0,title.Length-3).TrimEnd();
            else if(title.EndsWith("…",StringComparison.Ordinal))title=title.Substring(0,title.Length-1).TrimEnd();
            return new[]{"另存为","另存為","保存","儲存","Save As","Save"}.Contains(title,StringComparer.OrdinalIgnoreCase);
        }
    }
}
