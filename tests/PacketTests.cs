using SuiFu;
static class PacketTests {
    static void Fails(Action run) {
        try{run();}catch(InvalidDataException){return;}
        throw new Exception("Accepted invalid transfer");
    }
    public static void Test() {
        string[] names={"聊天记录.png","导轨座-B.png","验收要求.pdf"};
        var p=new Packet();
        Fails(()=>p.Seal());Fails(()=>p.Begin("bad",32));Fails(()=>p.Begin("invalid",0));
        p.Begin("A",3);
        Fails(()=>p.BeginFile("01_..\\other.png",1200));
        Fails(()=>p.BeginFile("01_A.jpg:secret.png",1200));
        Fails(()=>p.BeginFile("01_A.exe",1200));
        Fails(()=>p.BeginFile("01_x.pdf",1200));
        Fails(()=>p.BeginFile("01_x.png",21000000));
        p.BeginFile("01_聊天.png",100);
        Fails(()=>p.Add(new byte[100]));p.Clear();
        p.Begin("B",3);
        for(int i=0;i<3;i++){
            var data=File.ReadAllBytes("web/media/"+names[i]);
            p.BeginFile((i+1).ToString("00")+"_"+names[i],data.Length);
            foreach(var part in data.Chunk(15000))p.Add(part);
            if(i<2)Fails(()=>p.Seal());
        }
        p.Seal();
        var paths=p.Publish("build/work");
        if(paths.Length!=3||!p.Ready)throw new Exception("count");
        for(int i=0;i<3;i++) {
            if(!File.ReadAllBytes(paths[i]).SequenceEqual(File.ReadAllBytes("web/media/"+names[i])))throw new Exception("bytes");
        }
        var image=new Asset(names[1],File.ReadAllBytes("web/media/"+names[1]));
        var pdf=new Asset(names[2],File.ReadAllBytes("web/media/"+names[2]));
        var altered=new Asset(names[1],(byte[])image.Bytes.Clone());
        altered.Bytes[908]^=1;
        if(!p.MatchesCapture(new List<Asset>{pdf,image})||p.MatchesCapture(new List<Asset>{altered,pdf})||
           p.MatchesCapture(new List<Asset>{image})||p.MatchesCapture(new List<Asset>{pdf,pdf})||
           p.MatchesCapture(new List<Asset>{pdf,image,image})||p.MatchesCapture(null)||
           p.MatchesCapture(new List<Asset>{pdf,new Asset("错件.png",image.Bytes)}))throw new Exception("unverified candidates");
        p.Clear();Fails(()=>p.Publish("build/work"));
        if(p.MatchesCapture(new List<Asset>{pdf,image}))throw new Exception("stale capture");
        var more=new List<Asset>{
           new Asset("清单.csv",System.Text.Encoding.UTF8.GetBytes("项目,数量\\r\\n支座,2")),
           new Asset("导轨座.step",System.Text.Encoding.ASCII.GetBytes("ISO-10303-21;")),
           new Asset("规格.docx",new byte[]{80,75,3,4,13,10}),
           new Asset("图纸.zip",new byte[]{80,75,5,6,1,10})
        };
        p.Begin("C",5);p.BeginFile("01_聊天记录.png",image.Bytes.Length);p.Add(image.Bytes);
        foreach(var a in more){p.BeginFile((p.Count+1).ToString("00")+"_"+a.Name,a.Bytes.Length);p.Add(a.Bytes);}
        p.Seal();if(!p.MatchesCapture(more))throw new Exception("mixed data");
        var disk=p.Publish("build/work");
        for(int i=0;i<more.Count;i++)if(!File.ReadAllBytes(disk[i+1]).SequenceEqual(more[i].Bytes))throw new Exception("mixed output");
        Console.WriteLine("Clipboard authorization checks passed for mixed types, changed contents, wrong names, wrong count and stale batches.");
        Console.WriteLine("Transfer checks passed. All three original files preserved byte for byte.");
    }
}
