using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuiFu {
    // The message-only HWND is also the required owner for OpenClipboard.
    // It has no desktop surface and is never shown or activated.
    sealed class ShortcutPort:Control {
        const int Key=414,BatchKey=415,Escape=411;
        bool running,registered,batchRegistered,esc,quitting;
        volatile bool cancelled;
        CaptureSession current;
        Feedback cue;
        readonly string home;
        public ShortcutPort(string localHome){home=localHome;}
        protected override CreateParams CreateParams {
            get{var p=base.CreateParams;p.Parent=new IntPtr(-3);p.Style=0;p.ExStyle=0;return p;}
        }
        public void Enable(){
            registered=Win.RegisterHotKey(Handle,Key,0x4003,(uint)Keys.L);
            if(!registered){RegistrationError();return;}
            batchRegistered=Win.RegisterHotKey(Handle,BatchKey,0x4003,(uint)Keys.B);
            if(!batchRegistered)ShowResult("备用键 Ctrl + Alt + B 已被占用，L 仍可用",true);
        }
        async void RegistrationError(){
            ShowResult("Ctrl + Alt + L 已被占用，请先退出旧版随附",true);
            await Task.Delay(3900);
            if(!quitting)Shutdown();
        }
        void ClearCue(){
            if(cue!=null&&!cue.IsDisposed)cue.Dispose();
            cue=null;
        }
        void ShowResult(string text,bool warning){
            ClearCue();
            if(!quitting)cue=new Feedback(Rectangle.Empty,Cursor.Position,text,warning,false,warning?5300:1370);
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x312){
                int id=m.WParam.ToInt32();
                if((id==Key||id==BatchKey&&batchRegistered)&&registered&&!quitting){
                    if(running)Cancel();
                    else BeginInvoke((Action)(()=>SelectChat(id==BatchKey)));
                }else if(id==Escape&&running)Cancel();
                return;
            }
            base.WndProc(ref m);
        }
        void Cancel(){
            cancelled=true;
            if(current!=null)current.Handle(false);
            ClearCue();
        }
        void ListenEscape(bool listen){
            if(!listen&&esc){Win.UnregisterHotKey(Handle,Escape);esc=false;}
            if(listen&&!esc)esc=Win.RegisterHotKey(Handle,Escape,0x4000,(uint)Keys.Escape);
        }
        public void Shutdown(){
            if(quitting)return;
            quitting=true;
            if(registered){Win.UnregisterHotKey(Handle,Key);registered=false;}
            if(batchRegistered){Win.UnregisterHotKey(Handle,BatchKey);batchRegistered=false;}
            Cancel();
            if(!running)Application.ExitThread();
        }
        static Rectangle BoundsFor(IntPtr hwnd){
            Win.Rect rect;
            if(!Win.GetWindowRect(hwnd,out rect))throw new InvalidOperationException("微信窗口不可用。");
            return Rectangle.FromLTRB(rect.left,rect.top,rect.right,rect.bottom);
        }
        static string ShortReason(string reason){
            if(reason.Contains("剪贴板"))return "剪贴板已变化，未整批复制";
            if(reason.Contains("卡片"))return "横线经过附件，请在消息间重新选择";
            if(reason.Contains("窗口")||reason.Contains("变化")||reason.Contains("画面"))return "画面有变，未整批复制";
            if(reason.Contains("控件"))return "微信未提供完整消息，未整批复制";
            if(reason.Contains("超时"))return "微信取件超时，未整批复制";
            if(reason.Contains("重复"))return "无法确认拼接，未整批复制";
            return "附件未取全，未整批复制";
        }
        async void SelectChat(bool batch){
            if(quitting||running||!registered)return;
            running=true;cancelled=false;
            try{
                ClearCue();ListenEscape(true);
                var hwnd=Win.GetForegroundWindow();
                if(!WeChatMenu.IsWeChat(hwnd))throw new InvalidOperationException("请在微信聊天里按 Ctrl + Alt + "+(batch?"B":"L"));
                var seq=Win.GetClipboardSequenceNumber();
                var rect=BoundsFor(hwnd);
                var point=Cursor.Position;
                var screen=(rect.Contains(point)?Screen.FromPoint(point):Screen.FromHandle(hwnd)).Bounds;
                SelectionBatch selected=null;
                if(batch){
                    // Never pull a batch implicitly on Ctrl+Alt+L. Verify
                    // the clipboard owner before touching any file paths.
                    if(seq==0||Win.Pid(Win.GetClipboardOwner())!=Win.Pid(hwnd))
                        throw new InvalidOperationException("请先在当前微信中多选附件并复制");
                    selected=await Task.Run(()=>FilesIn.Selected(hwnd));
                    if(cancelled)return;
                    if(selected.Sequence!=seq||seq!=Win.GetClipboardSequenceNumber()||
                        Win.Pid(Win.GetClipboardOwner())!=Win.Pid(hwnd))
                        throw new InvalidOperationException("剪贴板已更新，请重新多选复制");
                }
                var located=await ChatPane.Resolve(hwnd,rect,screen,point,()=>cancelled);
                var pane=located.Area;
                if(cancelled)return;
                if(Win.GetForegroundWindow()!=hwnd||rect!=BoundsFor(hwnd))throw new InvalidOperationException("微信窗口已移动，请重新选择");
                try{Win.DwmFlush();}catch{}
                Outcome result;
                ListenEscape(false);
                using(var shot=new CaptureSession(this,pane,!batch,selected,hwnd,null,seq,located.TimedOut)){
                    current=shot;
                    shot.Collecting+=()=>{
                        ClearCue();
                        if(!cancelled)cue=new Feedback(pane,Cursor.Position,"取件中",false,true,0);
                    };
                    result=await shot.Run();
                    current=null;
                }
                if(cancelled||result==null)return;
                ListenEscape(true);
                var job=await Task.Run(()=>Delivery.Prepare(result));
                if(cancelled)return;
                var paths=await Task.Run(()=>job.Save(home));
                if(cancelled)return;
                if(!job.Complete&&!job.ScreenshotOnly){
                    ShowResult(ShortReason(job.Reason)+" · 已暂存",true);
                    return;
                }
                if((batch||job.ScreenshotOnly)&&(Win.GetForegroundWindow()!=hwnd||rect!=BoundsFor(hwnd)||
                    !WeChatMenu.IsWeChat(hwnd)||batch&&Win.Pid(Win.GetClipboardOwner())!=Win.Pid(hwnd))){
                    ShowResult("窗口或剪贴板已变 · 未复制",true);return;
                }
                if(!job.CopyVerified(paths,Win.GetClipboardSequenceNumber,(files,expected)=>FileClipboard.Publish(Handle,files,expected))){
                    ShowResult("剪贴板正忙或已更新 · 材料已暂存",true);return;
                }
                if(job.ScreenshotOnly){
                    ShowResult(batchRegistered?"仅复制长图 · 带附件请多选复制后按 Ctrl + Alt + B":"仅复制长图 · 微信未提供附件控件",true);
                }else ShowResult(job.Files.Count==1?"仅长图":"长图  +  "+(job.Files.Count-1)+(batch?" 份已选附件":" 份附件"),false);
            }catch(InvalidOperationException ex){
                if(!cancelled)ShowResult(ex.Message.Length>60?"无法定位消息区，请回到微信重试":ex.Message,true);
            }catch(Exception){
                if(!cancelled)ShowResult("未完成复制，请检查微信窗口和磁盘空间",true);
            }finally{
                running=false;current=null;
                ListenEscape(false);
                if(cancelled)ClearCue();
                if(quitting)Application.ExitThread();
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){
                if(registered)Win.UnregisterHotKey(Handle,Key);
                if(batchRegistered)Win.UnregisterHotKey(Handle,BatchKey);
                ListenEscape(false);ClearCue();
            }
            base.Dispose(disposing);
        }
    }
}
