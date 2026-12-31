using System;
using System.Drawing;
using System.Windows.Automation;

namespace SuiFu {
    sealed partial class WeChatMenu {
        // A button belongs to the selected row only. Never invoke the row
        // itself: its default action can change from Download to Open.
        DownloadAction FileButton(TargetRow hit,Frame frame,out AutomationElement button){
            button=null;
            if(hit.element==null)return DownloadAction.None;
            var buttons=hit.element.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
            DownloadAction state=DownloadAction.None;
            foreach(AutomationElement candidate in buttons){
                var data=candidate.Current;
                if(data.IsOffscreen||data.ProcessId!=(int)pid)continue;
                var action=MenuProof.Download(data.Name);
                if(action==DownloadAction.None)continue;
                if(state!=DownloadAction.None||action==DownloadAction.Start&&!data.IsEnabled)
                    return DownloadAction.Blocked;
                var box=Box(candidate);
                if(box.Width<8||box.Height<8||!hit.rect.Contains(box)||box==hit.rect)
                    return DownloadAction.Blocked;
                state=action;button=candidate;
            }
            if(state!=DownloadAction.None){
                Guard();
                var local=hit.rect;local.Offset(-area.X,-area.Y);
                if(Box(hit.element)!=hit.rect||!walk.Within(local)||!walk.SamePixels(frame,walk.At,local))
                    return DownloadAction.Blocked;
            }
            return state;
        }
        bool InvokeDownloadButton(TargetRow hit,AutomationElement button){
            var box=Box(button);
            var center=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
            object invoke;
            if(!hit.rect.Contains(box)||box==hit.rect||box.Width<8||box.Height<8||
               !button.TryGetCurrentPattern(InvokePattern.Pattern,out invoke)||!(invoke is InvokePattern))return false;
            Guard();
            var frame=Win.Capture(area);
            var local=hit.rect;local.Offset(-area.X,-area.Y);
            if(!walk.Check(frame)||!walk.SamePixels(frame,walk.At,local)||Box(hit.element)!=hit.rect||
               Win.Root(center)!=target||!AtPoint(button,center,pid)||!AtPoint(hit.element,center,pid))return false;
            var data=button.Current;
            if(data.IsOffscreen||!data.IsEnabled||data.ProcessId!=(int)pid||Box(button)!=box||
               data.ControlType!=ControlType.Button||MenuProof.Download(data.Name)!=DownloadAction.Start)return false;
            Guard();
            ((InvokePattern)invoke).Invoke();
            return true;
        }
        // Sample the status portion only to defer menu probes while the
        // progress indicator is moving. A quiet indicator never proves that
        // the download is done. Only a fresh Copy with a usable path can.
        int[] Progress(Rectangle box){
            int[] sample=new int[30*14];
            using(var image=Win.Grab(box)){
                for(int y=0;y<14;y++)for(int x=0;x<30;x++){
                    if(x<21&&y<8)continue;
                    sample[y*30+x]=image.GetPixel((2*x+1)*box.Width/60,(2*y+1)*box.Height/28).ToArgb();
                }
            }
            return sample;
        }
        Frame WaitDownload(TargetRow hit,Frame frame,int delay,ref int elapsed){
            // Allow only the menu we just used to return focus to the chat.
            for(int i=0;i<20;i++){
                Pause(60);CheckClipboard();
                if(Foreground()&&Win.ValidTarget(area,target))break;
                if(!Owner(Win.GetForegroundWindow(),pid))break;
            }
            Guard();
            var last=Progress(hit.rect);
            int quiet=0;
            while((delay>0||quiet<2)&&elapsed<90000){
                Pause(275);elapsed+=275;delay-=275;Guard();
                if(delay>275)continue;
                var next=Progress(hit.rect);
                quiet=System.Linq.Enumerable.SequenceEqual(last,next)?quiet+1:0;
                last=next;
            }
            if(elapsed>=90000)throw new InvalidOperationException("微信下载尚未完成，请下载完成后重试。");
            var current=Win.Capture(area);
            Guard();
            var box=hit.rect;box.Offset(-area.X,-area.Y);
            if(!walk.AfterDownload(frame,current,box))
                throw new InvalidOperationException("下载期间聊天画面已变化，已停止取件。");
            return current;
        }
        Popup FileMenu(TargetRow hit,Frame frame,out bool waited){
            waited=false;
            if(!result.DirectCopy||hit.item.image||hit.item.video)return OpenMenu(hit,frame);
            // While WeChat reports an active transfer, never click Cancel,
            // never submit the same download twice, and never assume that a
            // timer means completion. Recheck the same row before Copy.
            int delay=550,elapsed=0;
            for(;;){
                Guard();
                AutomationElement button;
                var action=FileButton(hit,frame,out button);
                Popup popup=null;
                if(action==DownloadAction.None){
                    popup=OpenMenu(hit,frame);
                    if(popup==null)return null;
                    action=popup.transfer;
                    if(action==DownloadAction.None)return popup;
                }
                bool invoked=false;
                try{
                    CheckClipboard();token.ThrowIfCancellationRequested();
                    if(action==DownloadAction.Blocked)
                        throw new InvalidOperationException("无法确认微信的下载操作，请在微信中检查文件。");
                    if(action==DownloadAction.Start&&!waited){
                        invoked=button!=null?InvokeDownloadButton(hit,button):InvokeMenu(popup,Command.Download);
                        if(!invoked)throw new InvalidOperationException("未能启动微信下载，请在微信中检查文件。");
                    }
                }finally{
                    if(popup!=null&&!invoked)Dismiss(popup);
                }
                if(elapsed+delay>90000)
                    throw new InvalidOperationException("微信下载尚未完成，请下载完成后重试。");
                if(!waited)info("正在等待微信下载文件　·　Esc 停止取件");
                waited=true;
                frame=WaitDownload(hit,frame,delay,ref elapsed);
                delay=Math.Min(12000,delay*2);
            }
        }
    }
}
