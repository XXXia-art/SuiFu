using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace SuiFu {
    // Only inspect visible List controls on the front WeChat window. Never
    // infer the chat width from the width of a bubble or the application.
    internal static class ChatPane {
        static readonly string[] Names={"消息","訊息","Messages","消息列表","訊息列表","Message list"};
        static readonly string[] Rows={"mmui::ChatTextItemView","mmui::ChatImageItemView",
            "mmui::ChatVideoItemView","mmui::ChatVoiceItemView","mmui::ChatBubbleItemView",
            "mmui::ChatFileItemView","mmui::ChatBubbleReferItemView"};
        static bool Identified(AutomationElement list,uint pid){
            var name=(list.Current.Name??"").Trim();
            if(Names.Contains(name,StringComparer.OrdinalIgnoreCase))return true;
            // Some accessibility providers omit the list name. Require a
            // known message class inside that exact unlabelled list.
            if(name.Length!=0)return false;
            var known=new OrCondition(Rows.Select(c=>(Condition)new PropertyCondition(AutomationElement.ClassNameProperty,c)).ToArray());
            foreach(AutomationElement row in list.FindAll(TreeScope.Descendants,known)){
                if(row.Current.ProcessId==(int)pid&&!row.Current.IsOffscreen)return true;
            }
            return false;
        }
        internal static Rectangle Detect(IntPtr target,Rectangle frame,Rectangle display,Point pointer){
            uint pid=Win.Pid(target);
            if(pid==0||Win.GetForegroundWindow()!=target||!WeChatMenu.IsWeChat(target))
                throw new InvalidOperationException("请将 Windows 微信聊天窗口切到前台，再按 Ctrl + Alt + L。");
            var root=AutomationElement.FromHandle(target);
            var lists=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.List));
            var candidates=new List<Rectangle>();
            foreach(AutomationElement list in lists){
                var c=list.Current;
                if(c.ProcessId!=(int)pid||c.IsOffscreen)continue;
                var r=c.BoundingRectangle;
                if(r.IsEmpty||r.Width<180||r.Height<150)continue;
                var b=Rectangle.FromLTRB((int)Math.Ceiling((double)r.Left),(int)Math.Ceiling((double)r.Top),
                                            (int)Math.Floor((double)r.Right),(int)Math.Floor((double)r.Bottom));
                if(b.Width<180||b.Height<150||b.Width>12000||b.Height>28000||
                   (long)b.Width*b.Height>40000000||!frame.Contains(b)||!display.Contains(b)||
                   b==frame||!Identified(list,pid))continue;
                if(!candidates.Contains(b))candidates.Add(b);
            }
            if(candidates.Count>1)candidates=candidates.FindAll(b=>b.Contains(pointer));
            if(candidates.Count!=1)
                throw new InvalidOperationException("未能确定唯一的微信消息区。请打开聊天，将消息区完整放在一块屏幕上，鼠标指向对话后重试。");
            if(Win.GetForegroundWindow()!=target||Win.Pid(target)!=pid)
                throw new InvalidOperationException("微信窗口已切换，本次选择已停止。");
            return candidates[0];
        }
        // Slow or unresponsive accessibility providers must not block the UI.
        public static async Task<Rectangle> Locate(IntPtr target,Rectangle window,Rectangle display,Point pointer){
            var job=Task.Run(()=>Detect(target,window,display,pointer));
            if(await Task.WhenAny(job,Task.Delay(4000))!=job)
                throw new InvalidOperationException("读取微信消息区超时。请确认微信已响应，再试一次。");
            try{return await job;}
            catch(InvalidOperationException){throw;}
            catch{throw new InvalidOperationException("无法读取微信消息区。请确认微信版本支持可访问性控件。");}
        }
    }
}
