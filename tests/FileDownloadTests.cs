using System.Drawing;
using System.Windows.Automation;
using SuiFu;

namespace SuiFu {
    static partial class Win {
        internal static int starts,downloadMenus;
        internal static readonly List<string> fileEvents=new();
        static void DownloadRows(){
            var row=Chat.Children.FirstOrDefault(c=>c.File=="first.xlsx");
            if(row==null||!scenario.StartsWith("xlsx-button")||starts!=0)return;
            var b=row.BoundingRectangle;
            var box=new Rectangle(b.Right-62,b.Y+57,50,28);
            if(scenario=="xlsx-button-outside")box.Offset(0,90);
            var button=row.Add(new AutomationElement{ControlType=ControlType.Button,Name="接收文件",BoundingRectangle=box});
            button.Behavior=new InvokePattern{Invoke=()=>{
                fileEvents.Add("button");starts++;row.Children.Clear();
            }};
        }
        static bool DownloadOptions(AutomationElement hit,Action<string,Action> option){
            downloadMenus++;
            void Forbidden(){
                fileEvents.Add("forbidden");
                throw new Exception("opened, saved, forwarded, cancelled or copied before ready");
            }
            option("打开",Forbidden);
            option("下载并打开",Forbidden);
            if(scenario=="xlsx-button"||scenario=="xlsx-ready")return false;
            if(scenario=="xlsx-wait"||scenario=="xlsx-timeout"||starts>0&&scenario!="xlsx-stuck"){
                if(scenario!="xlsx-timeout"&&downloadMenus>2)return false;
                fileEvents.Add("wait");option("取消下载",Forbidden);option("复制",Forbidden);
                return true;
            }
            option("下载",()=>{
                starts++;fileEvents.Add("start");Close();
                if(scenario=="xlsx-switch")front=9;
                if(scenario=="xlsx-clipboard")seq++;
                var b=hit.BoundingRectangle;
                if(scenario=="xlsx-changed")px[(at+b.Top+18)*w+b.Left+19]^=0xffffff;
                if(scenario=="xlsx-repaint")
                    for(int y=b.Top+18;y<b.Bottom-15;y++)Array.Fill(px,0x366551,(at+y)*w+b.Right-58,42);
            });
            if(scenario=="xlsx-duplicate")option("接收",Forbidden);
            if(scenario=="xlsx-disabled")Desktop.Children.Last().Children.Last().IsEnabled=false;
            option("复制",Forbidden);
            return true;
        }
    }
}

static class FileDownloadTests {
    static void Require(bool ok,string why){
        if(!ok)throw new Exception("download "+Win.scenario+" "+why+" "+string.Join(",",Win.fileEvents));
    }
    public static void Run(Func<string,Outcome> capture){
        var dir=Directory.CreateTempSubdirectory("SuiFu-download-");
        var original=(int[])Win.px.Clone();
        try{
            string[] actual={"表格-第 1 份(2).xlsx","实际文件名-第 2 份.xlsx"};
            foreach(var file in actual)File.WriteAllBytes(Path.Combine(dir.FullName,file),new byte[]{80,75,3,4});
            Win.StorageFile=(file,save)=>{
                if(save)throw new Exception("Save As");
                Win.fileEvents.Add(file);
                return Path.Combine(dir.FullName,actual[file=="first.xlsx"?0:1]);
            };
            int dialogs=Win.saveDialogs;
            foreach(string test in new[]{"ready","menu","wait","button","repaint","stuck","timeout","disabled",
                                         "duplicate","switch","clipboard","changed","button-outside"}){
                original.CopyTo(Win.px,0);
                Win.fileEvents.Clear();Win.starts=Win.downloadMenus=0;
                var picked=capture("xlsx-"+test);
                var job=Delivery.Prepare(picked);
                Require(Win.saveDialogs==dialogs&&Win.starts<=1&&Win.downloadMenus<=13&&!Win.fileEvents.Contains("forbidden"),
                    "wrong invocation count");
                bool success=test is "ready" or "menu" or "wait" or "button" or "repaint";
                Require(job.Complete==success,"unexpected result "+picked.Notice+" "+job.Reason);
                if(success){
                    Require(job.Files.Skip(1).Select(f=>f.Name).SequenceEqual(actual)&&job.Pins.Count==2,
                        "filename or order still depends on label");
                    var expected=test switch{
                        "ready"=>"first.xlsx,second.xlsx",
                        "wait"=>"wait,wait,first.xlsx,second.xlsx",
                        "button"=>"button,first.xlsx,second.xlsx",
                        _=>"start,wait,first.xlsx,second.xlsx"
                    };
                    Require(string.Join(",",Win.fileEvents)==expected,"wrong action sequence");
                    var saved=job.Save(Path.Combine(dir.FullName,"out"));
                    Require(job.CopyVerified(saved,()=>Win.seq,(paths,seq)=>paths.Length==3&&
                        paths.Skip(1).SequenceEqual(actual.Select(f=>Path.Combine(dir.FullName,f)))),"wrong drop");
                    if(test=="repaint")Require(picked.ChatPixels.SequenceEqual(original.Skip(482*Win.w).Take(picked.ChatPixels.Length)),
                        "progress leaked into screenshot");
                }else{
                    Require(Win.copied.Count==0&&!job.ScreenshotOnly,"unexpected partial delivery");
                    if(test is "disabled" or "duplicate" or "timeout" or "button-outside")Require(Win.starts==0,"unsafe download");
                    if(test=="stuck")Require(Win.starts==1,"repeated download");
                }
            }
            Require(FilesIn.AcceptReply(actual[0],false,false,"无法识别",true,true)&&
                !FilesIn.AcceptReply(actual[0],false,false,"另一份.xlsx",true,false)&&
                !FilesIn.AcceptReply("run.exe",false,false,null,true,true),"clipboard rules");
            Console.WriteLine("PASS 13 XLSX cases: real paths, menu/button download, pending, repaint, abort, no Open, Save As or duplicate download.");
        }finally{
            original.CopyTo(Win.px,0);Win.StorageFile=null;Win.front=1;
            dir.Delete(true);
        }
    }
}
