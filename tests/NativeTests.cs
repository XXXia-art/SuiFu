// No OS handles, WeChat installation or user clipboard needed. A full quiet
// capture is driven through the same controller and delivery code as SuiFu.exe.
using SuiFu;
using System.Drawing;
using System.Windows.Forms;
using System.Text;
using System.IO.Compression;
using System.Buffers.Binary;
using Clock=System.Windows.Forms.Timer;

static class NativeTests {
    static void Must(bool value,string description){
        if(!value)throw new Exception("shortcut test: "+description);
    }
    static byte[] Big(int value){
        var bytes=new byte[4];BinaryPrimitives.WriteInt32BigEndian(bytes,value);return bytes;
    }
    // Portable test implementation of the platform PNG encoder. Validated
    // independently using Pillow against the original, full-resolution input.
    public static byte[] Encode(int w,int h,int[] argb){
        using var file=new MemoryStream();
        void Block(string tag,byte[] body){
            var id=Encoding.ASCII.GetBytes(tag);
            file.Write(Big(body.Length));file.Write(id);file.Write(body);
            uint crc=0xffffffff;
            foreach(byte b in id.Concat(body)){
                crc^=b;
                for(int i=0;i<8;i++)crc=(crc&1)==1?(crc>>1)^0xedb88320:crc>>1;
            }
            file.Write(Big(unchecked((int)~crc)));
        }
        file.Write(new byte[]{137,80,78,71,13,10,26,10});
        Block("IHDR",Big(w).Concat(Big(h)).Concat(new byte[]{8,2,0,0,0}).ToArray());
        using(var packed=new MemoryStream()){
            using(var z=new ZLibStream(packed,CompressionLevel.Fastest,true)){
                var line=new byte[1+3*w];
                for(int y=0;y<h;y++){
                    for(int x=0;x<w;x++){
                        var c=argb[y*w+x];line[1+x*3]=(byte)(c>>16);line[2+x*3]=(byte)(c>>8);line[3+x*3]=(byte)c;
                    }
                    z.Write(line);
                }
            }
            Block("IDAT",packed.ToArray());
        }
        Block("IEND",Array.Empty<byte>());return file.ToArray();
    }
    static string temp;
    static Outcome Choose(int first,int end,string scenario="ok",bool busyCancel=false,bool changed=false,bool direct=false){
        Win.front=1;Win.at=first>end?Win.h-Win.view:0;Win.scenario=scenario;
        Win.Refresh();Win.saved.Clear();Win.copied.Clear();
        Meter.Current=null;
        int collecting=0;
        uint before=Win.seq;
        var pane=new Rectangle(0,0,Win.w,Win.view);
        using var session=new CaptureSession(new Control(),pane,true,null,new IntPtr(1),null,before,directCopy:direct);
        session.Collecting+=()=>{
            collecting++;
            if(busyCancel)session.Handle(false);
            if(changed)Win.seq++;
        };
        var capture=session.Run();
        Must(Meter.Current==null&&Win.KeysHeld.SetEquals(new[]{411}),"toolbar or extra hotkey");
        var picker=LineOverlay.Current;
        picker.Pick(first-Win.at);
        while(end<Win.at||end>Win.at+Win.view){
            int delta=end<first?-157:157;
            Win.at=Math.Clamp(Win.at+delta,0,Win.h-Win.view);Win.Refresh();Clock.Pulse();
        }
        picker.Pick(end-Win.at);
        for(int n=0;n<5&&!capture.IsCompleted;n++)Clock.Pulse();
        var result=capture.WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();
        Must(!LineOverlay.Visible&&Meter.Current==null&&Win.KeysHeld.Count==0&&collecting==1,"quiet session left a surface");
        return result;
    }
    static void Bytes(Delivery d,string[] names){
        Must(d.Files.Select(f=>f.Name).SequenceEqual(names),"wrong sorted names");
        for(int i=1;i<names.Length;i++)Must(File.ReadAllBytes("web/media/"+names[i][3..]).SequenceEqual(d.Files[i].Bytes),"different file bytes");
    }
    static void CopyOnce(Delivery d){
        var fileSet=d.Save(temp);int calls=0;
        bool Drop(string[] paths,uint seq){
            Must(paths.SequenceEqual(fileSet)&&seq==Win.seq,"different clipboard links");
            var p=Delivery.EncodeDrop(paths);
            Must(BitConverter.ToInt32(p,0)==20&&BitConverter.ToInt32(p,16)==1,"header");
            Must(Encoding.Unicode.GetString(p,20,p.Length-20)==string.Join("\0",paths)+"\0\0","unicode list");
            Must(Directory.GetFiles(Path.GetDirectoryName(paths[0])).Length==paths.Length,"sidecar included");
            calls++;return true;
        }
        Must(!d.CopyVerified(fileSet,()=>Win.seq+1,Drop)&&calls==0,"overwrote new clipboard");
        var forged=(string[])fileSet.Clone();forged[0]=Path.Combine(temp,"stale.png");
        Must(!d.CopyVerified(forged,()=>Win.seq,Drop)&&calls==0,"stale batch accepted");
        Must(PocketBatch.Prepare(d,forged)==null,"forged pocket");
        var pouch=PocketBatch.Prepare(d,fileSet);
        Must(pouch!=null&&pouch.Count==fileSet.Length,"bad pocket count");
        Must(pouch.Visible(0).Select(pouch.Name).SequenceEqual(fileSet.Select(Path.GetFileName)),"incorrect order in pocket");
        using(var lease=pouch.Verify())Must(lease!=null,"file validation failed");
        var original=File.ReadAllBytes(fileSet.Last());
        var changed=(byte[])original.Clone();changed[changed.Length/2]^=1;
        File.WriteAllBytes(fileSet.Last(),changed);
        Must(!d.CopyVerified(fileSet,()=>Win.seq,Drop)&&calls==0,"same-size substitution before first copy");
        File.WriteAllBytes(fileSet.Last(),original);
        Must(d.CopyVerified(fileSet,()=>Win.seq,Drop)&&calls==1,"could not deliver batch");
        Must(!d.CopyVerified(fileSet,()=>Win.seq,Drop)&&calls==1,"duplicate publication");
    }
    static void Reject(Outcome o,string message){
        var d=Delivery.Prepare(o);
        Must(!d.Complete,message);
        var paths=d.Save(temp);
        Must(paths.All(p=>Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(p)))=="Review"),"incomplete set in outbox");
        Must(PocketBatch.Prepare(d,paths)==null,"offered copy for review folder");
        Must(!d.CopyVerified(paths,()=>Win.seq,(p,s)=>throw new Exception("published a partial result")),message);
    }
    static void CheckReferences(){
        Reject(Choose(482,1176,"pdf-conflict"),"different PDF versions");
        var trusted=Path.GetFullPath("web/media/验收要求.pdf");
        var wrong=File.ReadAllBytes("web/media/其他项目.pdf");
        var conflict=Path.GetFullPath(Path.Combine(temp+"-independent","验收要求.pdf"));
        Directory.CreateDirectory(Path.GetDirectoryName(conflict));
        var padding=Enumerable.Repeat((byte)32,File.ReadAllBytes(trusted).Length-wrong.Length);
        File.WriteAllBytes(conflict,wrong.Concat(padding).ToArray());
        Must(Formats.Valid("验收要求.pdf",File.ReadAllBytes(conflict)),"invalid negative fixture");
        foreach(string variant in new[]{"copy-only","save-only"}){
            var capture=Choose(482,1176,variant);
            var d=Delivery.Prepare(capture);
            Must(!d.Complete&&d.NeedsReference&&d.ReferenceSlots().SequenceEqual(new[]{2}),variant+" reference slot");
            var paths=d.Save(temp);
            Must(paths.Length==3&&paths.All(x=>x.Contains("Review")),"pending batch not in Review");
            Must(!d.CopyVerified(paths,()=>Win.seq,(p,s)=>true),"auto-published a single-source PDF");
            var batch=PocketBatch.Prepare(d,paths);
            Must(batch!=null&&batch.NeedsReference,"no pending state");
            int sent=0;
            bool Post(string[] output){
                Must(output.SequenceEqual(paths),"wrong order or reference file included in output");
                sent++;return true;
            }
            foreach(var picks in new[]{null,Array.Empty<string>(),new[]{Path.GetFullPath(paths[2])},
                 new[]{conflict},new[]{trusted,trusted},new[]{"relative.pdf"}}){
                Must(!batch.Republish(picks,Post)&&sent==0&&batch.NeedsReference,"accepted bad reference");
            }
            Must(!batch.Republish(new[]{trusted},_=>false)&&batch.NeedsReference,"failed copy cleared review");
            Must(batch.Republish(new[]{trusted},Post)&&sent==1&&!batch.NeedsReference,"correct reference rejected");
            Must(batch.Republish(null,Post)&&sent==2,"confirmed re-copy required another reference");
            capture.Warning=true;
            Reject(capture,"warning allowed another path to clipboard");
        }
        Console.WriteLine("PASS PDF conflict, single-source copies, cancelled, self, equal-length and matched references.");
    }
    public static void Run(){
        temp=Path.Combine("build","quiet-checks",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        PocketTests.Run();
        DirectPathTests.Run(variant=>Choose(482,1176,variant,direct:true));
        FileDownloadTests.Run(variant=>Choose(482,1176,variant,direct:true));
        CheckReferences();
        StorageTests.Run((variant)=>Choose(482,1176,variant),temp);
        var down=Choose(482,1176);
        var job=Delivery.Prepare(down);
        Must(job.Complete&&down.CheckedAll,"normal acquisition "+down.Notice);
        var names=new[]{"01_聊天记录.png","02_导轨座-B.png","03_验收要求.pdf"};
        Bytes(job,names);CopyOnce(job);
        Must(job.Pins.Select(f=>f.Middle).SequenceEqual(new[]{251,514}),"misplaced pins");
        Directory.CreateDirectory("build/quiet-example");
        foreach(var f in job.Files)File.WriteAllBytes("build/quiet-example/"+f.Name,f.Bytes);
        var reverse=Choose(1176,482);var up=Delivery.Prepare(reverse);
        Must(up.Complete&&up.Files.Count==3,"reverse");
        for(int i=0;i<3;i++)Must(up.Files[i].Bytes.SequenceEqual(job.Files[i].Bytes),"moved pixels or order on reverse");
        Bytes(up,names);CopyOnce(up);
        Console.WriteLine("PASS no toolbar, only Esc, native file list once, zero extra files, forward and reverse byte identity.");
        foreach(string provider in new[]{"generic","mixed"}){
            var alternative=Delivery.Prepare(Choose(482,1176,provider));
            Must(alternative.Complete&&alternative.Pins.Count==2,"missing alternative rows "+provider+" "+alternative.Reason);
            Bytes(alternative,names);
        }
        foreach(string provider in new[]{"contacts","displaced"}){
            var ignored=Delivery.Prepare(Choose(482,1176,provider));
            Must(!ignored.Complete&&ignored.ScreenshotOnly&&Win.saved.Count+Win.copied.Count==0,"unverified list "+provider);
        }
        var prose=Delivery.Prepare(Choose(20,247,"generic"));
        Must(prose.Complete&&prose.Files.Count==1&&Win.saved.Count+Win.copied.Count==0,"used a filename mentioned in text");
        Console.WriteLine("PASS standard ListItem and mixed UIA, exact photo + PDF, filename in prose ignored, contacts and displaced lists refused.");
        var text=Delivery.Prepare(Choose(20,247));
        Must(text.Complete&&text.Pins.Count==0&&text.Files.Count==1,"text only");CopyOnce(text);
        var every=Delivery.Prepare(Choose(0,Win.h));CopyOnce(every);
        Bytes(every,new[]{"01_聊天记录.png","02_旧方案-A.png","03_导轨座-B.png","04_验收要求.pdf","05_用料清单.csv"});
        Must(every.Complete&&every.Pins.Count==4,"full order");
        Reject(Choose(338,1176),"split");
        Reject(Choose(482,1176,"menu"),"missing document");
        Reject(Choose(482,1176,"bitmap"),"bitmap instead of original");
        Reject(Choose(482,1176,"mismatch"),"wrong filename");
        Reject(Choose(482,1176,"owner"),"clipboard owner changed");
        Reject(Choose(482,1176,"switch"),"switched window");
        Reject(Choose(482,1176,changed:true),"clipboard changed mid selection");
        Must(Win.saved.Count+Win.copied.Count==0,"touched menu after external copy");
        Must(Choose(482,1176,busyCancel:true)==null,"user cancel while collecting");
        Must(Win.saved.Count+Win.copied.Count==0,"cancellation still issued menu command");
        Console.WriteLine("PASS cancelled, clipped, unavailable, mismatched, changed clipboard, wrong owner and switched window.");
        down.Files.Add(new Asset("其他项目.pdf",File.ReadAllBytes("web/media/其他项目.pdf")));
        Reject(down,"stale attachment");
        Must(Delivery.Prepare(down).Files.All(f=>!f.Name.Contains("其他项目")),"leaked previous project into review");
        down.Files.RemoveAt(down.Files.Count-1);
        var row=down.Seen.Rows.First();
        row.bounds=new Rectangle(0,-1,100,80);Reject(down,"unlinked attachment");
        var repeat=reverse.Seen.Rows.OrderBy(r=>r.bounds.Top).First();
        var repeated=new Rectangle(80,360,101,48);
        var duplicate=reverse.Seen.Add(repeated,true,repeat.name);duplicate.asset=repeat.asset;duplicate.issue=null;duplicate.method="复制";
        reverse.Link(duplicate.asset,duplicate.bounds);
        var dup=Delivery.Prepare(reverse);
        Must(dup.Complete&&dup.Files.Count==3&&dup.Pins.Select(m=>m.Number).SequenceEqual(new[]{2,2,3}),"repeat attachment");
        var unicode=new[]{@"C:\图纸 甲\01_聊天记录.png",@"D:\资料\02_导轨座(最终).pdf"};
        var raw=Delivery.EncodeDrop(unicode);Must(Encoding.Unicode.GetString(raw,20,raw.Length-20)==string.Join("\0",unicode)+"\0\0","wide chars");
        foreach(var invalid in new[]{Array.Empty<string>(),new[]{"bad\0file"},Enumerable.Repeat("a",32).ToArray()}){
            try{Delivery.EncodeDrop(invalid);throw new Exception("invalid list");}catch(InvalidDataException){}
        }
        Console.WriteLine("PASS one screenshot, four files, verified text-only, no stale sources, duplicate anchors, UTF-16 and capacity limits.");
    }
}
