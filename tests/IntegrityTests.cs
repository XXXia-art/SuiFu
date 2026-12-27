using System.Buffers.Binary;
using System.Drawing;
using System.Text;
using SuiFu;

// All inputs are synthetic or bundled in web/media. Keep these cases independent
// of WeChat, the display, PDF readers, and the operating system clipboard.
static class IntegrityTests {
    static void Check(bool ok,string message){
        if(!ok)throw new Exception("attachment integrity: "+message);
    }
    static void RepairCrc(byte[] data,int start,int stop){
        uint crc=0xffffffff;
        for(int n=start;n<stop;n++){
            crc^=data[n];
            for(int j=0;j<8;j++)crc=(crc&1)!=0?(crc>>1)^0xedb88320u:crc>>1;
        }
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(stop),~crc);
    }
    static byte[] Ascii(string s)=>Encoding.ASCII.GetBytes(s);
    static void Pdf(){
        var full=File.ReadAllBytes("web/media/验收要求.pdf");
        Check(Formats.Valid("客户资料.PDF",full),"intact PDF");
        Check(ContentChecks.Pdf(full.Concat(Ascii(" \r\n\t")).ToArray()),"trailing whitespace");
        var end=full.AsSpan().LastIndexOf(Ascii("%%EOF"));
        foreach(var length in new[]{0,5,30,8192,end-4,end,end+4})
            Check(!Formats.Valid("客户.pdf",full[..length]),"truncated PDF at "+length);
        Check(!ContentChecks.Pdf(full.Concat(Ascii("\n3 0 obj\n<<")).ToArray()),"incomplete incremental save");
        var damaged=(byte[])full.Clone();
        var at=damaged.AsSpan().LastIndexOf(Ascii("startxref"));
        for(int i=at+9;i<end;i++)if(damaged[i]>='0'&&damaged[i]<='9')damaged[i]=(byte)'0';
        Check(!ContentChecks.Pdf(damaged),"zero xref offset");
        // Both PDF cross-reference forms and compact delimiters.
        var body="%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\n";
        string Finish(string data)=>body+data+"\nstartxref\r\n"+body.Length+"\r\n%%EOF\r\n";
        var classic=Finish("xref\n0 2\n0000000000 65535 f \n0000000009 00000 n \ntrailer\n<</Size 2/Root 1 0 R>>");
        var stream=Finish("2 0 obj\n<</Type/XRef /W[1 2 1]/Size 3/Length 12>>\nstream\n012345678901\nendstream\nendobj");
        Check(ContentChecks.Pdf(Ascii(classic))&&ContentChecks.Pdf(Ascii(stream)),"classic or stream xref");
        Check(!ContentChecks.Pdf(Ascii(stream.Replace("/XRef","/Font"))),"ordinary object as xref");
        Check(!ContentChecks.Pdf(Ascii(stream.Replace("endstream",""))),"cut xref stream");
        Check(!ContentChecks.Pdf(Ascii(classic.Replace("trailer","garbage"))),"missing trailer");
        Check(!ContentChecks.Pdf(Ascii(classic.Replace("startxref","fake"))),"missing startxref");
        Check(!ContentChecks.Pdf(Ascii(classic.Replace(body.Length+"\r\n%%EOF","9999999999\r\n%%EOF"))),"offset overflow");
        Console.WriteLine("PASS PDF last revision, truncated 8192-byte fixture, offset bounds and xref formats.");
    }
    static void Png(){
        var full=File.ReadAllBytes("web/media/导轨座-B.png");
        Check(Formats.Valid("客户.PNG",full)&&ContentChecks.PngPixels(full),"intact photo");
        foreach(var n in new[]{0,8,24,57,4096,full.Length-12,full.Length-1})
            Check(!Formats.Valid("图片.png",full[..n]),"truncated PNG at "+n);
        foreach(var offset in new[]{0,9,16,25,36,4095,full.Length-1}){
            var broken=(byte[])full.Clone();broken[offset]^=2;
            Check(!ContentChecks.Png(broken),"PNG signature, bounds or CRC failed at "+offset);
        }
        Check(!ContentChecks.Png(full.Concat(new byte[]{0}).ToArray()),"data after IEND");
        var png=NativeTests.Encode(160,104,new int[160*104]);
        Check(ContentChecks.PngPixels(png),"valid small PNG");
        // CRC-correct IDAT with corrupted zlib checksum.
        var bad=(byte[])png.Clone();
        int crc=41+BinaryPrimitives.ReadInt32BigEndian(bad.AsSpan(33));
        bad[crc-1]^=1;RepairCrc(bad,37,crc);
        Check(ContentChecks.Png(bad)&&!ContentChecks.PngPixels(bad),"Adler check");
        var size=(byte[])png.Clone();size[23]++;
        RepairCrc(size,12,29);
        Check(ContentChecks.Png(size)&&!ContentChecks.PngPixels(size),"wrong scanline count");
        var huge=(byte[])png.Clone();huge[16]=0x60;
        RepairCrc(huge,12,29);
        Check(!ContentChecks.PngPixels(huge),"huge dimensions");
        var one=NativeTests.Encode(1,1,new int[]{0x00ff22});
        one[28]=1;RepairCrc(one,12,29);
        Check(ContentChecks.PngPixels(one),"Adam7 single pixel");
        Console.WriteLine("PASS PNG 4096-byte cut, chunk order and CRC, decompression, checksum and dimension limits.");
    }
    static void Photos(){
        var small=new Asset("导轨座-B.png",NativeTests.Encode(160,104,new int[160*104]));
        var full=new Asset(small.Name,File.ReadAllBytes("web/media/"+small.Name));
        var other=new Asset(small.Name,File.ReadAllBytes("web/media/旧方案-A.png"));
        var card=new Rectangle(20,120,250,163);
        Check(PhotoProof.Dimensions(full)==new Size(1600,1040),"original size");
        Check(!PhotoProof.Usable(small,card)&&PhotoProof.Usable(full,card),"thumbnail mistaken for original");
        Check(PhotoProof.Choose(small,null,card,out var issue)==null&&issue.Contains("缩略图"),"preview only");
        Check(PhotoProof.Choose(small,small,card,out _)==null,"duplicate preview");
        Check(PhotoProof.Choose(null,full,card,out _)==full,"save original only");
        Check(PhotoProof.Choose(full,full,card,out _)==full,"identical photos");
        Check(PhotoProof.Choose(full,other,card,out _)==null,"different photos, same size");
        Check(!PhotoProof.SameShape(new Size(160,104),new Size(104,160)),"rotated image");
        Check(PhotoProof.SameShape(new Size(160,103),new Size(1600,1040)),"rounding");
        var a=new byte[48*48*3];var b=Enumerable.Repeat((byte)6,a.Length).ToArray();
        Check(PhotoProof.SamePreview(a,b)&&!PhotoProof.SamePreview(null,b),"similar or missing pixels");
        Array.Fill(b,(byte)240,0,48*6*3);
        Check(!PhotoProof.SamePreview(a,b),"different content");
        Console.WriteLine("PASS original, thumbnail, differing photos, rounding, same shape and missing pixels.");
    }
    public static void Run(){Pdf();Png();Photos();}
}
