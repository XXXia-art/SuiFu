#if SUIFU_TEST_SURFACE
// Built only by "python build_sdk.py --test-surface". No system hotkeys,
// clipboard writes, real chat clients or real Outbox files are needed.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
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
        static void Save(Window window,string path,int scale){
            var ui=(Canvas)window.FindName("Root");
            window.UpdateLayout();ui.UpdateLayout();
            int width=(int)ui.Width,height=(int)ui.Height;
            var target=new RenderTargetBitmap(width*scale,height*scale,scale*96,scale*96,PixelFormats.Pbgra32);
            target.Render(ui);
            var output=new PngBitmapEncoder();output.Frames.Add(BitmapFrame.Create(target));
            using(var stream=File.Create(path))output.Save(stream);
        }
        static void Paint(string folder){
            var temp=Path.Combine(Path.GetTempPath(),"SuiFu-Test-"+Guid.NewGuid().ToString("N"));
            try{
                Check(new Preferences(false,Chord.Default).Save(temp),"test preferences");
                using(var port=new ShortcutPort(temp)){
                    var instance=new Island(port);
                    var window=Field<Window>(instance,"window");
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
                    save("settings");
                    Call(instance,"Record");Check(instance.Recording,"record");save("record");
                    flag.SetValue(port,false);instance.Sync(null);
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
        [STAThread]
        static int Main(string[] args){
            try{
                Forms.Application.EnableVisualStyles();
                string folder=args.Length==0?"build/surface":args[0];Directory.CreateDirectory(folder);Paint(folder);
                return 0;
            }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
        }
    }
}
#endif
