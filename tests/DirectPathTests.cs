using System.Drawing;
using SuiFu;

// The Windows clipboard receives file names. Test metadata and the native
// file list without depending on WeChat, the OS clipboard or a decoder.
static class DirectPathTests {
    static void Require(bool ok,string why){
        if(!ok)throw new Exception("Direct paths: "+why);
    }
    public static void Run(Func<string,Outcome> capture){
        var dir=Directory.CreateTempSubdirectory("SuiFu-paths-");
        try{
            string Make(string name,long size){
                var path=Path.Combine(dir.FullName,name);
                using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
                file.SetLength(size);
                return path;
            }
            const long mib=1024*1024;
            var originals=new[]{Make("工程_完整包.zip",164*mib),Make("效果图.png",23*mib),
                                 Make("外壳_01.stl",25*mib),Make("外壳_01_总装_mm.stl",25*mib)};
            int dialogs=Win.saveDialogs;
            Win.StorageFile=(name,save)=>!save?originals.Single(p=>Path.GetFileName(p)==name):
                throw new Exception("unexpected Save As");
            foreach(var variant in new[]{"wrapped-zip","wrapped-stl"}){
                var picked=capture(variant);
                var order=originals.Skip(variant=="wrapped-zip"?0:2).Take(2).ToArray();
                var pair=Delivery.Prepare(picked);
                Require(pair.Complete&&pair.Files.Count==3&&Win.saveDialogs==dialogs&&Win.copied.Count==2&&
                    pair.Files.Skip(1).All(f=>f.Source!=null&&f.Bytes==null),"menu path "+variant+" "+pair.Reason);
                var paths=pair.Save(Path.Combine(dir.FullName,"pair"));
                Require(pair.CopyVerified(paths,()=>Win.seq,(p,s)=>p.Skip(1).SequenceEqual(order)),"pair order "+variant);
            }
            foreach(var response in new[]{"delayed","missing","wrong-type","owner"}){
                int imageCalls=0;
                Win.StorageFile=(name,save)=>{
                    if(save)throw new Exception("unexpected Save As");
                    if(name=="导轨座-B.png"){
                        imageCalls++;
                        if(response=="wrong-type")return originals[0];
                        if(response!="delayed"||imageCalls==1)return null;
                    }
                    return Path.GetFullPath(Path.Combine("web","media",name));
                };
                var batch=Delivery.Prepare(capture(response=="owner"?"owner":"ok"));
                bool shouldRetry=response=="delayed"||response=="missing";
                Require(imageCalls==(shouldRetry?2:1)&&Win.saveDialogs==dialogs,"unsafe or missing retry "+response);
                Require(batch.Complete==(response=="delayed"),"incorrect retry result "+response);
                if(batch.Complete)Require(batch.Files.Count==3&&batch.Files[1].Source.Name=="导轨座-B.png"&&
                    batch.Files[2].Source.Name=="验收要求.pdf","wrong order after retry");
            }
            Console.WriteLine("PASS one bounded retry for a missing photo path. No retry for a mismatched file or another owner.");
            Win.StorageFile=null;
            var chat=new Asset("聊天截图.png",NativeTests.Encode(360,550,new int[360*550]));
            var r=new Outcome{DirectCopy=true,Width=360,Height=550,LineMode=true,CheckedAll=true,
                              ExpectedClipboard=6,ClipboardEnd=6};
            var before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<=originals.Length;i++){
                string path=originals[i%originals.Length];
                var asset=LocalAttachment.Capture(path);
                Require(asset!=null&&asset.Bytes==null&&asset.Source.Length==new FileInfo(path).Length,"materialized file");
                var box=new Rectangle(25,i*100+5,220,80);
                var row=r.Seen.Add(box,i==1,i==1?null:asset.Name);
                FilesIn.Append(r.Files,asset,a=>{
                    r.Link(a,box);row.asset=a;row.issue=null;row.method="复制";
                });
                Require(row.asset!=null,"missing item or duplicate anchor");
            }
            r.Files.Insert(0,chat);
            var job=Delivery.Prepare(r);
            Require(job.Complete&&job.Files.Count==5&&job.Pins.Count==5,"cutoff or repeat");
            var home=Path.Combine(dir.FullName,"app");
            var saved=job.Save(home);
            bool Correct(string[] files)=>files.Skip(1).SequenceEqual(originals)&&
                Path.GetFileName(files[0])=="01_聊天记录.png"&&Delivery.EncodeDrop(files).Length>20;
            Require(Correct(saved)&&job.CopyVerified(saved,()=>6,(p,s)=>s==6&&Correct(p)),"initial publication");
            var pocket=PocketBatch.Prepare(job,saved);
            Require(pocket.Card(0).IsEmpty&&pocket.Card(5).IsEmpty&&pocket.Card(1).Y==5&&
                pocket.Card(2).Y==105&&pocket.Card(4).Y==305,"wrong first card on duplicate path");
            using(var thumb=pocket.OpenPreview(2))
                Require(thumb!=null&&thumb.Name==originals[1]&&thumb.Position==0,"preview is not the verified file");
            Require(pocket!=null&&pocket.Republish(null,Correct),"repeat copy");
            Require(GC.GetAllocatedBytesForCurrentThread()-before<8*mib,"memory grew with file size");
            Require(Directory.GetFiles(home,"*",SearchOption.AllDirectories).SequenceEqual(new[]{saved[0]}),"extra writes");
            File.SetLastWriteTimeUtc(originals[0],DateTime.UtcNow.AddDays(-1));
            Require(!pocket.Republish(null,_=>true),"changed source");
            Require(pocket.OpenPreview(1)==null,"preview accepted a changed file");
            Require(LocalAttachment.Capture(Make("empty.zip",0))==null&&
                    LocalAttachment.Capture(Make("fake.stl.exe",10))==null&&
                    LocalAttachment.Capture(Path.Combine(dir.FullName,"missing.zip"))==null,"invalid source");
            Console.WriteLine("PASS original paths for 164 MiB ZIP, 23 MiB picture, two STL files, ordered re-copy, no byte arrays or duplicated files.");
        }finally{Win.StorageFile=null;dir.Delete(true);}
    }
}
