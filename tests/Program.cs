using SuiFu;
using System.Diagnostics;
static class Check {
 static void Assert(bool good,string info){if(!good)throw new Exception(info);}
 static int total=0;static double ms=0;
 static Frame Slice(int w,int from,int h,int[] all,int extra=0) {
  var frame=new int[w*h];Array.Copy(all,from*w,frame,0,w*h);
  if(extra>0)for(int i=0;i<extra*11;i++)frame[i*53%frame.Length]^=0x0b0103;
  return new Frame(w,h,frame);
 }
 static void Exercise(int[] data,int width,int height,int view,int step,bool reverse) {
  int stop=height-view, start=reverse?stop:0, dir=reverse?-1:1;
  var s=new Stitch(Slice(width,start,view,data));
  Assert(s.Push(s.Last).Status==Quality.Same,"static");
  var export=new Outcome{Width=width,Height=height,Notice="",Warning=false};
  var f=new Asset("a.png",new byte[]{});
  var expected=new List<int>();
  int anchor=100;
  export.Link(f,new System.Drawing.Rectangle(18,s.Position+anchor,40,55));
  expected.Add(start+anchor);
  for(int x=start;;) {
   int to=Math.Min(stop,Math.Max(0,x+step*dir));
   var frame=Slice(width,to,view,data);
   var before=Stopwatch.GetTimestamp();var r=s.Push(frame);
   ms+=Stopwatch.GetElapsedTime(before).TotalMilliseconds;total++;
   Assert(r.Status==Quality.Aligned && r.Delta==to-x,$"bad move {x}->{to} delta={r.Delta}, status={r.Status}, error={r.Error}");
   export.Link(f,new System.Drawing.Rectangle(18,s.Position+anchor,40,55));
   expected.Add(to+anchor);
   if(to==stop||to==0)break;
   x=to;
  }
  Assert(s.Height==height,"height");
  export.Top=s.MinY;export.Frames=s.Count;
  export.Link(f,new System.Drawing.Rectangle(25,s.MinY-8,25,36));
  export.Link(f,new System.Drawing.Rectangle(25,s.MinY+height-8,25,36));
  var mapped=export.Anchors(f);
  Assert(mapped.Select(b=>b[1]).SequenceEqual(expected),"rows no longer align with first frame");
  Assert(mapped.All(b=>b[0]==18&&b[2]==40&&b[3]==55),"changed bounds");
  Assert(export.Anchors(new Asset("a.png",new byte[]{})).Length==0,"stale file association");
  Assert(s.Finish().SequenceEqual(data),"wrong reconstruction");
  Console.WriteLine($"Exact pixels {width}x{height}  viewport {view}  dy {dir*step}  frames {s.Count}");
 }
 public static int Main(string[] args) {
  if(args.Length>0&&args[0]=="--integrity"){IntegrityTests.Run();VisualTests.Run();return 0;}
  if(args.Length>0&&args[0]=="--window"){WindowTests.Run();return 0;}
  if(args.Length>0 && args[0]=="--replay")return Replay.Run(args);
  if(args.Length>0&&args[0]=="--lines"){LineTests.Run();return 0;}
  if(args.Length>0&&args[0]=="--selection"){SelectionTests.Run();return 0;}
  if(args.Length>0&&args[0]=="--provider")return ProviderTest.Run();
  PacketTests.Test();
  WalkTests.Types();
  foreach(string path in args){
   using var br=new BinaryReader(File.OpenRead(path));int w=br.ReadInt32(),h=br.ReadInt32();
   int[] data=new int[w*h];Buffer.BlockCopy(br.ReadBytes(data.Length*4),0,data,0,data.Length*4);
   WalkTests.Replay(w,h,data);
   foreach(int dx in new[]{58,207,329,436})foreach(bool up in new[]{true,false})Exercise(data,w,h,590,dx,up);
   var test=new Stitch(Slice(w,0,590,data));
   Assert(test.Push(Slice(w,700,590,data)).Status==Quality.Uncertain,"accepted skipped section");
   Assert(test.Height==590,"gap changed output");
   Assert(test.Push(Slice(w,220,590,data)).Delta==220,"failed recovery");
   Assert(test.Push(Slice(w,330,590,data,14)).Delta==110,"small noise");
   Assert(test.Push(Slice(w,95,590,data)).Delta==-235,"turn");
   Assert(test.Push(Slice(w,220,590,data)).Delta==125,"turn back");
   Assert(test.Height==920,"reverse duplicated");
   var tiny=new Stitch(Slice(w,0,590,data),700);
   Assert(tiny.Push(Slice(w,212,590,data)).Status==Quality.Limit && tiny.Height==590,"limit");
  }
  var rep=Enumerable.Range(0,720*256).Select(n=>((n/256)%120>74)?0xFF22FD:0).ToArray();
  Assert(Stitch.Match(Slice(256,0,550,rep),Slice(256,60,550,rep)).Status==Quality.Uncertain,"repeated");
  Console.WriteLine($"Verified {total} scroll transitions. Mean {ms/total:F2} ms");return 0;
 }
}
