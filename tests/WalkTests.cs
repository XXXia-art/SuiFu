using SuiFu;
using System.Drawing;
static class WalkTests {
 static void Must(bool good,string item){if(!good)throw new Exception("walk "+item);}
 public static void Types(){
   var labels=new Dictionary<string,string>{
      {"文件\n零件图.pdf\n84 KB","零件图.pdf"},
      {"客户 A\n文件\r\n端板 v2.3.SLDPRT\r\n5 MB","端板 v2.3.SLDPRT"},
      {"File\nQuote 02.docx\n280 KB","Quote 02.docx"},
      {"檔案\n說明書.pdf\n230 KB","說明書.pdf"},
      {"[文件]报价（第二版）.xlsx","报价（第二版）.xlsx"},
      {"[File]\r\nBase Plate.step\n17 KB","Base Plate.step"},
      {"[檔案] 说明书.pdf 90 KB","说明书.pdf"},
      {"文件名：4.25 文件(2).zip","4.25 文件(2).zip"}
   };
   foreach(var pair in labels)Must(Formats.Describe("mmui::ChatBubbleItemView",pair.Key,out bool image,out string name)&&!image&&name==pair.Value&&Formats.Accepts(name),pair.Key);
   Must(!Formats.Describe("mmui::ChatTextItemView","[文件]客户报价.pdf",out _,out _),"text");
   Must(!Formats.Describe("mmui::ChatBubbleItemView","看看这个链接",out _,out _),"link");
   Must(Formats.Describe("mmui::ChatBubbleReferItemView","[图片]",out bool img,out _)&&img,"image");
   foreach(var name in new[]{"图片","圖片","Image","[图片]"})
     Must(Formats.Describe("mmui::ChatBubbleReferItemView",name,out bool pic,out _)&&pic,"plain image label");
   Must(Formats.VideoMessage("mmui::ChatBubbleReferItemView","视频\n00:17")&&Formats.Video("安装演示.mp4"),"video");
   Must(!Formats.VideoMessage("mmui::ChatTextItemView","视频")&&!Formats.Video("安装演示.pdf"),"non-video");
   Must(!Formats.Accepts("图纸.pdf.exe")&&!Formats.Accepts("..\\秘密.txt")&&!Formats.Accepts("运行.lnk"),"hazards");
   Must(!Formats.Valid("伪装.pdf",new byte[]{77,90,37,80,68,70,45}),"header");
   Must(Formats.Valid("参数.csv",new byte[]{65,44,66}),"small csv");
   Must(Formats.Valid("产品.stp",System.Text.Encoding.ASCII.GetBytes("ISO-10303-21;")),"step");
   var ledger=new Ledger();
   var a=ledger.Add(new Rectangle(3,30,125,60),false,"需求.pdf");
   var b=ledger.Add(new Rectangle(4,33,125,60),false,"需求.pdf");
   var c=ledger.Add(new Rectangle(3,130,125,60),false,"需求.pdf");
   Must(a==b&&c!=b&&!ledger.Reliable,"rows");
   a.asset=new Asset("需求.pdf",new byte[20]);a.method="复制";a.issue=null;
   Must(!ledger.Reliable,"missing second");
   c.asset=a.asset;c.issue=null;c.method="另存为";
   Must(ledger.Reliable,"complete");
   ledger.Partial(new Rectangle(3,148,125,42));
   Must(ledger.Reliable&&ledger.Unresolved==0,"resurfaced row");
   ledger.Partial(new Rectangle(3,192,125,42));
   Must(!ledger.Reliable&&ledger.Unresolved==1,"unresolved clipped row");
   var media=new AttachmentRow{voice=true};
   Must(media.voice&&!media.video,"audio only");
   media=new AttachmentRow{video=true};
   Must(!media.voice&&media.video,"video only");
   var result=new Outcome{ClipboardEnd=10,CheckedAll=true};
   Must(result.CheckedAll&&result.ClipboardEnd==10,"ready");
 }
 public static void Replay(int w,int h,int[] px){
   int view=590;
   Frame At(int y){
     var data=new int[w*view];
     for(int k=0;k<view;k++)if(k+y>=0&&k+y<h)Array.Copy(px,(y+k)*w,data,k*w,w);
     return new Frame(w,view,data);
   }
   int bottom=h-view;
   var full=new Stitch(At(0));
   for(int y=0;y<bottom;){
     y=Math.Min(bottom,y+213);Must(full.Push(At(y)).Status==Quality.Aligned,"prep");
   }
   int count=0;
   foreach(int start in new[]{bottom,bottom/2,0}){
     while(full.ViewTop!=start){
       int move=Math.Sign(start-full.ViewTop)*Math.Min(167,Math.Abs(start-full.ViewTop));
       Must(full.Push(At(full.ViewTop+move)).Status==Quality.Aligned,"reposition");
     }
     foreach(int step in new[]{82,146,212}){
       var walk=new Walk(full,full.Finish());int pos=start;
       while(true){
         Must(walk.Check(At(pos))&&walk.At==pos,"correct viewport");
         var changed=At(pos);
         Array.Fill(changed.Pixels,0x00ff00);
         Must(!walk.Check(changed),"wrong chat");
         if(pos<0)Must(!walk.Within(new Rectangle(3,0,130,42)),"before top");
         if(pos>bottom)Must(!walk.Within(new Rectangle(3,view-42,130,42)),"after bottom");
         walk.Visit();count++;
         if(walk.Done)break;
         int next=pos+walk.Direction*step;
         Must(!walk.Move(At(pos)),"stationary");
         Must(!walk.Move(At(pos-walk.Direction*step)),"reversed "+pos+" step "+step+" dir "+walk.Direction+" to "+walk.At);
         Must(walk.Move(At(next)),"advance "+pos+" to "+next);
         pos=next;
         Must(walk.Pages<160,"bound");
       }
       Must(walk.EndSeen&&walk.TopSeen,"coverage");
     }
   }
   Console.WriteLine($"Verified {count} scroll-back views, including overshoot, both directions, stops and switching windows.");
 }
}
