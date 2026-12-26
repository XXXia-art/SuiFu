using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;
namespace SuiFu {
    sealed class CaptureSession:IDisposable {
        readonly Form host;
        readonly Rectangle area;
        readonly IntPtr target;
        readonly Win.Rect previous;
        readonly Meter meter;
        readonly Timer timer;
        readonly Stitch stack;
        readonly Outcome result=new Outcome();
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly TaskCompletionSource<Outcome> finished=new TaskCompletionSource<Outcome>();
        readonly bool requested;
        readonly SelectionBatch selected;
        uint clipboardBefore;
        int blocked;
        string alert;
        bool ended,reading,limit,uncertain,hotF8,hotEsc,hotF6;
        DateTime started=DateTime.UtcNow;
        string msg="";
        DateTime msgUntil=DateTime.MinValue;
        public CaptureSession(Form owner,Rectangle area,Rectangle display,bool autoRequested,SelectionBatch selection=null){
            host=owner;this.area=area;
            target=Win.Root(new Point(area.X+area.Width/2,area.Y+area.Height/2));
            if(!Win.ValidTarget(area,target)||!Win.GetWindowRect(target,out previous))throw new InvalidOperationException("请在同一个聊天窗口内框选，去掉边缘和悬浮窗口。");
            stack=new Stitch(Win.Capture(area));selected=selection;requested=autoRequested&&selected==null;
            if(selected!=null)selected.Bind(result);
            clipboardBefore=Win.GetClipboardSequenceNumber();
            meter=new Meter(area,display);meter.End+=Handle;
            timer=new Timer{Interval=105};timer.Tick+=(s,e)=>Tick();
        }
        public Task<Outcome> Run(){
            hotF8=Win.RegisterHotKey(host.Handle,410,0x4000,(uint)Keys.F8);
            hotEsc=Win.RegisterHotKey(host.Handle,411,0x4000,(uint)Keys.Escape);
            hotF6=selected==null&&Win.RegisterHotKey(host.Handle,412,0x4000,(uint)Keys.F6);
            meter.Show();RefreshStatus();timer.Start();
            return finished.Task;
        }
        public void HotKey(int key){
            if(ended)return;
            if(key==410)Handle(true);
            if(key==411)Handle(false);
            if(key==412&&hotF6&&!reading){
                uint s=Win.GetClipboardSequenceNumber();
                try{
                    int n=s==clipboardBefore?0:FilesIn.FromClipboard(result.Files,0,s,false,null,true);
                    clipboardBefore=s;
                    ShowHint(n>0?"已收下 "+n+" 份候选，结束后核对":"请先复制新的图片或文件，或结束后拖入文件");
                }catch{ShowHint("剪贴板暂不可用，稍后按 F6 重试");}
            }
        }
        void ShowHint(string message){msg=message;msgUntil=DateTime.UtcNow.AddSeconds(2.6);RefreshStatus();}
        void RefreshStatus(){
            if(ended)return;
            string kind=requested?"滚动后 F8 取件":"向上或向下滚动";
            string line=string.Format("{0}　{1} px　附件 {2}",kind,stack.Height,result.Files.Count);
            if(selected!=null)line=stack.Height+" px　已锁定 "+selected.Count+" 份附件　F8 合并长图";
            if(hotF6)line+="　F6 补入";
            if(!hotEsc||!hotF8)line="快捷键冲突，请用右侧按钮完成或取消";
            if(DateTime.UtcNow<msgUntil)line=msg;
            if(reading)line="回看聊天取件中，Esc 停止取件";
            if(!string.IsNullOrEmpty(alert))line=alert;
            meter.UpdateInfo(line,!String.IsNullOrEmpty(alert));
        }
        bool TargetUnchanged(){
            Win.Rect now;
            return Win.GetWindowRect(target,out now)&&now.left==previous.left&&now.right==previous.right&&now.top==previous.top&&now.bottom==previous.bottom&&Win.ValidTarget(area,target);
        }
        void Tick(){
            if(ended)return;
            if((DateTime.UtcNow-started).TotalMinutes>=5){Handle(false);return;}
            if(reading){RefreshStatus();return;}
            if(limit)return;
            try{
                if(!TargetUnchanged()){
                    if(++blocked>2){alert="暂停中，请移开遮挡、关闭菜单或还原原窗口";uncertain=true;}
                    RefreshStatus();return;
                }
                blocked=0;
                Frame next=Win.Capture(area);
                if(!TargetUnchanged())return;
                var a=stack.Push(next);
                if(a.Status==Quality.Limit){alert="本段已到长度上限，请完成后另截下一段";limit=uncertain=true;RefreshStatus();return;}
                if(a.Status==Quality.Uncertain){
                    uncertain=true;alert="未接上，请慢慢回滚，直到此提示消失";RefreshStatus();return;
                }
                alert=null;uncertain=false;
                RefreshStatus();
            }catch{alert="取图暂停，检查窗口位置，或按取消重新框选";uncertain=true;RefreshStatus();}
        }
        async Task<string> Collect(Outcome dest,int[] pixels) {
            var done=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var ct=stop.Token;
            var worker=new Thread(()=>{
                try{
                    var plan=new Walk(stack,pixels);
                    var ui=new WeChatMenu(target,area,previous,plan,dest,ct,text=>{
                        if(!ct.IsCancellationRequested&&!host.IsDisposed)host.BeginInvoke((Action)(()=>{
                            if(!ended&&reading)meter.UpdateInfo(text,false);
                        }));
                    });
                    ui.Collect();
                    done.TrySetResult("");
                }catch(OperationCanceledException){done.TrySetResult("已停止取件，保留已取得的材料。");}
                catch(InvalidOperationException e){done.TrySetResult(e.Message.Length<70?e.Message:"当前微信窗口未提供可用的附件菜单。");}
                catch{done.TrySetResult("微信取件中断，请检查缺少的原件。");}
            }){IsBackground=true,Name="SuiFu visible attachment retrieval"};
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            var watchdog=Task.Delay(TimeSpan.FromSeconds(110),ct);
            if(await Task.WhenAny(done.Task,watchdog)!=done.Task){
                stop.Cancel();
                if(await Task.WhenAny(done.Task,Task.Delay(1300))!=done.Task)
                    return null; // abandon a stalled worker and its private outcome
            }
            return await done.Task;
        }
        public async void Handle(bool keep){
            if(ended)return;
            if(reading){if(!keep){stop.Cancel();meter.UpdateInfo("正在停止取件，保留长截图…",false);}return;}
            timer.Stop();
            if(!keep){CloseMeter();finished.TrySetResult(null);return;}
            reading=true;
            try{
                var reasons=new List<string>();
                if(!limit){
                    try{
                        if(TargetUnchanged()){
                            var f=Win.Capture(area);
                            var end=TargetUnchanged()?stack.Push(f).Status:Quality.Uncertain;
                            uncertain=end==Quality.Uncertain||end==Quality.Limit;
                        }else uncertain=true;
                    }catch{uncertain=true;}
                }
                if(uncertain)reasons.Add("最后一屏未确认，已保留上次拼接结果，请检查首尾。");
                if(stack.Repeated>0)reasons.Add("有重复画面，已按滚动距离拼接，请核对。");
                int[] pixels=stack.Finish();
                byte[] bytes=Win.Png(stack,pixels);
                if(bytes.Length>Formats.ImagesMax)throw new InvalidOperationException("长图超过 20 MB，请分段截取。");
                Outcome export=result;
                if(selected!=null){
                    var reason=selected.Check(result,target,Win.Pid(target),Win.GetClipboardSequenceNumber(),WeChatMenu.IsWeChat(target));
                    if(reason.Length>0)reasons.Add(reason);
                    export.CheckedAll=reasons.Count==0;
                }else if(requested&&WeChatMenu.IsWeChat(target)&&!uncertain){
                    meter.Retrieving();
                    var working=new Outcome();
                    working.Files.AddRange(result.Files);
                    string status=await Collect(working,pixels);
                    if(status==null)reasons.Add("微信取件超时，已保留聊天截图和手动补入的文件。");
                    else{
                        export=working;
                        if(status.Length>0)reasons.Add(status);
                        if(export.Seen.Overflow)reasons.Add("附件消息过多，请分段截图。");
                        if(export.Seen.Rows.Count==0)reasons.Add("未读到微信附件控件，请对照截图核查。");
                        int missing=export.Seen.Rows.FindAll(x=>x.issue!=null).Count;
                        if(missing>0)reasons.Add("有 "+missing+" 处附件需要核对。");
                    }
                }else if(requested&&!uncertain)reasons.Add("未检测到 Windows 微信，可拖入原件匹配。");
                export.Top=0;
                export.Frames=stack.Count;export.Width=stack.Width;export.Height=stack.Height;
                export.Warning=reasons.Count>0;
                export.Notice=String.Join(" ",reasons);
                export.ClipboardEnd=selected==null?Win.GetClipboardSequenceNumber():selected.Sequence;
                export.Files.Insert(0,new Asset("聊天截图.png",bytes));
                CloseMeter();
                finished.TrySetResult(export);
            }catch(Exception e){CloseMeter();finished.TrySetException(e);}
        }
        void CloseMeter(){
            ended=true;stop.Cancel();Unregister();meter.Hide();
        }
        void Unregister(){
            if(hotF8)Win.UnregisterHotKey(host.Handle,410);
            if(hotEsc)Win.UnregisterHotKey(host.Handle,411);
            if(hotF6)Win.UnregisterHotKey(host.Handle,412);
            hotF8=hotEsc=hotF6=false;
        }
        public void Dispose(){
            if(!ended)Handle(false);
            Unregister();timer.Dispose();meter.Dispose();
            // A timed-out accessibility provider can still be returning.
        }
    }
}
