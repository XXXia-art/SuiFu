using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuiFu {
    // The message-only HWND is also the required owner for OpenClipboard.
    // It has no desktop surface and is never shown or activated.
    sealed class ShortcutPort:Control {
        const int MainId=414,SpareId=416,Escape=411;
        int keyId=MainId;
        IIsland island;
        public bool Active {get{return registered;}}
        public Chord Binding{get;private set;}
        bool running,registered,esc,quitting;
        volatile bool copying;
        public PocketBatch Last {get;private set;}
        public bool IsCurrent(PocketBatch batch){
            return !quitting&&!running&&batch!=null&&ReferenceEquals(batch,Last);
        }
        public async Task<bool> CopyAgain(PocketBatch batch,string[] originals=null,uint? beforePicker=null){
            if(copying||!IsCurrent(batch))return false;
            copying=true;
            try{
                uint seq=beforePicker??Win.GetClipboardSequenceNumber();
                return await Task.Run(()=>batch.Republish(originals,paths=>{
                    Func<bool> post=()=>IsCurrent(batch)&&Win.GetClipboardSequenceNumber()==seq&&
                        FileClipboard.Publish(Handle,paths,seq);
                    return InvokeRequired?(bool)Invoke(post):post();
                }));
            }catch(Exception){return false;}
            finally{copying=false;}
        }
        public void CaptureFromButton(){
            if(!registered||running||quitting)return;
            BeginInvoke((Action)(()=>SelectChat(true)));
        }
        volatile bool cancelled;
        CaptureSession current;
        Feedback cue;
        string receipt;
        bool caution;
        readonly string home;
        public ShortcutPort(string localHome){home=localHome;}
        protected override CreateParams CreateParams {
            get{var p=base.CreateParams;p.Parent=new IntPtr(-3);p.Style=0;p.ExStyle=0;return p;}
        }
        public void Enable(IIsland controls=null){
            island=controls;
            var state=Preferences.Read(home);
            Binding=state.Binding;
            registered=state.Enabled&&Win.RegisterHotKey(Handle,keyId,0x4000|Binding.Mods,Binding.Key);
            string warning=state.Enabled&&!registered?"快捷键已被占用，请换一组":null;
            if(island!=null){island.Sync(warning);island.Reveal();}
            else if(warning!=null)ShowResult(warning,true);
        }
        public void Reveal(){if(!quitting&&!running)island?.Reveal();}
        public bool Change(bool enabled,Chord next){
            if(running||quitting)return false;
            if(!next.Valid){island?.Sync("请按两枚修饰键加字母、数字或 F 键");return false;}
            if(enabled==registered&&next.Equals(Binding)){island?.Sync(null);return true;}
            // Reserve the new combination before releasing the working one.
            // A conflict or an unavailable settings file leaves it untouched.
            int candidate=keyId==MainId?SpareId:MainId;
            if(enabled&&!Win.RegisterHotKey(Handle,candidate,0x4000|next.Mods,next.Key)){
                island?.Sync("快捷键已被占用，请换一组");return false;
            }
            if(!new Preferences(enabled,next).Save(home)){
                if(enabled)Win.UnregisterHotKey(Handle,candidate);
                island?.Sync("设置未保存，请检查本地目录权限");return false;
            }
            if(registered)Win.UnregisterHotKey(Handle,keyId);
            if(enabled)keyId=candidate;
            Binding=next;registered=enabled;
            island?.Sync(null);return true;
        }
        void ClearCue(){
            if(cue!=null&&!cue.IsDisposed)cue.Dispose();
            cue=null;
        }
        void ShowResult(string text,bool warning){
            ClearCue();
            if(quitting)return;
            if(running&&island!=null){receipt=text;caution=warning;}
            else cue=new Feedback(Rectangle.Empty,Cursor.Position,text,warning,false,warning?5300:1370);
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x312){
                int id=m.WParam.ToInt32();
                if(id==keyId&&registered&&!quitting){
                    if(running)Cancel();
                    else if(island!=null&&island.Recording)island.Sync(null);
                    else BeginInvoke((Action)(()=>SelectChat(false)));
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
            if(registered){Win.UnregisterHotKey(Handle,keyId);registered=false;}
            Cancel();
            if(!running)Application.ExitThread();
        }
        static Rectangle BoundsFor(IntPtr hwnd){
            Win.Rect rect;
            if(!Win.GetWindowRect(hwnd,out rect))throw new InvalidOperationException("微信窗口不可用。");
            return Rectangle.FromLTRB(rect.left,rect.top,rect.right,rect.bottom);
        }
        static string ShortReason(string reason){
            if(reason.Contains("下载")&&reason.Contains("画面"))return "下载期间画面有变，未整批复制";
            if(reason.Contains("下载尚未完成"))return "请等微信下载完成后重试";
            if(reason.Contains("下载")&&!reason.Contains("图片")&&!reason.Contains("PDF"))return "请在微信中检查文件下载后重试";
            if(reason.Contains("文字识别"))return "本机文字识别不可用，未整批复制";
            if(reason.Contains("文件名")&&!reason.Contains("PDF"))return "文件名无法核对，未整批复制";
            if(reason.Contains("PDF"))return reason.Contains("内容不同")||reason.Contains("文件名不同")?
                "两份 PDF 不一致，请核对后重试":"PDF 未取到或不完整，请重新下载";
            if(reason.Contains("缩略图"))return "只找到缩略图，请查看原图后重试";
            if(reason.Contains("图片"))return "图片不完整或不一致，请重新下载";
            if(reason.Contains("剪贴板"))return "剪贴板已变化，未整批复制";
            if(reason.Contains("窗口")||reason.Contains("变化")||reason.Contains("画面"))return "画面有变，未整批复制";
            if(reason.Contains("卡片"))return "横线经过附件，请在消息间重新选择";
            if(reason.Contains("控件"))return "微信未提供完整消息，未整批复制";
            if(reason.Contains("超时"))return "微信取件超时，未整批复制";
            if(reason.Contains("重复"))return "无法确认拼接，未整批复制";
            return "附件未取全，未整批复制";
        }
        // A click on the metal button does not activate our window. UIA
        // can locate the pane immediately. For pixel-only WeChat clients
        // sample the pointer after it has moved away from the button.
        static async Task<Point> PointerInChat(IntPtr hwnd,Rectangle rect,Point initial,Func<bool> stop){
            for(int i=0;i<75;i++){
                if(stop())throw new OperationCanceledException();
                if(Win.GetForegroundWindow()!=hwnd||rect!=BoundsFor(hwnd))
                    throw new InvalidOperationException("微信窗口已变化，请重新选择");
                var p=Cursor.Position;
                if((Math.Abs(p.X-initial.X)+Math.Abs(p.Y-initial.Y)>12||i>=8)&&rect.Contains(p)&&Win.Root(p)==hwnd){
                    await Task.Delay(90);
                    return Cursor.Position;
                }
                await Task.Delay(50);
            }
            throw new InvalidOperationException("请把鼠标移入微信消息区后重试");
        }
        async void SelectChat(bool button){
            if(quitting||running||copying||!registered)return;
            running=true;cancelled=false;receipt=null;caution=false;Last=null;
            try{
                ClearCue();ListenEscape(true);
                island?.SetCapturing(true);
                var hwnd=Win.GetForegroundWindow();
                if(!WeChatMenu.IsWeChat(hwnd))throw new InvalidOperationException("请在微信聊天里按 "+Binding);
                try{Win.DwmFlush();}catch{}
                var seq=Win.GetClipboardSequenceNumber();
                var rect=BoundsFor(hwnd);
                var point=Cursor.Position;
                var screen=(rect.Contains(point)?Screen.FromPoint(point):Screen.FromHandle(hwnd)).Bounds;
                Func<Task<Point>> onVisual=null;
                if(button)onVisual=()=>PointerInChat(hwnd,rect,point,()=>cancelled);
                var located=await ChatPane.Resolve(hwnd,rect,screen,point,()=>cancelled,onVisual);
                var pane=located.Area;
                if(cancelled)return;
                if(Win.GetForegroundWindow()!=hwnd||rect!=BoundsFor(hwnd))throw new InvalidOperationException("微信窗口已移动，请重新选择");
                try{Win.DwmFlush();}catch{}
                Outcome result;
                ListenEscape(false);
                using(var shot=new CaptureSession(this,pane,true,null,hwnd,null,seq,located.TimedOut,directCopy:true)){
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
                PocketBatch batch=null;
                var paths=await Task.Run(()=>{
                    var saved=job.Save(home);
                    batch=PocketBatch.Prepare(job,saved);
                    return saved;
                });
                if(cancelled)return;
                Func<bool> sameChat=()=>!cancelled&&!quitting&&Win.GetForegroundWindow()==hwnd&&
                    rect==BoundsFor(hwnd)&&WeChatMenu.IsWeChat(hwnd);
                if(!sameChat()||Win.GetClipboardSequenceNumber()!=job.Expected){
                    ShowResult("窗口或剪贴板已变 · 未复制",true);return;
                }
                if(!job.Complete&&!job.ScreenshotOnly){
                    FileClipboard.DiscardTransfer(Handle,Win.Pid(hwnd),seq,job.Expected);
                    if(!job.NeedsReference){
                        ShowResult(ShortReason(job.Reason),true);
                        return;
                    }
                    Last=batch;
                    ShowResult("点金属扣选择原 PDF 核对，尚未复制",true);
                    return;
                }
                bool copied=await Task.Run(()=>job.CopyVerified(paths,Win.GetClipboardSequenceNumber,(files,expected)=>{
                    Func<bool> post=()=>sameChat()&&FileClipboard.Publish(Handle,files,expected);
                    return InvokeRequired?(bool)Invoke(post):post();
                }));
                if(!copied){
                    ShowResult("窗口、文件或剪贴板已变化 · 未复制",true);return;
                }
                Last=batch;
                if(job.ScreenshotOnly){
                    ShowResult("仅复制长图 · 微信未提供可核对的附件信息",true);
                }else ShowResult(job.Files.Count==1?"已复制长图":"已复制长图和 "+(job.Files.Count-1)+" 份附件",false);
            }catch(InvalidOperationException ex){
                if(!cancelled)ShowResult(ex.Message.Length>60?"无法定位消息区，请回到微信重试":ex.Message,true);
            }catch(Exception){
                if(!cancelled)ShowResult("未完成复制，请检查微信窗口和磁盘空间",true);
            }finally{
                running=false;current=null;
                ListenEscape(false);
                if(cancelled||quitting)ClearCue();
                if(!quitting)island?.SetCapturing(false,cancelled?null:receipt,caution);
                if(quitting)Application.ExitThread();
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){
                quitting=true;Last=null;
                if(registered)Win.UnregisterHotKey(Handle,keyId);
                ListenEscape(false);ClearCue();island?.Dispose();island=null;
            }
            base.Dispose(disposing);
        }
    }
}
