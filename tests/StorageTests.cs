using SuiFu;

// Regression fixtures covering the four 0.9 false positives. Run by --lines.
// The only actual directories are below a new, private temporary folder.
static class StorageTests {
    static void Check(bool ok,string message){
        if(!ok)throw new Exception("storage regression: "+message);
    }
    public static void Run(Func<string,Outcome> capture,string home){
        var root=Directory.CreateTempSubdirectory("SuiFu-storage-");
        const string photo="导轨座-B.png",pdf="验收要求.pdf";
        var png=File.ReadAllBytes("web/media/"+photo);
        var document=File.ReadAllBytes("web/media/"+pdf);
        var revision=File.ReadAllBytes("web/media/其他项目.pdf");
        var old=revision.Concat(Enumerable.Repeat((byte)32,document.Length-revision.Length)).ToArray();
        var thumbnail=NativeTests.Encode(160,104,new int[160*104]);
        Check(old.Length==document.Length&&!old.SequenceEqual(document)&&Formats.Valid(pdf,old),"revision fixture");
        try{
            foreach(var layout in new[]{"WeChat Files/wxid_test/FileStorage/File","xwechat_files/wxid_test/msg/file"}){
                string Place(string month,string name,byte[] data){
                    string folder=Path.Combine(root.FullName,layout,month);
                    Directory.CreateDirectory(folder);
                    var file=Path.Combine(folder,name);
                    File.WriteAllBytes(file,data);
                    return file;
                }
                var image=Place("2026-12",photo,png);
                var current=Place("2026-12",pdf,document);
                var wrong=Place("2026-11",pdf,old);
                var small=Place("2026-10",photo,thumbnail);
                var partialPng=Place("2026-09",photo,png[..4096]);
                var partialPdf=Place("2026-09",pdf,document[..8192]);
                var pick=image;var source=current;
                Win.StorageFile=(name,save)=>name==photo?pick:name==pdf?source:
                    throw new Exception("read outside selection: "+name);
                bool Sent(Delivery job,string[] paths)=>job.CopyVerified(paths,()=>Win.seq,(files,seq)=>
                    files.SequenceEqual(paths)&&seq==Win.seq);
                void Block(string problem){
                    var d=Delivery.Prepare(capture("ok"));
                    var saved=d.Save(home);
                    Check(!d.Complete&&!d.NeedsReference&&!Sent(d,saved)&&PocketBatch.Prepare(d,saved)==null,problem);
                }
                var normal=Delivery.Prepare(capture("ok"));
                var full=normal.Save(home);
                Check(normal.Complete&&full.Length==3&&Sent(normal,full)&&
                    File.ReadAllBytes(full[1]).SequenceEqual(png)&&File.ReadAllBytes(full[2]).SequenceEqual(document),layout);
                pick=small;Block("thumbnail instead of original");
                pick=partialPng;Block("4096-byte PNG");
                pick=image;source=partialPdf;Block("8192-byte PDF");
                source=wrong;
                foreach(string variant in new[]{"copy-only","save-only"}){
                    var batch=Delivery.Prepare(capture(variant));
                    var paths=batch.Save(home);
                    var pending=PocketBatch.Prepare(batch,paths);
                    Check(!Sent(batch,paths)&&pending!=null&&pending.NeedsReference&&
                        !pending.Republish(new[]{current},p=>throw new Exception("wrong revision on clipboard")),
                        "same-name same-length PDF in "+variant);
                }
                Win.StorageFile=(name,save)=>name==photo?image:save?current:wrong;
                Block("copy and save disagree");
                Check(File.ReadAllBytes(image).SequenceEqual(png)&&File.ReadAllBytes(current).SequenceEqual(document)&&
                    File.ReadAllBytes(wrong).SequenceEqual(old),"changed original");
            }
            Console.WriteLine("PASS simulated WeChat Files and xwechat_files, complete pair, thumbnail, wrong revision and cut PNG/PDF.");
        }finally{Win.StorageFile=null;root.Delete(true);}
    }
}
