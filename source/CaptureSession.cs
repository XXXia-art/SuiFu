using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;
namespace SuiFu {
    // Only the optional classic build supplies a toolbar. The shortcut
    // build never creates one and needs no free space next to the chat.
    interface ICaptureMeter:IDisposable {
        event Action<bool> End;
        void Show();
        void Hide();
        void Retrieving();
        void UpdateInfo(string text,bool alert);
    }
    sealed class CaptureSession:IDisposable {
        readonly Control host;
        public event Action Collecting;
        readonly Rectangle area;
        readonly IntPtr target;
        readonly Win.Rect previous;
        readonly ICaptureMeter meter;
        readonly Timer timer;
        Stitch stack;
        readonly LineOverlay picker;
        readonly IntPtr wheelTarget;
        readonly Point middle;
        ChatLines lines;
        ChatRange range;
        DateTime lastMotion=DateTime.MinValue;
        bool lineCommitted,cancelledByUser;
        int queuedWheel;
        bool awaitingFrame,resumeWheel;
        int noForeground;
        const int MotionInterval=24,QuietInterval=135,SettleMs=96;
        int? pendingLine;
        readonly uint pid;
        readonly Outcome result=new Outcome();
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly TaskCompletionSource<Outcome> finished=new TaskCompletionSource<Outcome>();
        readonly bool requested,skipProvider,directCopy;
        readonly SelectionBatch selected;
        uint clipboardBefore;
        int blocked;
        string alert;
        bool ended,reading,limit,uncertain,hotF8,hotEsc,hotF6;
        DateTime started=Win.UtcNow;
        string msg="";
        DateTime msgUntil=DateTime.MinValue;
        public CaptureSession(Control owner,Rectangle area,bool autoRequested,SelectionBatch selection=null,IntPtr chat=default(IntPtr),
                              Func<ICaptureMeter> toolbar=null,uint? initialClipboard=null,bool providerStalled=false,bool directCopy=false){
            host=owner;this.area=area;this.directCopy=directCopy;
            middle=new Point(area.X+area.Width/2,area.Y+area.Height/2);
            target=Win.Root(middle);pid=Win.Pid(target);
            bool lineMode=chat!=IntPtr.Zero;
            if(lineMode&&(chat!=target||Win.GetForegroundWindow()!=target||!WeChatMenu.IsWeChat(target)||selection!=null))
                throw new InvalidOperationException("请保持同一个微信窗口在前台。");
            if(!lineMode&&toolbar==null)throw new ArgumentException("A manual rectangle needs a toolbar.");
            if(!Win.ValidTarget(area,target)||!Win.GetWindowRect(target,out previous))
                throw new InvalidOperationException(lineMode?"消息区被遮挡，请移开悬浮窗口。":"请在同一个聊天窗口内框选，去掉边缘和悬浮窗口。");
            if(!lineMode)stack=new Stitch(Win.Capture(area));
            selected=selection;requested=autoRequested&&selected==null;
            skipProvider=providerStalled&&lineMode&&toolbar==null;
            if(selected!=null)selected.Bind(result);
            clipboardBefore=initialClipboard??Win.GetClipboardSequenceNumber();
            meter=toolbar==null?null:toolbar();
            if(lineMode){
                picker=new LineOverlay(area);
                wheelTarget=Win.WindowFromPoint(middle);
                picker.Confirm+=MarkLine;
                picker.Cancel+=()=>Handle(false);
                picker.ScrollChat+=Wheel;
                if(meter!=null)meter.End+=keep=>{
                    if(!keep){Handle(false);return;}
                    if(reading||ended)return;
                    lines=null;stack=null;alert=null;uncertain=false;queuedWheel=0;pendingLine=null;awaitingFrame=false;picker.Coasting(false);
                    msgUntil=DateTime.MinValue;
                    picker.Present(null,false);RefreshStatus();
                };
            }else meter.End+=Handle;
            timer=new Timer{Interval=105};timer.Tick+=(s,e)=>Tick();
        }
        public Task<Outcome> Run(){
            hotF8=picker==null&&Win.RegisterHotKey(host.Handle,410,0x4000,(uint)Keys.F8);
            hotEsc=Win.RegisterHotKey(host.Handle,411,0x4000,(uint)Keys.Escape);
            hotF6=picker==null&&selected==null&&Win.RegisterHotKey(host.Handle,412,0x4000,(uint)Keys.F6);
            if(meter!=null)meter.Show();
            if(picker!=null)picker.Present(null,false);
            RefreshStatus();timer.Start();
            return finished.Task;
        }
        public void HotKey(int key){
            if(ended)return;
            if(key==410&&hotF8)Handle(true);
            if(key==411&&hotEsc)Handle(false);
            if(key==412&&hotF6&&!reading){
                uint s=Win.GetClipboardSequenceNumber();
                try{
                    int n=s==clipboardBefore?0:FilesIn.FromClipboard(result.Files,0,s,false,null,true);
                    clipboardBefore=s;
                    ShowHint(n>0?"已收下 "+n+" 份候选，结束后核对":"请先复制新的图片或文件，或结束后拖入文件");
                }catch{ShowHint("剪贴板暂不可用，稍后按 F6 重试");}
            }
        }
        void ShowHint(string message){msg=message;msgUntil=Win.UtcNow.AddSeconds(2.6);RefreshStatus();}
        void RefreshStatus(){
            if(ended)return;
            if(meter==null){
                if(!reading)picker.Hint(alert!=null?(alert.Contains("上限")?"已达上限，请回滚":"未接上，请回滚"):
                    Win.UtcNow<msgUntil?msg:null);
                return;
            }
            if(picker!=null&&!reading){
                string start=lines==null?"":lines.StartInView<0?"起点在上方":lines.StartInView>area.Height?"起点在下方":"已定起点";
                string help=lines==null?"单击第一条消息边缘，标记起点":start+" · 滚动后单击终点";
                if(Win.UtcNow<msgUntil)help=msg;
                meter.UpdateInfo(alert??help,alert!=null);
                return;
            }
            string kind=requested?"滚动后 F8 取件":"向上或向下滚动";
            string line=string.Format("{0}　{1} px　附件 {2}",kind,stack.Height,result.Files.Count);
            if(selected!=null)line=stack.Height+" px　已锁定 "+selected.Count+" 份附件　F8 合并长图";
            if(hotF6)line+="　F6 补入";
            if(!hotEsc||!hotF8)line="快捷键冲突，请用右侧按钮完成或取消";
            if(Win.UtcNow<msgUntil)line=msg;
            if(reading)line="回看聊天取件中，Esc 停止取件";
            if(!string.IsNullOrEmpty(alert))line=alert;
            meter.UpdateInfo(line,!String.IsNullOrEmpty(alert));
        }
        bool SameGeometry(){
            Win.Rect now;
            return Win.GetWindowRect(target,out now)&&now.left==previous.left&&now.right==previous.right&&now.top==previous.top&&now.bottom==previous.bottom;
        }
        bool TargetUnchanged(){
            return SameGeometry()&&Win.ValidTarget(area,target);
        }
        // All acquisition is synchronous on the UI thread while the guide
        // surface is hidden. A line, its label and the input shield may
        // never become part of either the stitch or the exported pixels.
        Frame ReadPane(){
            picker.Hide();
            try{Win.DwmFlush();}catch{}
            EnsurePane();
            var frame=picker.ReadClean(stack==null?null:stack.Last);
            EnsurePane();
            return frame;
        }
        void EnsurePane(){
            if(Win.Pid(target)!=pid||Win.GetForegroundWindow()!=target||!TargetUnchanged())
                throw new InvalidOperationException("聊天窗口已切换、移动或被遮挡，本次选择已取消。");
        }
        void AbortLines(string reason){
            if(ended)return;
            timer.Stop();CloseMeter();
            finished.TrySetException(new InvalidOperationException(reason));
        }
        void Advance(Frame frame){
            // One alignment per frame. When a gap is open, compare against
            // the last accepted frame, not a screen known to be unrelated.
            var status=lines.Move(frame).Status;
            if(status!=Quality.Same)lastMotion=Win.UtcNow;
            uncertain=lines!=null&&!lines.Connected;
            alert=!uncertain?null:status==Quality.Limit?"到达长度上限，请回滚或分段选择":"未接上，请往回滚动或重选起点";
        }
        // Relay the first detent in the input handler. Limit only the travel
        // between two observations, so a fast burst cannot skip a whole page.
        void Wheel(int delta){
            if(ended||reading||pendingLine.HasValue||delta==0)return;
            // Some input clients activate the guide before delivering a wheel
            // event. Release only our own guide. Win.Scroll still requires
            // the original WeChat window to have regained the foreground.
            if(queuedWheel!=0&&Math.Sign(queuedWheel)!=Math.Sign(delta))queuedWheel=0;
            queuedWheel=Math.Max(-960,Math.Min(960,queuedWheel+delta));
            lastMotion=Win.UtcNow;
            picker.Coasting(true);
            var foreground=Win.GetForegroundWindow();
            if(picker.ReceivingInput(foreground)||foreground==IntPtr.Zero){
                resumeWheel=true;
                picker.Hide();
            }else if(!awaitingFrame||lines==null)Forward();
            if(!ended&&timer.Interval!=MotionInterval)timer.Interval=MotionInterval;
        }
        void Forward(){
            int delta=lines==null?queuedWheel:Math.Max(-120,Math.Min(120,queuedWheel));
            if(delta==0)return;
            if(!SameGeometry()||Win.Pid(target)!=pid||!Win.Scroll(target,wheelTarget,middle,delta)){
                AbortLines("微信消息区已发生变化，已停止滚动。");return;
            }
            queuedWheel-=delta;awaitingFrame=lines!=null;
            lastMotion=Win.UtcNow;
        }
        void LineTick(){
            try{
                var foreground=Win.GetForegroundWindow();
                if(picker.ReceivingInput(foreground))return;
                // Windows briefly reports a null foreground during activation.
                // Do not read pixels or relay input in that interval.
                if(foreground==IntPtr.Zero&&noForeground++<3)return;
                noForeground=0;
                if(foreground!=target||Win.Pid(target)!=pid||!SameGeometry()){
                    AbortLines("已离开原微信窗口或窗口已移动，本次选择已取消。");return;
                }
                if(resumeWheel){
                    resumeWheel=false;
                    EnsurePane();
                    picker.Present(lines,uncertain);
                    if(!awaitingFrame||lines==null){Forward();return;}
                }
                if(pendingLine.HasValue&&(Win.UtcNow-lastMotion).TotalMilliseconds<SettleMs)return;
                // Before the first mark we have nothing to stitch. Native
                // scrolling (including a touchpad) stays completely live.
                if(lines!=null){
                    if(!pendingLine.HasValue&&!awaitingFrame&&!uncertain&&timer.Interval==QuietInterval&&
                       !picker.Changed(stack.Last)){
                        RefreshStatus();return;
                    }
                    var frame=ReadPane();
                    awaitingFrame=false;
                    if(!pendingLine.HasValue)picker.Present(lines,uncertain);
                    Advance(frame);
                    if(pendingLine.HasValue){
                        if(CommitWhenStill())return;
                        picker.Present(lines,uncertain);
                    }
                    if(queuedWheel!=0)Forward();
                    if(ended)return;
                    picker.Guides(lines,uncertain);
                }
                bool moving=(Win.UtcNow-lastMotion).TotalMilliseconds<SettleMs;
                picker.Coasting(moving&&!uncertain&&!pendingLine.HasValue);
                int interval=moving&&(!uncertain||queuedWheel!=0)?MotionInterval:QuietInterval;
                if(timer.Interval!=interval)timer.Interval=interval;
                RefreshStatus();
            }catch(InvalidOperationException ex){AbortLines(ex.Message);}
            catch{AbortLines("消息区暂时不可用，请重新选择。");}
        }
        bool CommitWhenStill(){
            if(!pendingLine.HasValue)return false;
            if(uncertain){pendingLine=null;msgUntil=DateTime.MinValue;return false;}
            if((Win.UtcNow-lastMotion).TotalMilliseconds<SettleMs){
                timer.Interval=50;if(meter!=null)ShowHint("正在确认横线位置…");
                return false;
            }
            int held=pendingLine.Value;pendingLine=null;
            if(!lines.SelectPosition(held,out range))
                throw new InvalidOperationException("无法确认横线位置，请重新选段。");
            lineCommitted=true;Handle(true);return true;
        }
        void MarkLine(int at){
            if(ended||reading||lineCommitted||pendingLine.HasValue)return;
            timer.Stop();
            try{
                // The live viewport, rather than a previous timer snapshot,
                // defines what was under the line when the user clicked.
                queuedWheel=0;awaitingFrame=false;
                picker.Coasting(false);
                var frame=ReadPane();
                if(lines==null){
                    lines=new ChatLines(frame,at);stack=lines.Pages;
                    msgUntil=DateTime.MinValue;
                    timer.Interval=MotionInterval;
                }else{
                    Advance(frame);
                    if(lines.Select(at,out range))pendingLine=stack.Position+at;
                    else if(lines.Connected)ShowHint("两条线太近，请选在另一条消息边缘。");
                }
                if(CommitWhenStill())return;
                picker.Present(lines,uncertain);
                RefreshStatus();timer.Start();
            }catch(InvalidOperationException ex){AbortLines(ex.Message);}
            catch{AbortLines("横线定位失败，请重新选择。");}
        }
        void Tick(){
            if(ended)return;
            if((Win.UtcNow-started).TotalMinutes>=5){if(picker!=null&&!reading)AbortLines("本次选段已超过 5 分钟，请重新选择。");else Handle(false);return;}
            if(reading){RefreshStatus();return;}
            if(picker!=null){LineTick();return;}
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
                    var plan=new Walk(stack,pixels,range);
                    dest.ExpectedClipboard=clipboardBefore;
                    var ui=new WeChatMenu(target,area,previous,plan,dest,ct,text=>{
                        if(meter!=null&&!ct.IsCancellationRequested&&!host.IsDisposed)host.BeginInvoke((Action)(()=>{
                            if(!ended&&reading)meter.UpdateInfo(text,false);
                        }));
                    });
                    ui.Collect(skipProvider&&ChatPane.LookupActive);
                    done.TrySetResult("");
                }catch(OperationCanceledException){done.TrySetResult("已停止取件，保留已取得的材料。");}
                catch(InvalidOperationException e){done.TrySetResult(e.Message.Length<70?e.Message:"当前微信窗口未提供可用的附件菜单。");}
                catch{done.TrySetResult("微信取件中断，请检查缺少的原件。");}
            }){IsBackground=true,Name="SuiFu visible attachment retrieval"};
            Win.StartWorker(worker);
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
            if(reading){if(!keep){cancelledByUser=true;stop.Cancel();meter?.UpdateInfo("正在停止取件，保留长截图…",false);}return;}
            timer.Stop();
            if(!keep){CloseMeter();finished.TrySetResult(null);return;}
            reading=true;
            try{
                var reasons=new List<string>();
                if(picker==null&&!limit){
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
                if(picker==null)range=new ChatRange(0,stack.Height);
                else if(!lineCommitted||uncertain)throw new InvalidOperationException("请先确定起点和终点。");
                int[] pixels=stack.Finish();
                int[] crop=range.Crop(pixels,stack.Width);
                byte[] bytes=Win.Png(stack.Width,range.Height,crop);
                if(!directCopy&&bytes.Length>Formats.ImagesMax)throw new InvalidOperationException("长图超过 20 MB，请分段截取。");
                Outcome export=result;
                if(selected!=null){
                    var reason=selected.Check(result,target,Win.Pid(target),Win.GetClipboardSequenceNumber(),WeChatMenu.IsWeChat(target));
                    if(reason.Length>0)reasons.Add(reason);
                    export.CheckedAll=reasons.Count==0;
                }else if(requested&&WeChatMenu.IsWeChat(target)&&!uncertain){
                    meter?.Retrieving();
                    Collecting?.Invoke();
                    var working=new Outcome{AllowScreenshotOnly=meter==null&&picker!=null,DirectCopy=directCopy};
                    working.Files.AddRange(result.Files);
                    string status=await Collect(working,pixels);
                    if(status==null)reasons.Add("微信取件超时，已保留聊天截图和手动补入的文件。");
                    else{
                        export=working;
                        if(status.Length>0)reasons.Add(status);
                        if(export.Seen.Overflow)reasons.Add("附件消息过多，请分段截图。");
                        if(export.Seen.Rows.Count==0&&picker==null)reasons.Add("未读到微信附件控件，请对照截图核查。");
                        int missing=export.Seen.Rows.FindAll(x=>x.issue!=null).Count;
                        if(missing>0)reasons.Add("有 "+missing+" 处附件需要核对。");
                    }
                }else if(requested&&!uncertain)reasons.Add("未检测到 Windows 微信，可拖入原件匹配。");
                if(cancelledByUser&&meter==null){CloseMeter();finished.TrySetResult(null);return;}
                export.Top=0;export.LineMode=picker!=null;
                if(export.LineMode&&!requested&&selected==null)reasons.Add("已按两条横线截取。未启用回看取件，可自行粘贴附件。");
                if(requested&&export.ExpectedClipboard.HasValue&&Win.GetClipboardSequenceNumber()!=export.ExpectedClipboard.Value)
                    reasons.Add("剪贴板已更新，未整批复制。");
                export.Frames=stack.Count;export.Width=stack.Width;export.Height=range.Height;
                export.Warning=reasons.Count>0;
                export.Notice=String.Join(" ",reasons);
                export.ClipboardEnd=selected==null?(export.ExpectedClipboard??clipboardBefore):selected.Sequence;
                if(meter==null&&selected==null&&export.Files.Count>0)export.ChatPixels=crop;
                export.Files.Insert(0,new Asset("聊天截图.png",bytes));
                CloseMeter();
                finished.TrySetResult(export);
            }catch(Exception e){CloseMeter();finished.TrySetException(e);}
        }
        void CloseMeter(){
            ended=true;stop.Cancel();Unregister();if(picker!=null)picker.Hide();meter?.Hide();
        }
        void Unregister(){
            if(hotF8)Win.UnregisterHotKey(host.Handle,410);
            if(hotEsc)Win.UnregisterHotKey(host.Handle,411);
            if(hotF6)Win.UnregisterHotKey(host.Handle,412);
            hotF8=hotEsc=hotF6=false;
        }
        public void Dispose(){
            if(!ended)Handle(false);
            Unregister();timer.Dispose();meter?.Dispose();if(picker!=null)picker.Dispose();
            // A timed-out accessibility provider can still be returning.
        }
    }
}
