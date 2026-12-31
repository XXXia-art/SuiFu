using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace SuiFu {
    // Windows-only adapter for WeChat clients that expose an empty MMUI pane.
    // All anchors are measured in the original frozen chat, not on the desktop.
    sealed partial class WeChatMenu {
        List<VisualCards.Card> cards;
        IntPtr rightClickClient;
        [System.Diagnostics.Conditional("SUIFU_TRACE")]
        static void Note(string text){
            System.Diagnostics.Trace.WriteLine(text);
        }
        static Bitmap Crop(Frame frame,Rectangle box) {
            if(box.Width<1||box.Height<1||!new Rectangle(0,0,frame.Width,frame.Height).Contains(box))
                throw new InvalidOperationException("附件卡片不完整。");
            var pixels=new int[box.Width*box.Height];
            for(int y=0;y<box.Height;y++)
                Array.Copy(frame.Pixels,(box.Top+y)*frame.Width+box.Left,pixels,y*box.Width,box.Width);
            var image=new Bitmap(box.Width,box.Height);
            Win.Fill(image,pixels);
            return image;
        }
        // An animation may briefly cross a card after the second click. Each
        // retry must match the original selection, never the preceding retry.
        bool ConfirmCard(Frame frame,Rectangle box){
            if(!walk.Within(box)||!walk.Check(frame))return false;
            if(walk.SamePixels(frame,walk.At,box))return true;
            for(int i=0;i<3;i++){
                Pause(75);Guard();
                frame=Win.Capture(area);
                Guard();
                if(!walk.Check(frame))return false;
                if(walk.SamePixels(frame,walk.At,box))return true;
            }
            // A persistent pointer highlight can cover one edge. The client
            // repaint is proof only, never a source of targets or exports.
            var point=System.Windows.Forms.Cursor.Position;
            point.Offset(-area.X,-area.Y);
            if(!walk.ChangedNearPointer(frame,box,point,(int)Math.Ceiling(52*Win.ScaleAt(area))))return false;
            var rect=box;rect.Offset(area.Location);
            if(!Win.ValidTarget(rect,target))return false;
            var data=Win.ClientPatch(target,rect);
            Guard();
            bool same=walk.PatchMatches(box,data);
            Note("card repaint matched="+same);
            return same&&Win.ValidTarget(rect,target)&&walk.Check(Win.Capture(area));
        }
        Bitmap SelectedCard(Rectangle box){
            var image=new Bitmap(box.Width,box.Height);
            try{Win.Fill(image,walk.Patch(box));return image;}
            catch{image.Dispose();throw;}
        }
        partial void ScanRendered(Frame frame,List<TargetRow> hits,ref bool handled) {
            if(cards==null){
                cards=walk.FindCards(Win.ScaleAt(area));
                Note("cards="+cards.Count);
                if(cards.Count==0)return;
                if(cards.Count>90)throw new InvalidOperationException("附件消息过多，请分段截图。");
                if(cards.Any(c=>c.Split))
                    throw new InvalidOperationException("附件卡片可能被横线切开，请重新选段。");
                foreach(var card in cards){
                    Note((card.File?"document ":"picture ")+card.Box);
                    result.Seen.Partial(card.Box);
                }
            }
            handled=true;
            foreach(var card in cards){
                token.ThrowIfCancellationRequested();
                if(card.Row!=null)continue;
                var box=card.Box;
                box.Offset(0,walk.Span.Top-walk.At);
                if(box.Top<0||box.Bottom>frame.Height)continue;
                if(!ConfirmCard(frame,box))
                    throw new InvalidOperationException("微信卡片与所选画面不一致。");
                string name=null;
                if(card.File&&!result.DirectCopy){
                    // Parse as a label only. A path must come from WeChat's
                    // just-confirmed menu, never from a name shown in chat.
                    var label=new Rectangle(box.X+3,box.Y+2,box.Width*74/100,box.Height-4);
                    try{
                        using(var image=SelectedCard(label)){
                            // Windows OCR may turn the extension separator into
                            // a middle dot at one zoom. Require an actual file
                            // suffix. A single noisy zoom cannot veto two
                            // identical full readings or override a tie.
                            var names=new List<string>();
                            foreach(int zoom in new[]{1,2,3}){
                                token.ThrowIfCancellationRequested();
                                if(image.Width*zoom>3500||image.Height*zoom>3500)break;
                                var candidate=VisualCards.Filename(ScreenText.Read(image,zoom)
                                    .OrderBy(l=>l.Bounds.Top).ThenBy(l=>l.Bounds.Left).Select(l=>l.Text));
                                if(candidate!=null)names.Add(candidate);
                            }
                            name=VisualCards.AgreedName(names);
                        }
                    }catch(OperationCanceledException){throw;}
                    catch(Exception ex){
                        Note("file caption "+ex.GetBaseException().GetType().Name);
                        throw new InvalidOperationException("本机文字识别不可用，请核对原件。");
                    }
                    if(name==null)throw new InvalidOperationException("无法确认文件名，请核对原件。");
                }
                Guard();
                var row=card.Row=result.Seen.Add(card.Box,!card.File,name,result.DirectCopy);
                if(row==null)throw new InvalidOperationException("选中卡片过多。");
                box.Offset(area.Location);
                hits.Add(new TargetRow{item=row,rect=box});
            }
            walk.MarkReadable();
        }
        partial void CheckRenderedPhoto(TargetRow row,Asset photo,ref bool matches) {
            var size=PhotoProof.Dimensions(photo);
            var box=row.rect;box.Offset(-area.X,-area.Y);
            if(!PhotoProof.SameShape(size,box.Size))return;
            byte[] source=Win.PhotoSamples(photo.Bytes,size);
            if(source==null)return;
            using(var view=SelectedCard(box))
            using(var stream=new System.IO.MemoryStream()){
                view.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
                var sample=Win.PhotoSamples(stream.ToArray(),box.Size);
                matches=PhotoProof.SamePreview(source,sample);
            }
            Note("photo shape matched, preview="+matches);
        }

        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int GetClassName(IntPtr hwnd,StringBuilder text,int capacity);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
        delegate bool WindowVisitor(IntPtr hwnd,IntPtr arg);
        [DllImport("user32.dll")]static extern bool EnumThreadWindows(uint thread,WindowVisitor visit,IntPtr arg);
        static string WindowKind(IntPtr h){
            var name=new StringBuilder(160);GetClassName(h,name,name.Capacity);
            return name.ToString();
        }
        Dictionary<IntPtr,Rectangle> NeighborWindows(Point anchor) {
            uint process;
            var thread=Win.GetWindowThreadProcessId(target,out process);
            var result=new Dictionary<IntPtr,Rectangle>();
            if(thread==0||process!=pid)return result;
            EnumThreadWindows(thread,(h,p)=>{
                Win.Rect r;
                if(h!=target&&IsWindowVisible(h)&&Owner(h,pid)&&Win.GetWindowRect(h,out r)){
                    var rect=Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
                    if(rect.Width>=100&&rect.Width<=1200&&rect.Height>=135&&rect.Height<=2100&&
                        Rectangle.Inflate(rect,64,64).Contains(anchor))result[h]=rect;
                }
                return true;
            },IntPtr.Zero);
            return result;
        }
        bool SamePopup(IntPtr menu,Rectangle rect){
            Win.Rect bounds;
            var front=Win.GetForegroundWindow();
            if(menu==target||!Owner(target,pid)||!Owner(menu,pid)||!IsWindowVisible(menu)||
                front!=target&&front!=menu||!Win.GetWindowRect(menu,out bounds)||
                Rectangle.FromLTRB(bounds.left,bounds.top,bounds.right,bounds.bottom)!=rect)return false;
            Win.Rect b;
            return Win.GetWindowRect(target,out b)&&b.left==geometry.left&&b.right==geometry.right&&
                b.top==geometry.top&&b.bottom==geometry.bottom;
        }
        static bool MenuClass(string kind){
            return kind=="mmui::XMenu"||kind=="mmui::XMenuWindow"||kind=="#32768"||
                System.Text.RegularExpressions.Regex.IsMatch(kind,@"^Qt[0-9]{3,7}QWindowToolSaveBits$");
        }
        static bool AtMenu(IntPtr menu,Rectangle box){
            return Win.ValidTarget(box,menu);
        }
        bool SelectCaption(IntPtr menu,Rectangle bounds,Rectangle band,Frame pixels,Point point,out bool repainted){
            repainted=false;
            token.ThrowIfCancellationRequested();CheckClipboard();
            if(!SamePopup(menu,bounds)||!AtMenu(menu,band))return false;
            var now=Win.Capture(band);
            if(!now.Pixels.SequenceEqual(pixels.Pixels)){repainted=true;return false;}
            var child=Win.WindowFromPoint(point);
            if(Win.Root(point)!=menu||!Owner(child,pid)||!ScreenToClient(child,ref point))return false;
            CheckClipboard();token.ThrowIfCancellationRequested();
            if(!SamePopup(menu,bounds)||!AtMenu(menu,band))return false;
            var where=XY(point.X,point.Y);
            return PostMessage(child,0x201,new IntPtr(1),where)&&PostMessage(child,0x202,IntPtr.Zero,where);
        }
        Popup ReadPopup(IntPtr menu,Rectangle bounds,bool image,bool allowRefresh=true){
            // Crop out the translucent shadow and the icon column. Use actual
            // label coordinates, never the ordinal of a menu command.
            double scale=Win.ScaleAt(area);
            int left=(int)Math.Round(54*scale),edge=(int)Math.Round(26*scale);
            var band=Rectangle.FromLTRB(bounds.Left+left,bounds.Top+edge,bounds.Right-edge,bounds.Bottom-edge);
            if(band.Width<68||band.Height<128||!SamePopup(menu,bounds)||!AtMenu(menu,band))return null;
            var snapshot=Win.Capture(band);
            Rectangle c,s=Rectangle.Empty;
            DownloadAction transfer=DownloadAction.None;
            bool verified;
            using(var b=Crop(snapshot,new Rectangle(Point.Empty,band.Size))){
                if(b.Height>1750||b.Width>1750)return null;
                Func<int,int,MenuProof.Caption[]> read=(zoom,contrast)=>{
                    token.ThrowIfCancellationRequested();CheckClipboard();
                    return ScreenText.ReadAdjusted(b,zoom,contrast)
                        .Select(l=>new MenuProof.Caption(l.Text,l.Bounds)).ToArray();
                };
                verified=result.DirectCopy?MenuProof.ReadDirect(read,image,band.Size,scale,out transfer,out c)
                    :MenuProof.Confirm(read(1,150),read(Math.Min(3,3500/Math.Max(b.Width,b.Height)),150),
                        image,band.Size,scale,out c,out s);
            }
            if(!verified||transfer==DownloadAction.Start&&
               !MenuProof.CompleteLine(c,band.Size,scale,(x,y)=>snapshot.Pixels[y*band.Width+x])){
                Note("unconfirmed popup");return null;
            }
            var first=new Point(band.Left+c.Left+c.Width/2,band.Top+c.Top+c.Height/2);
            var second=new Point(band.Left+s.Left+s.Width/2,band.Top+s.Top+s.Height/2);
            return new Popup{handle=menu,transfer=transfer,
                Select=command=>{
                    bool useSave=command==Command.Save;
                    if(useSave&&result.DirectCopy||
                       (command==Command.Download?transfer!=DownloadAction.Start:transfer!=DownloadAction.None))return false;
                    bool repainted;
                    if(SelectCaption(menu,bounds,band,snapshot,useSave?second:first,out repainted))return true;
                    if(!result.DirectCopy||!allowRefresh||!repainted)return false;
                    // A menu animation can finish during OCR. Discard the old
                    // coordinates. Require both passes and the final pixel
                    // comparison again on this exact popup before clicking.
                    Pause(90);CheckClipboard();
                    if(!SamePopup(menu,bounds)||!AtMenu(menu,band))return false;
                    var fresh=ReadPopup(menu,bounds,image,false);
                    return fresh!=null&&fresh.transfer==transfer&&fresh.Select(command);
                },
                Cancel=()=>CloseOwnPopup(menu,bounds)};
        }
        void CloseOwnPopup(IntPtr menu,Rectangle bounds){
            if(SamePopup(menu,bounds)&&MenuClass(WindowKind(menu)))PostMessage(menu,CancelPopup,IntPtr.Zero,IntPtr.Zero);
        }
        partial void OpenRendered(TargetRow row,ref Popup menu){
            var box=row.rect;box.Offset(-area.X,-area.Y);
            if(!walk.Within(box))return;
            var point=new Point(row.rect.Left+row.rect.Width/2,row.rect.Top+row.rect.Height/2);
            var before=NeighborWindows(point);
            // Qt 5 often ignores WM_CONTEXTMENU. Remember a proven route for
            // this child only, just for the duration of the selection.
            var first=Win.WindowFromPoint(point);
            bool qt=result.DirectCopy&&System.Text.RegularExpressions.Regex.IsMatch(WindowKind(first),@"^Qt[0-9]{3,7}QWindowIcon$");
            int start=first!=IntPtr.Zero&&(first==rightClickClient||qt)?1:0;
            for(int attempt=start;attempt<2;attempt++){
                Guard();
                var child=Win.WindowFromPoint(point);
                var now=Win.Capture(area);
                if(child!=first||!Owner(child,pid)||Win.Root(point)!=target)return;
                if(!ConfirmCard(now,box))throw new InvalidOperationException("附件画面已变化，已停止取件。");
                Guard();
                if(Win.WindowFromPoint(point)!=child||Win.Root(point)!=target)return;
                if(attempt==0){
                    if(!PostMessage(child,0x7b,child,XY(point.X,point.Y)))continue;
                }else{
                    var local=point;
                    if(!ScreenToClient(child,ref local))return;
                    var pos=XY(local.X,local.Y);
                    if(!PostMessage(child,0x204,new IntPtr(2),pos)||!PostMessage(child,0x205,IntPtr.Zero,pos))return;
                }
                for(int n=0;n<9;n++){
                    Pause(70);
                    if(!Owner(Win.GetForegroundWindow(),pid))return;
                    var popups=NeighborWindows(point).Where(p=>!before.ContainsKey(p.Key)).ToArray();
                    if(popups.Length==0)continue;
                    foreach(var candidate in popups)Note("new menu kind="+WindowKind(candidate.Key)+" bounds="+candidate.Value);
                    if(popups.Length!=1)return;
                    var entry=popups[0];
                    if(!MenuClass(WindowKind(entry.Key)))return;
                    try{
                        Pause(130);
                        menu=ReadPopup(entry.Key,entry.Value,row.item.image);
                        if(menu!=null&&attempt==1)rightClickClient=child;
                    }finally{
                        if(menu==null)CloseOwnPopup(entry.Key,entry.Value);
                    }
                    return;
                }
                Note("no popup route "+attempt+" child="+WindowKind(child));
            }
        }
    }
}
