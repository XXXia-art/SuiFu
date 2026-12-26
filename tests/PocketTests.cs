using System;
using System.IO;
using System.Linq;
using System.Drawing;
using SuiFu;
static class PocketTests {
    static void Check(bool ok,string issue){if(!ok)throw new Exception("Pocket: "+issue);}
    public static void Run(){
        var root=Path.Combine("build","pocket-check",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            var example=File.ReadAllBytes("web/media/聊天记录.png");
            var cases=new[]{("PDF","pdf"),("xlsx","sheet"),("png","image"),("DOCX","word"),("blend","cad"),
                ("pptx","slides"),("mp3","audio"),("mp4","video"),("7z","archive"),("md","document")};
            foreach(var (ext,kind) in cases){
                Check(PocketBatch.KindOf(1,"02_测试."+ext)==kind,ext);
                Check(File.Exists("shortcut/art/"+kind+".png"),"missing "+kind);
            }
            Check(PocketBatch.KindOf(0,"01_聊天记录.png")=="chat","longshot");
            for(int n=1;n<=31;n++){
                var r=new Outcome{Width=500,Height=3000,LineMode=true,ClipboardEnd=94,ExpectedClipboard=94,CheckedAll=true};
                r.Files.Add(new Asset("聊天截图.png",example));
                for(int i=1;i<n;i++){
                    var f=new Asset("文件"+i+".csv",new byte[]{65,44,(byte)i,13});
                    var rect=new Rectangle(24,i*80,110,50);
                    r.Files.Add(f);
                    var row=r.Seen.Add(rect,false,f.Name);
                    row.asset=f;row.issue=null;row.method="复制";
                    r.Link(f,rect);
                }
                var job=Delivery.Prepare(r);
                var batch=PocketBatch.Prepare(job,job.Save(root));
                Check(batch!=null&&batch.Count==n,"receipt "+n);
                Check(batch.Pages==Math.Max(1,(n-1+3)/4),"page count");
                int ordinal=1;
                for(int page=0;page<batch.Pages;page++){
                    int[] visible=batch.Visible(page);
                    Check(visible[0]==0&&visible.Length<=5&&visible.Length>=1,"chat not pinned");
                    double last=-100;
                    for(int s=0;s<visible.Length;s++){
                        double x=PocketBatch.Left(visible.Length,s);
                        Check(x>=18&&x+76<=PocketBatch.Width(visible.Length)-18&&x-last>=88,"overlapping slips");
                        if(s>0)Check(visible[s]==ordinal++,"file order");
                        last=x;
                    }
                }
                Check(ordinal==n,"missing page");
                Check(batch.Paths().Length==n,"preview dropped an attachment");
            }
            Console.WriteLine("PASS original assets, chat pinned first, 1–31 items, 1–8 pages, 11 kinds, spacing and actual order.");
        }finally{Directory.Delete(root,true);}
    }
}
