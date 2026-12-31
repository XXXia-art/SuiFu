using System;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;

namespace SuiFu {
    // Shortcut: Copy and explicit file downloads in the foreground WeChat.
    // No global clicks, no Enter key, no forwarding or sending commands.
    sealed partial class WeChatMenu {
        readonly IntPtr target;
        readonly Rectangle area;
        readonly uint pid;
        readonly CancellationToken token;
        readonly Win.Rect geometry;
        readonly Walk walk;
        readonly Outcome result;
        readonly Action<string> info;
        readonly HashSet<AttachmentRow> tried=new HashSet<AttachmentRow>();
        public WeChatMenu(IntPtr window, Rectangle region,Win.Rect bounds,Walk plan,Outcome capture,CancellationToken cancel,Action<string> progress) {
            target=window;area=region;geometry=bounds;pid=Win.Pid(window);token=cancel;
            walk=plan;result=capture;info=progress;
        }
        static readonly string[] CopyNames={"复制","复制图片","复制文件","複製","複製圖片","複製檔案","Copy","Copy image","Copy file"};
        static string Compact(string s){return (s??"").Replace("&","").Split('\t')[0].Replace(" (Ctrl+C)","").Replace("(Ctrl+C)","").Trim();}
        static bool Owner(IntPtr h,uint pid){return h!=IntPtr.Zero&&Win.Pid(h)==pid;}
        static Rectangle Box(AutomationElement e){
            var r=e.Current.BoundingRectangle;
            return r.IsEmpty?Rectangle.Empty:Rectangle.Round(new RectangleF((float)r.X,(float)r.Y,(float)r.Width,(float)r.Height));
        }
        static bool AtPoint(AutomationElement row, Point p, uint pid) {
            AutomationElement e=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
            for(int i=0;e!=null&&i<9;i++){
                if(e.Current.ProcessId!=(int)pid)return false;
                if(Automation.Compare(e,row))return true;
                e=TreeWalker.RawViewWalker.GetParent(e);
            }
            return false;
        }
        static Point Inside(Rectangle rect,Rectangle crop,Frame frame){
            // Find a non-background patch inside the bubble, excluding avatars and side margins.
            int left=rect.Left-crop.Left,top=rect.Top-crop.Top;
            int w=rect.Width,h=rect.Height;
            int margin=w>crop.Width*.72?Math.Min(98,(int)(w*.16)):Math.Min(26,w/6);
            int best=0;var pos=Point.Empty;
            for(int y=16;y<h-15;y+=8)for(int x=margin+8;x<w-margin-8;x+=8){
                int score=0;
                for(int j=-12;j<=12;j+=4) {
                    int i=(top+y+j)*frame.Width+left+x;
                    for(int k=-8;k<=8;k+=4){
                        int a=frame.Pixels[i+k],b=frame.Pixels[i+k+3];
                        int d=Math.Abs((a&255)-(b&255))+Math.Abs(((a>>8)&255)-((b>>8)&255));
                        if(d>26)score+=2;
                        if(Math.Abs((a&255)-((a>>16)&255))>35)score++;
                    }
                }
                if(score>best){best=score;pos=new Point(rect.Left+x,rect.Top+y);}
            }
            return best>=4?pos:Point.Empty;
        }
        static bool Fresh(Rectangle area, Point p, Frame old) {
            var r=new Rectangle(p.X-12,p.Y-12,25,25);
            if(!area.Contains(r))return false;
            using(var b=Win.Grab(r)){
                int diff=0;
                for(int y=0;y<25;y+=3)for(int x=0;x<25;x+=3) {
                    int i=(y+r.Y-area.Top)*old.Width+x+r.X-area.Left;
                    if((b.GetPixel(x,y).ToArgb()&0xFFFFFF)!=(old.Pixels[i]&0xFFFFFF))diff++;
                }
                return diff<8;
            }
        }
        bool Foreground(){
            Win.Rect b;
            return !token.IsCancellationRequested&&Win.GetForegroundWindow()==target&&Owner(target,pid)
                &&Win.GetWindowRect(target,out b)&&b.left==geometry.left&&b.top==geometry.top&&b.right==geometry.right&&b.bottom==geometry.bottom;
        }
        void CheckClipboard(){
            if(result.ExpectedClipboard.HasValue&&result.ExpectedClipboard.Value!=Win.GetClipboardSequenceNumber())
                throw new InvalidOperationException("剪贴板已有新内容，已停止取件。");
        }
        void Guard(){
            token.ThrowIfCancellationRequested();
            CheckClipboard();
            if(!Foreground()||!Win.ValidTarget(area,target))throw new InvalidOperationException("聊天窗口切换、移动或被遮挡，已停止取件。");
        }
        static IntPtr XY(int x,int y){return new IntPtr((x&65535)|((y&65535)<<16));}
        internal sealed class TargetRow{
            public AttachmentRow item;
            public AutomationElement element;
            public Rectangle rect;
        }
        partial void ScanRendered(Frame frame,List<TargetRow> hits,ref bool handled);
        bool rendered;
        List<TargetRow> WithoutRows(Frame frame,List<TargetRow> hits){
            Guard();
            if(!walk.Check(Win.Capture(area)))throw new InvalidOperationException("聊天画面已变化，未复制");
            ScanRendered(frame,hits,ref rendered);
            if(!rendered)result.NoProvider=true;
            return hits;
        }
        List<TargetRow> Scan(Frame frame){
            Guard();
            var hits=new List<TargetRow>();bool visible=false,hasRows=false;
            if(rendered)return WithoutRows(frame,hits);
            System.Collections.IEnumerable rows;
            try{
                var root=AutomationElement.FromHandle(target);
                rows=root.FindAll(TreeScope.Descendants,new OrCondition(ChatPane.MessageRows(),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem)));
            }catch(Exception ex)when(result.AllowScreenshotOnly&&walk.Pages==0&&result.Files.Count==0&&
                (ex is System.Runtime.InteropServices.COMException||ex is ElementNotAvailableException||
                 ex is InvalidOperationException||ex is UnauthorizedAccessException)){
                return WithoutRows(frame,hits);
            }
            foreach(AutomationElement row in rows){
                token.ThrowIfCancellationRequested();
                var data=row.Current;
                if(data.ProcessId!=(int)pid||data.IsOffscreen)continue;
                var screen=Box(row);
                var r=Rectangle.Intersect(screen,area);
                if(r.Width<18||r.Height<1)continue;
                string cls=data.ClassName;
                bool generic=!ChatPane.KnownRow(cls);
                if(generic){
                    if(!string.IsNullOrEmpty(cls)&&cls!="ListItem"&&cls!="mmui::ChatItemView"&&cls!="mmui::ChatMsgItemView")continue;
                    if(!ChatPane.InMessageList(row,area,pid))continue;
                    cls="mmui::ChatBubbleReferItemView";
                }
                hasRows=true;
                var local=new Rectangle(r.Left-area.Left,r.Top-area.Top,r.Width,r.Height);
                var loc=new Rectangle(local.Left,walk.At+local.Top,local.Width,local.Height);
                var clipped=walk.Span.InImage(loc,walk.Width);
                if(clipped.Width<18||clipped.Height<1)continue;
                // A one-pixel overlap is still a split attachment. A viewport
                // edge can heal on the next page, but a chosen line cannot.
                if(cls!="mmui::ChatTextItemView"&&
                    (loc.Top<walk.Span.Top&&loc.Bottom>walk.Span.Top||
                     loc.Bottom>walk.Span.Bottom&&loc.Top<walk.Span.Bottom))
                    result.Seen.SplitCard=true;
                if(clipped.Height<8)continue;
                visible=true;
                if(cls=="mmui::ChatTextItemView")continue;
                if(r.Width<65||r.Height<32||r.Top!=screen.Top||r.Bottom!=screen.Bottom||
                   !walk.Within(local)||!walk.SamePixels(frame,walk.At,local)){
                    // Do not read the name of a card beyond the screenshot.
                    if(cls=="mmui::ChatImageItemView"||cls=="mmui::ChatFileItemView"||
                       cls=="mmui::ChatBubbleItemView"||cls=="mmui::ChatBubbleReferItemView"||
                       cls=="mmui::ChatVideoItemView")result.Seen.Partial(clipped);
                    continue;
                }
                bool img=false;string label=null;
                bool voice=cls=="mmui::ChatVoiceItemView";
                string text=voice||result.DirectCopy&&cls=="mmui::ChatFileItemView"?"":data.Name;
                // Generic rows must use a complete media marker or a file
                // card with its own name line. A filename in prose is inert.
                if(generic){
                    text=(text??"").Trim();
                    if(text.Length==0||text.Length>1200)continue;
                    if(text=="[语音]"||text=="[語音]"||text=="[Voice]")voice=true;
                }
                bool video=Formats.VideoMessage(cls,text);
                if(!video&&!voice){
                    if(result.DirectCopy){
                        if(!Formats.DirectMessage(cls,text,generic,out img))continue;
                    }else if(!Formats.Describe(cls,text,out img,out label)||generic&&!img&&!Formats.FileCard(text))continue;
                }
                var item=result.Seen.Add(clipped,img,label,result.DirectCopy);
                if(item==null||tried.Contains(item))continue;
                if(voice){item.voice=true;item.issue="语音消息无法自动取件，如有音频文件可补入";continue;}
                if(video){item.video=true;item.issue="未取到视频文件";}
                if(!result.DirectCopy&&!video&&!img&&(label==null||!Formats.Accepts(label)))continue;
                hits.Add(new TargetRow{item=item,element=row,rect=r});
            }
            // Only the first, untouched screen may select a different provider.
            // Never turn a partial or failed retrieval into screenshot success.
            if(!hasRows&&walk.Pages==0&&result.AllowScreenshotOnly&&result.Files.Count==0){
                return WithoutRows(frame,hits);
            }
            if(visible)walk.MarkReadable();
            return hits.OrderBy(x=>x.rect.Top).ToList();
        }
        void Wheel(){
            Guard();
            var p=new Point(area.Left+area.Width/2,area.Top+area.Height/2);
            var child=Win.WindowFromPoint(p);
            if(Win.Root(p)!=target||!Owner(child,pid)||
               !PostMessage(child,0x020a,new IntPtr(-120*walk.Direction<<16),XY(p.X,p.Y)))
                throw new InvalidOperationException("微信未响应回看请求。");
            Frame last=null;
            for(int i=0;i<15;i++){
                Pause(i==0?190:75);Guard();
                var frame=Win.Capture(area);
                Guard();
                if(last!=null&&Stitch.Match(last,frame).Status==Quality.Same&&!walk.Check(frame)){
                    if(!walk.Move(frame))throw new InvalidOperationException("回看画面与长图不一致，为避免混入其他聊天已停止。");
                    return;
                }
                last=frame;
            }
            throw new InvalidOperationException("未能滚回上一段，可能还有附件没取到。");
        }
        public void Collect(bool providerBusy=false){
            if(!IsWeChat(target))throw new InvalidOperationException("选区不在微信窗口。");
            for(int screen=0;screen<280;screen++){
                Guard();
                var frame=Win.Capture(area);
                if(!walk.Check(frame))throw new InvalidOperationException("聊天内容已变化，已停止取件。");
                // Don't start another UIA scan while the pane lookup is
                // stalled. The frozen selection can still contain usable cards.
                var rows=providerBusy&&result.AllowScreenshotOnly&&screen==0
                    ?WithoutRows(frame,new List<TargetRow>()):Scan(frame);
                if(result.NoProvider)return;
                foreach(var hit in rows){
                    if(!tried.Add(hit.item))continue;
                    if(result.Files.Count>=Formats.CountMax){hit.item.issue="超过本批数量上限";continue;}
                    Guard();
                    if(!walk.Check(Win.Capture(area)))throw new InvalidOperationException("当前聊天已离开截图位置。");
                    info("正在取第 "+tried.Count+" 条附件　·　Esc 停止取件");
                    Take(hit,frame);
                }
                Guard();walk.Visit();
                info("已回看 "+walk.Pages+" 屏　·　取到 "+result.Files.Count+" 份　·　Esc 停止取件");
                if(walk.Done){
                    if(result.Seen.Unresolved!=0)throw new InvalidOperationException("有消息卡片未能完整核对，请检查长图的起点和终点。");
                    if(!walk.AllReadable)throw new InvalidOperationException("部分画面没有可读取的微信控件，请检查附件是否齐全。");
                    result.CheckedAll=true;return;
                }
                Wheel();
            }
            throw new InvalidOperationException("长图过长，未能回看全部内容。");
        }
    }
}
