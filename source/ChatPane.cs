using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace SuiFu {
    internal static class ChatPane {
        const string ChatId="chat_message_list",ChatClass="mmui::ChatMsgListView";
        static readonly string[] Names={"消息","訊息","Messages","消息列表","訊息列表","Message list","Message List View"};
        static readonly string[] OtherLists={"会话","會話","聊天记录","聊天記錄","联系人","聯絡人","通讯录","搜索结果","文件",
            "Chats","Conversations","Chat history","Contacts","Search results","Files"};
        static readonly string[] Rows={"mmui::ChatTextItemView","mmui::ChatImageItemView",
            "mmui::ChatVideoItemView","mmui::ChatVoiceItemView","mmui::ChatBubbleItemView",
            "mmui::ChatFileItemView","mmui::ChatBubbleReferItemView"};
        internal static Condition MessageRows(){
            return new OrCondition(Rows.Select(c=>(Condition)new PropertyCondition(AutomationElement.ClassNameProperty,c)).ToArray());
        }
        internal static bool KnownRow(string name){return Array.IndexOf(Rows,name)>=0;}
        // Some providers expose standard ListItems instead of the mmui row
        // classes. Bind them to a named message list in the same physical
        // pane, never the contacts, search results or arbitrary named text.
        internal static bool InMessageList(AutomationElement row,Rectangle pane,uint pid){
            var node=row;
            for(int level=0;level<5;level++){
                node=TreeWalker.RawViewWalker.GetParent(node);
                if(node==null)return false;
                var info=node.Current;
                if(info.ProcessId!=(int)pid||info.IsOffscreen||KnownRow(info.ClassName)||
                   info.ControlType==ControlType.ListItem)return false;
                if(info.ControlType!=ControlType.List&&info.AutomationId!=ChatId&&info.ClassName!=ChatClass)continue;
                var name=(info.Name??"").Trim();
                if(OtherLists.Contains(name,StringComparer.OrdinalIgnoreCase))return false;
                if(info.AutomationId!=ChatId&&info.ClassName!=ChatClass&&!Names.Contains(name,StringComparer.OrdinalIgnoreCase))return false;
                var r=info.BoundingRectangle;
                return !r.IsEmpty&&Math.Abs(r.Left-pane.Left)<=18&&Math.Abs(r.Right-pane.Right)<=18&&
                    Math.Abs(r.Top-pane.Top)<=12&&Math.Abs(r.Bottom-pane.Bottom)<=12;
            }
            return false;
        }
        static bool Identified(AutomationElement list,uint pid){
            var c=list.Current;
            var name=(c.Name??"").Trim();
            if(OtherLists.Contains(name,StringComparer.OrdinalIgnoreCase))return false;
            if(c.AutomationId==ChatId||c.ClassName==ChatClass)return true;
            if(c.ControlType!=ControlType.List)return false;
            if(Names.Contains(name,StringComparer.OrdinalIgnoreCase))return true;
            // Do not equate every list with a chat. An unlabelled or differently
            // localised list needs an actual message row owned by this process.
            foreach(AutomationElement row in list.FindAll(TreeScope.Descendants,MessageRows())){
                if(row.Current.ProcessId==(int)pid&&!row.Current.IsOffscreen)return true;
            }
            return false;
        }
        static uint CheckWindow(IntPtr target,uint expected=0){
            var pid=Win.Pid(target);
            if(pid==0||Win.GetForegroundWindow()!=target||!WeChatMenu.IsWeChat(target)||expected!=0&&expected!=pid)
                throw new PaneError("请保持原微信聊天在前台");
            return pid;
        }
        sealed class PaneError:InvalidOperationException {
            public PaneError(string message):base(message){}
        }
        static void Consider(AutomationElement el,List<Rectangle> found,uint pid,Rectangle frame,Rectangle display){
            var c=el.Current;
            if(c.ProcessId!=(int)pid||c.IsOffscreen)return;
            if(c.ControlType!=ControlType.List&&c.AutomationId!=ChatId&&c.ClassName!=ChatClass)return;
            var r=c.BoundingRectangle;
            if(r.IsEmpty||r.Width<180||r.Height<150||r.Width>12000||r.Height>28000)return;
            var b=Rectangle.FromLTRB((int)Math.Ceiling((double)r.Left),(int)Math.Ceiling((double)r.Top),
                                     (int)Math.Floor((double)r.Right),(int)Math.Floor((double)r.Bottom));
            if(b.Width<180||b.Height<150||(long)b.Width*b.Height>40000000||!frame.Contains(b)||
               !display.Contains(b)||b==frame||found.Contains(b)||!Identified(el,pid))return;
            found.Add(b);
        }
        internal static Rectangle Detect(IntPtr target,Rectangle frame,Rectangle display,Point pointer){
            var pid=CheckWindow(target);
            var root=AutomationElement.FromHandle(target);
            var candidates=new List<Rectangle>();
            var filter=new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.List),
                new PropertyCondition(AutomationElement.AutomationIdProperty,ChatId),
                new PropertyCondition(AutomationElement.ClassNameProperty,ChatClass));
            foreach(AutomationElement list in root.FindAll(TreeScope.Descendants,filter)){
                try{Consider(list,candidates,pid,frame,display);}
                catch(System.Runtime.InteropServices.COMException){}
                catch(InvalidOperationException){}
            }
            if(candidates.Count==0&&frame.Contains(pointer)&&display.Contains(pointer)&&Win.Root(pointer)==target){
                // Some virtualised controls only exist on the hit-test path.
                var el=AutomationElement.FromPoint(new System.Windows.Point(pointer.X,pointer.Y));
                for(int i=0;el!=null&&i<16;i++){
                    if(el.Current.ProcessId!=(int)pid||Automation.Compare(el,root))break;
                    Consider(el,candidates,pid,frame,display);
                    el=TreeWalker.RawViewWalker.GetParent(el);
                }
            }
            CheckWindow(target,pid);
            if(candidates.Count>1){
                candidates=candidates.FindAll(b=>b.Contains(pointer));
                if(candidates.Count==0)throw new PaneError("有多个消息区，请指向要截取的聊天");
                if(candidates.Count>1)throw new PaneError("多个消息区重叠，请关闭浮窗再试");
            }
            if(candidates.Count!=1)throw new InvalidOperationException("微信没有提供消息列表");
            return candidates[0];
        }
        static Rectangle Visual(IntPtr target,uint pid,Rectangle window,Rectangle display,Point pointer){
            CheckWindow(target,pid);
            var client=Win.ClientArea(target);
            var bounds=Rectangle.Intersect(Rectangle.Intersect(window,display),client);
            if(!bounds.Contains(pointer)||Win.Root(pointer)!=target)
                throw new PaneError("请把鼠标放在微信消息之间");
            if(bounds.Width<240||bounds.Height<220||bounds.Width>12000||
               (long)bounds.Width*bounds.Height>40000000)
                throw new PaneError("请调整微信窗口大小后重试");
            // Maximised windows can extend a few pixels past the display.
            // Never stretch a clipped layout across two monitors.
            if(client.Width-bounds.Width>16||client.Height-bounds.Height>16)
                throw new PaneError("请将微信移到同一屏幕或最大化");
            var interior=Rectangle.Inflate(bounds,-14,-14);
            if(!Win.ValidTarget(interior,target))throw new PaneError("请移开遮挡微信的窗口");
            var image=Win.Capture(bounds);
            CheckWindow(target,pid);
            if(client!=Win.ClientArea(target)||!Win.ValidTarget(interior,target))
                throw new PaneError("微信窗口已移动，请重新选择");
            string why;
            var box=ChatLayout.Find(image,new Point(pointer.X-bounds.Left,pointer.Y-bounds.Top),out why);
            if(box.IsEmpty)throw new PaneError(why);
            box.Offset(bounds.Location);
            if(!bounds.Contains(box)||!Win.ValidTarget(box,target)||Win.ClientArea(target)!=client)
                throw new PaneError("消息区已变化，请重新选择");
            CheckWindow(target,pid);
            return box;
        }
        // Keep at most one slow UIA lookup. A missing provider, an exception or
        // a timeout can use layout. A real overlap or focus change must stop.
        static int probing;
        internal static bool LookupActive{get{return Volatile.Read(ref probing)!=0;}}
        internal struct Located {
            public readonly Rectangle Area;
            public readonly bool FromLayout,TimedOut;
            public Located(Rectangle area,bool visual,bool stalled){
                Area=area;FromLayout=visual;TimedOut=stalled;
            }
        }
        public static async Task<Located> Resolve(IntPtr target,Rectangle window,Rectangle display,Point pointer,
                                                 Func<bool> cancelled=null,Func<Task<Point>> onVisual=null){
            uint pid=CheckWindow(target);
            bool timeout=true;
            if(Interlocked.CompareExchange(ref probing,1,0)==0){
                var job=Task.Run(()=>{
                    try{
                        try{return Detect(target,window,display,pointer);}
                        catch(PaneError){throw;}
                        catch{
                            // Give providers activated by FromPoint one turn to initialise.
                            Thread.Sleep(90);
                            if(cancelled!=null&&cancelled())return Rectangle.Empty;
                            return Detect(target,window,display,pointer);
                        }
                    }catch(PaneError){throw;}
                    catch{return Rectangle.Empty;}
                    finally{Interlocked.Exchange(ref probing,0);}
                });
                if(await Task.WhenAny(job,Task.Delay(1500))==job){
                    timeout=false;
                    var rect=await job;
                    if(!rect.IsEmpty)return new Located(rect,false,false);
                }else{
                    // Observe a late exception without running any follow-up input.
                    Observe(job);
                }
            }
            if(cancelled!=null&&cancelled())throw new OperationCanceledException();
            if(onVisual!=null)pointer=await onVisual();
            if(cancelled!=null&&cancelled())throw new OperationCanceledException();
            var pane=await Task.Run(()=>Visual(target,pid,window,display,pointer));
            return new Located(pane,true,timeout);
        }
        static async void Observe(Task task){try{await task.ConfigureAwait(false);}catch{}}
        public static async Task<Rectangle> Locate(IntPtr target,Rectangle window,Rectangle display,Point pointer){
            return (await Resolve(target,window,display,pointer)).Area;
        }
    }
}
