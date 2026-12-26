using SuiFu;
using System.Text.Json;
static class SelectionTests {
    static void Must(bool ok,string detail){if(!ok)throw new Exception("multiselect "+detail);}
    static void Fail(Action fn,string part) {
        try{fn();}catch(InvalidOperationException error){Must(error.Message.Contains(part),"wrong error "+error.Message);return;}
        throw new Exception("multiselect silently accepted "+part);
    }
    static Asset Local(string path)=>new Asset(Path.GetFileName(path),File.ReadAllBytes(path));
    static void WriteFixture(Outcome hold,string id, string file,int width,int height){
        var files=hold.Files.Select(a=>a.Name).Prepend("聊天截图.png").ToArray();
        var msg=new{type="shot",id,items=files,frames=9,width,height,warning=false,notice="",selectionCount=hold.SelectionCount,
            anchors=Array.Empty<object>(),reports=Array.Empty<object>(),checkedAll=true,autoCopy=true};
        File.WriteAllText("build/"+id+".json",JsonSerializer.Serialize(new{msg,source=file,expected=hold.Files.Count}));
    }
    public static void Run(){
        string[] paths={"用料清单.csv","验收要求.pdf","导轨座-B.png","旧方案-A.png"};
        paths=paths.Select(n=>"web/media/"+n).ToArray();
        IntPtr same=new IntPtr(15),other=new IntPtr(16);
        SelectionBatch Read(string[] items)=>SelectionBatch.Load(items,516U,312U,same,Local);
        var b=Read(paths);
        var result=new Outcome();
        b.Bind(result);
        Must(result.Files.Count==4&&result.SelectionCount==4&&b.Count==4&&b.Sequence==516U,"count");
        Must(!b.Preview.Contains("web/media"),"preview exposed path");
        Must(b.Check(result,same,312U,516U,true)=="","correct focus");
        Must(b.Check(result,same,312U,517U,true).Length>0,"changed clipboard");
        Must(b.Check(result,other,312U,516U,true).Length>0,"different window");
        Must(b.Check(result,same,131U,516U,true).Length>0,"different source");
        Must(b.Check(result,same,312U,516U,false).Length>0,"not WeChat");
        Fail(()=>b.Bind(result),"本轮");
        for(int i=0;i<paths.Length;i++)Must(result.Files[i].Bytes.SequenceEqual(File.ReadAllBytes(paths[i])),"originals");
        WriteFixture(result,"bulkOrder","含清单订单.png",724,1526);
        result.Files.RemoveAt(0);
        Must(b.Check(result,same,312U,516U,true).Length>0,"count mismatch");
        var single=new Outcome();
        Read(new[]{paths[2]}).Bind(single);
        WriteFixture(single,"bulkSingle","聊天记录.png",700,804);
        var repeated=new Outcome();
        SelectionBatch.Load(new[]{"A/图纸.png","B/图纸.png","C/图纸.png"},1,2,same,
            p=>new Asset("图纸.png",File.ReadAllBytes(p.StartsWith("C/")?paths[3]:paths[2]))).Bind(repeated);
        Must(repeated.Files.Count==3&&repeated.Files[0].Bytes.SequenceEqual(repeated.Files[1].Bytes)&&!repeated.Files[1].Bytes.SequenceEqual(repeated.Files[2].Bytes),"different paths with same name and bytes");
        Fail(()=>Read(Array.Empty<string>()),"没有读到");
        Fail(()=>Read(Enumerable.Repeat(paths[0],31).ToArray()),"30");
        Fail(()=>Read(new[]{paths[0],"missing.pdf"}),"missing.pdf");
        Fail(()=>Read(new[]{paths[0],"bad.exe"}),"bad.exe");
        Fail(()=>SelectionBatch.Load(new[]{"A.pdf"},1,2,same,p=>new Asset("B.pdf",Local(paths[1]).Bytes)),"A.pdf");
        Fail(()=>SelectionBatch.Load(new[]{"A.pdf"},1,2,same,p=>new Asset("A.pdf",new byte[2])),"A.pdf");
        var buf=new byte[4*1024*1024];
        Fail(()=>SelectionBatch.Load(Enumerable.Repeat("a.csv",26).ToArray(),1,2,same,p=>new Asset("a.csv",buf)),"100 MB");
        Must(SelectionBatch.Load(Enumerable.Repeat("a.csv",25).ToArray(),1,2,same,p=>new Asset("a.csv",buf)).Count==25,"exact byte limit");
        Must(Read(Enumerable.Repeat(paths[0],30).ToArray()).Count==30,"exact count limit");
        Console.WriteLine("PASS. Clipboard selection tests covered original bytes, focused window, owner, sequence, count, stale groups, duplicate names, empty, invalid, inaccessible, 30/31 and 100/104 MiB.");
    }
}
