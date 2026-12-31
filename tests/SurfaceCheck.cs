#if SUIFU_TEST_SURFACE
// Built only by "python build_sdk.py --test-surface". No system hotkeys,
// clipboard writes, real chat clients or real Outbox files are needed.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace SuiFu {
    internal static class SurfaceCheck {
        const BindingFlags NonPublic=BindingFlags.NonPublic|BindingFlags.Instance;
        static T Field<T>(object owner,string name){
            return (T)owner.GetType().GetField(name,NonPublic).GetValue(owner);
        }
        static void Call(object owner,string name,params object[] args){
            owner.GetType().GetMethod(name,NonPublic).Invoke(owner,args);
        }
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static PocketBatch Batch(string[] filenames,bool pending=false){
            var job=new Delivery();
            if(pending)Field<System.Collections.Generic.SortedSet<int>>(job,"references").Add(1);
            foreach(var name in filenames)job.Files.Add(new Asset(name,new byte[]{42}));
            return (PocketBatch)Activator.CreateInstance(typeof(PocketBatch),NonPublic,null,new object[]{job,filenames},null);
        }
        static void Save(Window window,string path,double scale,bool settingsOnly=false,int bagWidth=0){
            var ui=(Canvas)window.FindName("Root");
            window.UpdateLayout();ui.UpdateLayout();
            int width=(int)ui.Width,height=(int)ui.Height;
            var target=new RenderTargetBitmap((int)Math.Ceiling(width*scale),(int)Math.Ceiling(height*scale),scale*96,scale*96,PixelFormats.Pbgra32);
            target.Render(ui);
            BitmapSource frame=target;
            if(settingsOnly)frame=new CroppedBitmap(target,new Int32Rect((int)(188*scale),(int)(32*scale),(int)(400*scale),(int)(232*scale)));
            if(bagWidth>0)frame=new CroppedBitmap(target,new Int32Rect((int)((535-bagWidth)*scale),
                (int)(84*scale),(int)((bagWidth+50)*scale),(int)(177*scale)));
            var output=new PngBitmapEncoder();output.Frames.Add(BitmapFrame.Create(frame));
            using(var stream=File.Create(path))output.Save(stream);
        }
        static void CheckPreviews(string folder,string temp,Island instance,Window window,ShortcutPort port){
            var paths=new[]{"聊天记录.png","导轨座-B.png","验收要求.pdf","旧方案-A.png","其他项目.pdf","用料清单.csv"}
                .Select(n=>Path.GetFullPath(Path.Combine("web","media",n))).ToArray();
            var cards=(Canvas)window.FindName("Cards");
            var art=Field<PocketArt>(instance,"art");
            PocketBatch Pack(int count){
                var job=new Delivery();
                job.Files.Add(new Asset("01_聊天记录.png",File.ReadAllBytes(paths[0])));
                foreach(string path in paths.Skip(1).Take(count-1)){
                    job.Files.Add(LocalAttachment.Capture(path));
                    job.Cards.Add(new System.Drawing.Rectangle(78,428,287,83));
                }
                return new PocketBatch(job,paths.Take(count).ToArray());
            }
            void Reveal(PocketBatch batch,int page){
                typeof(ShortcutPort).GetProperty("Last").SetValue(port,batch);
                typeof(Island).GetField("displayed",NonPublic).SetValue(instance,batch);
                typeof(Island).GetField("page",NonPublic).SetValue(instance,page);
                Call(instance,"Present",PocketState.Loaded,false);
            }
            void CheckSlips(PocketBatch batch,int page){
                var ids=batch.Visible(page);
                WaitFor(()=>cards.Children.Count==ids.Length&&cards.Children.Cast<Border>()
                    .All(b=>((ToolTip)b.ToolTip).Content is StackPanel),"missing image, PDF or file card");
                for(int i=0;i<ids.Length;i++){
                    var tip=(StackPanel)((ToolTip)((Border)cards.Children[i]).ToolTip).Content;
                    var image=batch.Thumbnail(ids[i]);
                    Check(image.IsFrozen&&image.PixelWidth<=480&&image.PixelHeight<=961,"unbounded or mutable thumbnail");
                    Check(((Image)tip.Children[0]).Source==image&&((TextBlock)tip.Children[1]).Text==batch.Name(ids[i]),"wrong slip or tooltip");
                }
            }
            var several=Pack(6);
            Reveal(several,0);Reveal(several,1);
            CheckSlips(several,1);
            Check(several.Thumbnail(5).PixelWidth==287&&several.Thumbnail(5).PixelHeight==83,"wrong card crop");
            var pinned=several.Thumbnail(0);
            Reveal(several,0);CheckSlips(several,0);
            Check(pinned==several.Thumbnail(0)&&several.Thumbnail(1).PixelHeight==312&&
                  several.Thumbnail(2).PixelHeight==480,"pinned slip or aspect ratio");
            Check(several.Paths().SequenceEqual(paths),"preview reordered the clipboard");
            using(var held=several.Verify())Check(held!=null,"thumbnail changed a source");
            foreach(int n in new[]{2,3,5}){
                var batch=Pack(n);Reveal(batch,0);CheckSlips(batch,0);
                Save(window,Path.Combine(folder,"preview-"+n+".png"),3,false,(int)art.BodyWidth);
            }
            using(var input=File.OpenRead("web/media/多屏对话.png")){
                var longshot=SmallImage.Decode(input,true);
                Check(longshot.PixelWidth==480&&longshot.PixelHeight==960,"long chat squeezed into a slip");
            }
            var changed=Path.Combine(temp,"变更.png");
            File.Copy(paths[1],changed);
            var bad=new Delivery();
            bad.Files.Add(new Asset("聊天记录.png",File.ReadAllBytes(paths[0])));
            bad.Files.Add(LocalAttachment.Capture(changed));
            var stale=new PocketBatch(bad,new[]{paths[0],changed});
            File.SetLastWriteTimeUtc(changed,DateTime.UtcNow.AddDays(-10));
            Check(stale.RequestThumbnail(1).GetAwaiter().GetResult()==null,"changed file rendered");
            File.Delete(changed);
            Console.WriteLine("PASS real chat, photo, PDF first page, file card, hover labels, fast page changes and stale-file refusal.");
        }
        static void CheckSettings(Island instance,ShortcutPort port,Window window,Action<string> save){
            var tip=(TextBlock)window.FindName("Tip");
            var edit=(Button)window.FindName("Edit");
            var power=(ToggleButton)window.FindName("Power");
            var reset=(Button)window.FindName("Reset");
            var label=(TextBlock)window.FindName("ShortcutLabel");
            var grid=(Grid)window.FindName("Settings");
            var keys=(StackPanel)window.FindName("EditKeys");
            var binding=typeof(ShortcutPort).GetProperty("Binding");
            var active=typeof(ShortcutPort).GetField("registered",NonPublic);
            var toggle=Field<PowerSwitch>(instance,"enabledSwitch");
            window.UpdateLayout();
            Check(!tip.IsVisible&&tip.Text==""&&!reset.IsVisible&&power.IsChecked==true,"idle description or reset");
            Check(power.Template.FindName("Green",power) is Border green&&green.Opacity==1,"switch not on");
            Check(keys.Children.Count==3,"default chord");
            save("settings");
            Call(instance,"Record");Check(instance.Recording&&!tip.IsVisible,"record");save("record");
            Call(instance,"Note","试试 Ctrl + Alt 加字母、数字或 F 键");
            window.UpdateLayout();
            Check(tip.IsVisible&&tip.TranslatePoint(new Point(),grid).Y>=
                edit.TranslatePoint(new Point(0,edit.ActualHeight),grid).Y-1,"record error overlaps keycaps");
            save("invalid");
            binding.SetValue(port,new Chord(7,0x7b));
            instance.Sync(null);window.UpdateLayout();
            Check(!instance.Recording&&!tip.IsVisible&&reset.IsVisible&&keys.Children.Count==4,"custom chord and reset");
            save("custom");
            Check(label.TranslatePoint(new Point(label.DesiredSize.Width,0),grid).X+4<=
                edit.TranslatePoint(new Point(),grid).X,"long chord overlaps title");
            Check(reset.TranslatePoint(new Point(reset.ActualWidth,0),grid).X<=grid.ActualWidth+7,"reset clipped");
            active.SetValue(port,false);
            instance.Sync("快捷键已被占用，请换一组");toggle.Finish();window.UpdateLayout();
            Check(tip.IsVisible&&power.IsChecked==false&&
                ((Border)power.Template.FindName("Green",power)).Opacity==0,"failed change lost feedback");
            save("conflict");
            reset.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check(port.Binding.Equals(Chord.Default)&&!reset.IsVisible&&!tip.IsVisible&&!port.Active,"reset default changed power");
            save("settings-off");
            active.SetValue(port,true);instance.Sync(null);toggle.Finish();
        }
        static void CheckMotion(Island instance,Window window,PocketArt art,FieldInfo flag,ShortcutPort port,Action<string> save){
            var panel=(Grid)window.FindName("Settings");
            var toggle=Field<PowerSwitch>(instance,"enabledSwitch");
            var sheet=Field<Spring>(art,"sheet");
            var power=Field<Spring>(toggle,"position");
            Action<PocketState,bool> show=(state,smooth)=>Call(instance,"Present",state,smooth);
            show(PocketState.Idle,false);
            Check(sheet.Value==0&&!panel.IsVisible,"hidden sheet still interactive");
            show(PocketState.Settings,false);
            Check(sheet.Value==1&&panel.IsVisible&&panel.Opacity==1,"static animation fallback");
            if(!PocketArt.Motion)return;
            show(PocketState.Idle,true);sheet.Step(.05);
            double start=sheet.Value;
            Check(start>0&&start<1&&!(bool)panel.ReadLocalValue(UIElement.IsHitTestVisibleProperty),"closing sheet intercepts input");
            show(PocketState.Settings,true);
            Check(sheet.Value==start,"jump on reversing the slide");
            sheet.Step(.001);
            Check(sheet.Value<start,"sheet lost velocity");
            sheet.Step(.6);Check(sheet.Value==1&&(bool)panel.ReadLocalValue(UIElement.IsHitTestVisibleProperty),"sheet did not settle");
            flag.SetValue(port,false);instance.Sync(null);power.Step(.028);start=power.Value;
            Check(start>0&&start<1,"switch skipped its animation");
            flag.SetValue(port,true);instance.Sync(null);
            Check(power.Value==start,"switch jumped on reversal");
            power.Step(.001);Check(power.Value<start,"switch lost velocity");
            power.Step(.5);Check(power.Value==1,"switch did not settle");
            show(PocketState.Idle,false);
            for(int i=0;i<24;i++){
                if(i==0)show(PocketState.Settings,true);
                if(i==12)show(PocketState.Idle,true);
                sheet.Step(1.0/30);
                if(i==1||i==2||i==12||i==13)save("slide-"+i);
            }
            Check(sheet.Value==0&&!panel.IsVisible,"sheet did not retract");
            // Also exercise the live WPF render loop and the actual button
            // handlers, including the focus handoff on dismissal.
            var body=(Button)window.FindName("Head");
            var stud=(Button)window.FindName("Stud");
            body.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            WaitFor(()=>sheet.Value==1&&panel.IsVisible,"opening via the pocket");
            stud.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            WaitFor(()=>sheet.Value==0&&!panel.IsVisible,"closing via the stud");
            Check(art.State==PocketState.Idle&&window.IsVisible,"dismissal hid the whole bag");
            Console.WriteLine("PASS reversible sheet and thumb motion, static fallback, keycap fit and reset.");
        }
        static void WaitFor(Func<bool> condition,string reason){
            var time=System.Diagnostics.Stopwatch.StartNew();
            while(!condition()&&time.ElapsedMilliseconds<2500){
                Forms.Application.DoEvents();System.Threading.Thread.Sleep(3);
            }
            Check(condition(),reason);
        }
        // Optional frame sequence for inspecting the production controls on
        // a fixed 60 Hz timeline. No desktop pixels or global input involved.
        static void Sequence(string folder,Island instance,Window window,PocketArt art,FieldInfo flag,ShortcutPort port){
            Directory.CreateDirectory(folder);
            var sheet=Field<Spring>(art,"sheet");
            var toggle=Field<PowerSwitch>(instance,"enabledSwitch");
            var power=Field<Spring>(toggle,"position");
            var press=Field<Spring>(toggle,"press");
            Call(instance,"Present",PocketState.Idle,false);
            for(int i=0;i<216;i++){
                if(i==16||i==165)Call(instance,"Present",PocketState.Settings,true);
                if(i==57||i==95)press.To(1,true);
                if(i==63||i==101){
                    press.To(0,true);flag.SetValue(port,i==101);instance.Sync(null);
                }
                if(i==130)Call(instance,"Present",PocketState.Idle,true);
                foreach(var motion in new[]{sheet,power,press})motion.Step(1d/60);
                Save(window,Path.Combine(folder,"frame-"+i.ToString("000")+".png"),2,true);
            }
        }
        static void Paint(string folder,bool sequence){
            var temp=Path.Combine(Path.GetTempPath(),"SuiFu-Test-"+Guid.NewGuid().ToString("N"));
            try{
                Check(new Preferences(false,Chord.Default).Save(temp),"test preferences");
                using(var port=new ShortcutPort(temp)){
                    var instance=new Island(port);
                    var window=Field<Window>(instance,"window");
                    window.Opacity=0;window.IsHitTestVisible=false;
                    var art=Field<PocketArt>(instance,"art");
                    var label=(Canvas)window.FindName("Label");
                    var metal=(Image)window.FindName("Metal");
                    port.Enable(instance);
                    Check(!port.Active&&window.IsVisible&&art.BodyWidth==178&&(string)label.Tag=="已暂停","compact");
                    Action<string> save=name=>Save(window,Path.Combine(folder,name+".png"),3);
                    Action<PocketState> show=mode=>Call(instance,"Present",mode,false);
                    save("paused");
                    // Simulate a successful registration without claiming a global shortcut.
                    var flag=typeof(ShortcutPort).GetField("registered",NonPublic);
                    flag.SetValue(port,true);instance.Sync(null);
                    Check(!label.IsVisible,"empty bag should not show text");save("idle");
                    show(PocketState.Settings);
                    Check(((Grid)window.FindName("Settings")).Visibility==Visibility.Visible,"settings");
                    CheckSettings(instance,port,window,save);
                    foreach(double scale in new[]{1,1.25,1.5,2})
                        Save(window,Path.Combine(folder,"settings-"+(int)(scale*100)+".png"),scale,true);
                    CheckMotion(instance,window,art,flag,port,save);
                    if(sequence)Sequence(Path.Combine(folder,"motion"),instance,window,art,flag,port);
                    flag.SetValue(port,false);instance.Sync(null);
                    CheckPreviews(folder,temp,instance,window,port);
                    string[] all={"01_聊天记录.png","02_图纸.pdf","03_清单.xlsx","04_山景.jpg","05_说明.docx",
                        "06_零件.step","07_参考.zip","08_记录.txt","09_演示.pptx","10_说明.mp4","11_语音.mp3"};
                    foreach(int count in new[]{1,2,3,4,5,6,10,11,30,31}){
                        var selected=Batch(Enumerable.Range(0,count).Select(i=>i<all.Length?all[i]:(i+1)+"_测试.txt").ToArray());
                        typeof(ShortcutPort).GetProperty("Last").SetValue(port,selected);
                        typeof(Island).GetField("displayed",NonPublic).SetValue(instance,selected);
                        for(int page=0;page<selected.Pages;page++){
                            typeof(Island).GetField("page",NonPublic).SetValue(instance,page);
                            show(PocketState.Loaded);
                            Check(art.BodyWidth==PocketBatch.Width(selected.Visible(page).Length),"wrong width");
                            Check((string)label.Tag=="共 "+count+" 项","count mismatch");
                            Check(((Canvas)window.FindName("Cards")).Children.Count==selected.Visible(page).Length,"missing slip");
                            Check(metal.Source==PocketArt.Sprite("copy"),"missing button");
                            if(selected.Pages>1){
                                var ink=(System.Windows.Shapes.Path)window.FindName("Ivory");
                                var pager=(StackPanel)window.FindName("Pager");
                                Check(Canvas.GetLeft(label)+ink.Data.Bounds.Right+2<Canvas.GetLeft(pager),"label reaches pager");
                            }
                            if(count<30||page==7)save("items-"+count+"-"+(page+1));
                            if(count==5&&PocketArt.Motion){
                                double left=art.SheetLeft;
                                Call(instance,"Present",PocketState.Settings,true);
                                Check(Math.Abs(left-art.SheetLeft)<.01,"settings jumped from the five-file bag");
                                var transition=Field<Spring>(art,"sheet");
                                transition.Step(.08);
                                Check(art.SheetLeft>left&&art.SheetLeft<233,"wide bag did not contract smoothly");
                                left=art.SheetLeft;
                                Call(instance,"Present",PocketState.Idle,true);
                                Check(Math.Abs(left-art.SheetLeft)<.01,"wide reversal jumped");
                                transition.Step(.6);
                                Check(art.BodyWidth==178&&art.SheetLevel==0,"wide bag failed to close");
                            }
                        }
                    }
                    show(PocketState.Sealed);Check((string)label.Tag=="已复制","closed");
                    save("sealed");
                    instance.Reveal();Call(instance,"ReviewLast");
                    Check(art.State==PocketState.Loaded&&Field<bool>(instance,"reviewing"),"tray preview");
                    Call(instance,"Fold");
                    Check(art.State==PocketState.Idle,"preview announced a new copy");
                    foreach(int count in new[]{2,3,6}){
                        var waiting=Batch(all.Take(count).ToArray(),true);
                        instance.SetCapturing(true);
                        typeof(ShortcutPort).GetProperty("Last").SetValue(port,waiting);
                        instance.SetCapturing(false,"请选择 PDF 核对",true);
                        show(PocketState.Loaded);
                        Check((string)label.Tag=="核对 PDF"&&!Field<Forms.Timer>(instance,"linger").Enabled,
                            "pending state announced success or auto-folded");
                        if(count>5){
                            var ink=(System.Windows.Shapes.Path)window.FindName("Ivory");
                            var pager=(StackPanel)window.FindName("Pager");
                            Check(Canvas.GetLeft(label)+ink.Data.Bounds.Right+2<Canvas.GetLeft(pager),"review label reaches pager");
                        }
                        save("pending-"+count);Call(instance,"Fold");
                        Check(art.State==PocketState.Idle,"pending state falsely sealed");
                    }
                    // A missing file must show warning on the UI dispatcher even
                    // if a hosting application did not set an ambient context.
                    var missing=Batch(new[]{Path.Combine(temp,"missing","01_聊天记录.png")});
                    typeof(ShortcutPort).GetProperty("Last").SetValue(port,missing);
                    typeof(Island).GetField("displayed",NonPublic).SetValue(instance,missing);
                    typeof(Island).GetField("page",NonPublic).SetValue(instance,0);
                    show(PocketState.Loaded);
                    var context=System.Threading.SynchronizationContext.Current;
                    try{
                        System.Threading.SynchronizationContext.SetSynchronizationContext(null);
                        Call(instance,"PressStud");
                    }finally{System.Threading.SynchronizationContext.SetSynchronizationContext(context);}
                    var wait=System.Diagnostics.Stopwatch.StartNew();
                    while(Field<bool>(instance,"clicking")&&wait.ElapsedMilliseconds<5000){
                        Forms.Application.DoEvents();System.Threading.Thread.Sleep(3);
                    }
                    Check(art.State==PocketState.Warning&&!Field<bool>(instance,"clicking"),"missing file warning on wrong UI thread");
                    Call(instance,"Alert","仅复制长图 · 微信未提供可核对的附件信息");
                    show(PocketState.Warning);
                    Check((string)label.Tag!="已复制"&&metal.Source==PocketArt.Sprite("dismiss"),"misleading success");
                    save("warning");
                    instance.SetCapturing(true);Check(!window.IsVisible,"UI in screenshot");
                    instance.SetCapturing(false);instance.Reveal();
                    Check(window.IsVisible&&art.State==PocketState.Idle,"cancel failed");
                    Console.WriteLine("PASS WPF surfaces, XAML templates, session visibility, file pages and embedded imagery.");
                }
            }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
        }
        // Optional Windows-only integration test with the installed Chinese
        // OCR engine. Everything is rendered in memory, never on the desktop.
        static void CheckMenuOcr(){
            int count=0,failures=0;
            foreach(double dpi in new[]{1.0,1.5,2.0})
            foreach(bool dark in new[]{true,false})
            foreach(string label in new[]{"下载文件","下载","接收","取消下载","复制","下载到…","下载并打开","另存为…"}){
                using(var b=new System.Drawing.Bitmap((int)(156*dpi),(int)(228*dpi)))
                using(var g=System.Drawing.Graphics.FromImage(b))
                using(var font=new System.Drawing.Font("Microsoft YaHei UI",(float)(14*dpi),System.Drawing.GraphicsUnit.Pixel)){
                    g.Clear(dark?System.Drawing.Color.FromArgb(47,47,47):System.Drawing.Color.White);
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    int k=0;
                    foreach(var line in new[]{label,"转发","收藏","多选","引用","删除"})
                        g.DrawString(line,font,dark?System.Drawing.Brushes.White:System.Drawing.Brushes.Black,
                            (float)(8*dpi),(float)((10+36*k++)*dpi));
                    g.Flush();
                    DownloadAction state;
                    System.Drawing.Rectangle box;
                    var ok=MenuProof.ReadDirect((z,c)=>ScreenText.ReadAdjusted(b,z,c)
                        .Select(l=>new MenuProof.Caption(l.Text,l.Bounds)).ToArray(),false,b.Size,dpi,out state,out box);
                    if(ok&&state==DownloadAction.Start)
                        ok=MenuProof.CompleteLine(box,b.Size,dpi,(x,y)=>b.GetPixel(x,y).ToArgb());
                    var expect=label=="复制"?DownloadAction.None:label=="取消下载"?DownloadAction.Waiting:
                        label=="下载文件"||label=="下载"||label=="接收"?DownloadAction.Start:DownloadAction.Blocked;
                    if(expect==DownloadAction.Blocked?ok:!ok||state!=expect||box.Bottom>=42*dpi){
                        failures++;
                        Console.WriteLine("OCR "+dpi+" dark="+dark+" label="+label+" result="+(ok?state.ToString():"rejected"));
                    }
                    count++;
                }
            }
            Check(failures==0,failures+" failed of "+count+" Windows OCR menu cases");
            Console.WriteLine("PASS "+count+" in-memory Windows OCR menu cases across three scales and two themes.");
        }
        [STAThread]
        static int Main(string[] args){
            try{
                Forms.Application.EnableVisualStyles();
                if(args.Contains("--menu-ocr")){CheckMenuOcr();return 0;}
                string folder=args.Length==0?"build/surface":args[0];Directory.CreateDirectory(folder);Paint(folder,args.Contains("--sequence"));
                return 0;
            }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
        }
    }
}
#endif
