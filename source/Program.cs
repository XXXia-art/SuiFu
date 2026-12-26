using System;
using System.Windows.Forms;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
[assembly:AssemblyTitle("随附")]
[assembly:AssemblyDescription("随附 · 滚动截图与聊天附件核对")]
[assembly:AssemblyProduct("SuiFu")]
[assembly:AssemblyVersion("0.6.0.0")]
[assembly:AssemblyFileVersion("0.6.0.0")]

namespace SuiFu {
    static class Program {
        [STAThread]
        public static void Main(){
            try{Win.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{try{Win.SetProcessDPIAware();}catch{}}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try{Application.Run(new Home());}
            catch(Exception e){MessageBox.Show("启动失败，请先将压缩包完整解压，并确认 Windows 已安装 .NET Framework 4.8 和 Edge WebView2 运行时。\n"+e.GetType().Name,"随附");}
        }
    }
    sealed class Home:Form {
        const string Origin="https://suifu.invalid/";
        const string Page=Origin+"index.html";
        readonly string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SuiFu");
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=1300000,RecursionLimit=10};
        readonly Packet packet=new Packet();
        readonly WebView2 web;
        bool enabled,active,registered,bulkRegistered,lineRegistered,optIn,disposed,transferring,armedSelection;
        string batch,armedBatch;
        List<Asset> armedFiles;
        Asset armedChat;
        uint armedSeq;
        readonly Timer expiry=new Timer{Interval=120000};
        void Disarm(){expiry.Stop();armedBatch=null;armedFiles=null;armedChat=null;armedSelection=false;}
        List<Asset> inbound;
        string[] copies;
        CaptureSession session;
        public Home(){
            expiry.Tick+=(s,e)=>Disarm();
            Text="随附  ·  聊天与附件";BackColor=Color.FromArgb(243,245,246);AutoScaleMode=AutoScaleMode.None;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition=FormStartPosition.CenterScreen;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize=new Size(Math.Min(760,area.Width),Math.Min(540,area.Height));
            Size=new Size(Math.Min(1260,area.Width-22),Math.Min(940,area.Height-24));
            if(area.Width>=1900)Size=new Size((int)(area.Width*.8),(int)(area.Height*.90));
            web=new WebView2{Dock=DockStyle.Fill};Controls.Add(web);
            Shown+=async(s,e)=>await Init();
            FormClosing+=(s,e)=>{
                disposed=true;Disarm();expiry.Dispose();if(session!=null)session.Handle(false);
                if(registered)Win.UnregisterHotKey(Handle,409);
                if(bulkRegistered)Win.UnregisterHotKey(Handle,413);
                if(lineRegistered)Win.UnregisterHotKey(Handle,414);
                packet.Clear();inbound=null;
            };
        }
        async Task Init(){
            try{
                CoreWebView2Environment.SetLoaderDllFolderPath(AppDomain.CurrentDomain.BaseDirectory);
                var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(home,"WebView2"));
                await web.EnsureCoreWebView2Async(environment);
                if(disposed)return;
                var c=web.CoreWebView2;
                c.Settings.AreDevToolsEnabled=false;c.Settings.AreHostObjectsAllowed=false;
                c.Settings.IsWebMessageEnabled=true;c.Settings.IsStatusBarEnabled=false;
                c.Settings.AreBrowserAcceleratorKeysEnabled=false;
                c.Settings.AreDefaultContextMenusEnabled=false;
                c.Settings.IsPasswordAutosaveEnabled=false;c.Settings.IsGeneralAutofillEnabled=false;
                c.NavigationStarting+=(s,e)=>{if(e.Uri!=Page)e.Cancel=true;};
                c.NewWindowRequested+=(s,e)=>e.Handled=true;
                c.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                c.AddWebResourceRequestedFilter("https://*",CoreWebView2WebResourceContext.All);
                c.AddWebResourceRequestedFilter("http://*",CoreWebView2WebResourceContext.All);
                c.WebResourceRequested+=(s,e)=>{
                    Stream body=null;string mime="application/octet-stream";
                    if(e.Request.Uri==Page&&e.ResourceContext==CoreWebView2WebResourceContext.Document){
                        body=Assembly.GetExecutingAssembly().GetManifestResourceStream("Page");
                        mime="text/html; charset=utf-8";
                    }else if(inbound!=null&&batch!=null&&e.Request.Uri.StartsWith(Origin+batch+"/",StringComparison.Ordinal)){
                        int i;
                        if(int.TryParse(e.Request.Uri.Substring(Origin.Length+batch.Length+1),out i)&&i>=0&&i<inbound.Count)body=new MemoryStream(inbound[i].Bytes,false);
                    }
                    e.Response=environment.CreateWebResourceResponse(body??Stream.Null,body!=null?200:404,body!=null?"OK":"Not Found","Content-Type: "+mime+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
                };
                c.WebMessageReceived+=(s,e)=>{
                    if(disposed||e.Source!=Page)return;
                    try{Receive(json.Deserialize<Dictionary<string,object>>(e.WebMessageAsJson));}
                    catch(Exception){packet.Clear();Send(new {type="error",message="文件未能备好，请检查格式和大小，重新勾选后再试。"});}
                };
                c.NavigationCompleted+=(s,e)=>{
                    if(!e.IsSuccess&&!disposed)MessageBox.Show("本地页面加载失败，请关闭后重试。","随附");
                };
                registered=Win.RegisterHotKey(Handle,409,0x4003,(uint)Keys.X);
                bulkRegistered=Win.RegisterHotKey(Handle,413,0x4003,(uint)Keys.B);
                lineRegistered=Win.RegisterHotKey(Handle,414,0x4003,(uint)Keys.L);
                c.Navigate(Page);
            }catch(Exception ex){
                if(disposed)return;
                MessageBox.Show("无法启动界面。请把压缩包完整解压，并检查 Microsoft Edge WebView2 Runtime。你也可以直接打开包内的离线网页版。\n\n"+ex.GetType().Name+"  0x"+ex.HResult.ToString("X"),"随附",MessageBoxButtons.OK,MessageBoxIcon.Information);
                Close();
            }
        }
        void Send(object value){
            if(!disposed&&web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsJson(json.Serialize(value));
        }
        void Receive(Dictionary<string,object> d){
            string cmd=(string)d["cmd"];
            if(cmd=="hello"){enabled=true;Send(new {type="hello",hot=registered,bulkHot=bulkRegistered,lineHot=lineRegistered});return;}
            if(cmd=="outbox"){
                BeginInvoke((Action)(()=>{
                    try{
                        var folder=Path.Combine(home,"Outbox");
                        Directory.CreateDirectory(folder);
                        ShowFolder(folder);
                    }catch{ Send(new {type="tip",message="请在资源管理器打开 %LOCALAPPDATA%\\SuiFu\\Outbox。"}); }
                }));
                return;
            }
            if(cmd=="option"){optIn=(bool)d["on"];if(!optIn&&!armedSelection)Disarm();return;}
            if(cmd=="appendSelection"){
                int request=(int)d["request"];
                if(!enabled||active||transferring||inbound!=null){
                    Send(new {type="append",request,error="正在读取上一批材料，请稍后再试。"});return;
                }
                Disarm();
                try{
                    var imported=new Outcome();
                    FilesIn.Selected(IntPtr.Zero).Bind(imported);
                    batch=Guid.NewGuid().ToString("N");inbound=imported.Files;
                    Send(new {type="append",request,id=batch,items=inbound.Select(f=>f.Name).ToArray()});
                }catch(InvalidOperationException ex){
                    Send(new {type="append",request,error=ex.Message});
                }catch(Exception){
                    Send(new {type="append",request,error="本批文件读取失败，请重新多选复制。"});
                }
                return;
            }
            if(cmd=="capture"||cmd=="captureSelection"||cmd=="captureLines"){
                if(enabled&&!active&&!transferring)BeginInvoke((Action)(()=>CaptureNow(cmd=="captureSelection",cmd=="captureLines")));return;
            }
            if(cmd=="received"){
                if((string)d["id"]==batch){batch=null;inbound=null;}return;
            }
            if(cmd=="disarm"){if((string)d["id"]==armedBatch)Disarm();return;}
            if(cmd=="invalidate"){packet.Clear();copies=null;return;}
            if(cmd=="begin"){
                copies=null;packet.Begin((string)d["key"],(int)d["count"]);return;
            }
            string key=(string)d["key"];
            if(key!=packet.Key)return;
            if(cmd=="item"){packet.BeginFile((string)d["name"],(int)d["size"]);return;}
            if(cmd=="bytes"){packet.Add(Convert.FromBase64String((string)d["chunk"]));return;}
            if(cmd=="seal"){packet.Seal();Send(new {type="ready",key=key,count=packet.Count});return;}
            if(cmd=="autoCopy"&&packet.Ready&&!active&&!transferring){
                string id=(string)d["id"];
                if(id==null||id!=armedBatch||(!optIn&&!armedSelection)){Send(new {type="autoResult",key,ok=false,message="自动复制已失效，请核对后点「全部复制」。"});return;}
                bool valid=armedChat!=null?packet.MatchesSingleChat(armedChat):packet.MatchesCapture(armedFiles);
                var expected=armedSeq;
                Disarm();
                if(!valid){Send(new {type="autoResult",key,ok=false,message="材料已变更，请核对后点「全部复制」。"});return;}
                BeginInvoke((Action)(()=>Publish("autoCopy",key,expected)));return;
            }
            if(packet.Ready&&!active&&!transferring&&(cmd=="copy"||cmd=="drag"||cmd=="folder")){
                Disarm();BeginInvoke((Action)(()=>Publish(cmd,key)));
            }
        }
        static void ShowFolder(string path) {
            Process.Start(new ProcessStartInfo{FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),Arguments="\""+path+"\"",UseShellExecute=false});
        }
        void Publish(string cmd,string key,uint expected=0) {
            if(disposed||active||transferring||!packet.Ready||key!=packet.Key)return;
            transferring=true;
            try{
                if(cmd=="drag"&&(Control.MouseButtons&MouseButtons.Left)==0){Send(new {type="tip",message="请按住拖出按钮，移动鼠标到目标窗口再松开。"});return;}
                if(cmd=="autoCopy"&&Win.GetClipboardSequenceNumber()!=expected){
                    Send(new {type="autoResult",key,ok=false,message="剪贴板已有新内容，已保留。请点「全部复制」。"});return;
                }
                if(copies==null||!copies.All(File.Exists))copies=packet.Publish(Path.Combine(home,"Outbox"));
                if(cmd=="copy"||cmd=="autoCopy"){
                    if(cmd=="autoCopy"&&Win.GetClipboardSequenceNumber()!=expected){
                        Send(new {type="autoResult",key,ok=false,message="剪贴板已有新内容，请点「全部复制」。"});return;
                    }
                    var paths=new System.Collections.Specialized.StringCollection();paths.AddRange(copies);
                    Clipboard.SetFileDropList(paths);
                    bool same=Clipboard.GetFileDropList().Cast<string>().SequenceEqual(copies,StringComparer.OrdinalIgnoreCase);
                    if(cmd=="autoCopy"){
                        Send(new {type="autoResult",key,ok=same,message=same?
                            (copies.Length==1?"已复制选中段落的长图。没有识别到附件，请核对后在 AI 输入框按 Ctrl + V。":
                            "已复制长图和 "+(copies.Length-1)+" 份附件。到 AI 输入框按 Ctrl + V，检查 "+copies.Length+" 份文件后发送。"):
                            "剪贴板未能验证，请改用「按住拖出」。"});return;
                    }
                    Send(new {type=same?"copied":"tip",key,message=same?"已将 "+copies.Length+" 份文件复制到剪贴板。到 GPT 按 Ctrl + V，核对数量后发送。若遗漏，请用拖出。":"剪贴板未能验证，请改用拖出。"});
                }else if(cmd=="folder"){
                    string path=Path.GetDirectoryName(copies[0]);
                    ShowFolder(path);
                    Send(new {type="tip",message="已打开本次文件夹，按 Ctrl + A 选中全部文件，再一起拖进目标窗口。"});
                }else{
                    var obj=new DataObject();obj.SetData(DataFormats.FileDrop,false,copies);
                    var effect=DoDragDrop(obj,DragDropEffects.Copy);
                    Send(new {type="tip",message=effect==DragDropEffects.Copy?"已拖出 "+copies.Length+" 份，请在目标窗口核对。":"目标未确认接收。可点击打开文件夹后全选，重新拖入。"});
                }
            }catch(ExternalException){Send(new {type=cmd=="autoCopy"?"autoResult":"tip",key,ok=false,message="剪贴板或拖放正忙，请重试，或打开文件夹。"});}
             catch{Send(new {type=cmd=="autoCopy"?"autoResult":"tip",key,ok=false,message="暂时无法备好本地副本，请检查磁盘空间或改用下载 ZIP。"});}
            finally{transferring=false;}
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x312){
                int code=m.WParam.ToInt32();
                if((code==409||code==413||code==414)&&enabled&&!active&&!transferring)
                    BeginInvoke((Action)(()=>CaptureNow(code==413,code==414)));
                else if(code!=409&&session!=null)session.HotKey(code);
                return;
            }
            base.WndProc(ref m);
        }
        async void CaptureNow(bool includeFiles,bool lineMode){
            if(disposed||active||transferring||!enabled)return;
            active=true;Disarm();
            bool requested=optIn&&!includeFiles;
            SelectionBatch selection=null;
            Send(new {type="starting"});
            Outcome result=null;string error=null;
            try{
                if(includeFiles){
                    var activeWindow=Win.GetForegroundWindow();
                    var chat=WeChatMenu.IsWeChat(activeWindow)?activeWindow:IntPtr.Zero;
                    selection=FilesIn.Selected(chat);
                }
                Rectangle monitor=Screen.FromPoint(Cursor.Position).Bounds;
                Hide();await Task.Delay(240);
                if(disposed)return;
                try{Win.DwmFlush();}catch{}
                Rectangle area;
                IntPtr chatWindow=IntPtr.Zero;
                if(lineMode){
                    chatWindow=Win.GetForegroundWindow();
                    Win.Rect bounds;
                    if(!WeChatMenu.IsWeChat(chatWindow)||!Win.GetWindowRect(chatWindow,out bounds))
                        throw new InvalidOperationException("请先打开 Windows 微信的聊天，鼠标移到消息区，按 Ctrl + Alt + L。");
                    var rect=Rectangle.FromLTRB(bounds.left,bounds.top,bounds.right,bounds.bottom);
                    if(!rect.Contains(Cursor.Position))monitor=Screen.FromHandle(chatWindow).Bounds;
                    area=await ChatPane.Locate(chatWindow,rect,monitor,Cursor.Position);
                    if(disposed)return;
                    if(!Win.GetWindowRect(chatWindow,out bounds)||
                       rect!=Rectangle.FromLTRB(bounds.left,bounds.top,bounds.right,bounds.bottom))
                        throw new InvalidOperationException("微信窗口已移动，请停稳后再次按 Ctrl + Alt + L。");
                }else{
                    using(var screen=Win.Grab(monitor))
                    using(var select=new SelectOverlay(monitor,screen,selection==null?null:selection.Preview)){
                        select.Shown+=(s,e)=>select.Activate();
                        if(select.ShowDialog()!=DialogResult.OK)return;
                        area=select.Chosen;
                    }
                    await Task.Delay(170);
                    if(disposed)return;
                    try{Win.DwmFlush();}catch{}
                }
                using(session=new CaptureSession(this,area,requested,selection,chatWindow,()=>new Meter(area,monitor,lineMode))){
                    result=await session.Run();
                }
            }catch(InvalidOperationException ex){error=ex.Message;}
            catch(Exception){error=lineMode?"无法定位横线，请将微信聊天保持在前台后重试。":"截取未完成，请在可见的聊天区重新框选。";}
            finally{
                session=null;active=false;
                if(!disposed){
                    if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                    Show();Activate();web.Focus();
                    if(result==null)Send(new {type="cancel",message=error??"已取消截图，保留原有内容。"});
                    else {
                        batch=Guid.NewGuid().ToString("N");inbound=result.Files;
                        bool bulk=selection!=null&&result.SelectionCount>0;
                        bool precise=bulk?result.SelectionCount==inbound.Count-1:
                            requested&&result.Seen.Reliable&&inbound.Skip(1).All(f=>result.Rows.ContainsKey(f));
                        bool single=lineMode&&requested&&inbound.Count==1&&result.Seen.Rows.Count==0&&!result.Seen.Overflow&&result.Seen.Unresolved==0;
                        bool autoCopy=result.CheckedAll&&!result.Warning&&(single||precise&&inbound.Count>1&&inbound.Skip(1).All(f=>f.Name.Length<=135));
                        if(autoCopy){armedChat=single?inbound[0]:null;armedSelection=bulk;armedBatch=batch;armedFiles=inbound.Skip(1).ToList();armedSeq=result.ClipboardEnd;expiry.Start();}
                        var reports=result.Seen.Rows.OrderBy(row=>row.bounds.Y).Select(row=>new {
                            row.name,row.image,row.voice,row.video,row.issue,row.method,idx=row.asset==null?-1:inbound.IndexOf(row.asset),
                            box=new[]{row.bounds.X,row.bounds.Y,row.bounds.Width,row.bounds.Height}
                        }).ToArray();
                        Send(new {type="shot",id=batch,autoCopy,reports,lineMode=result.LineMode,selectionCount=result.SelectionCount,checkedAll=result.CheckedAll,items=inbound.Select(f=>f.Name).ToArray(),
                            anchors=inbound.Select(f=>result.Anchors(f)).ToArray(),
                            notice=result.Notice,warning=result.Warning,height=result.Height,width=result.Width,frames=result.Frames});
                    }
                }
            }
        }
    }
}
