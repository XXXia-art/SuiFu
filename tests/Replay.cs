using SuiFu;
static class Replay {
 public static int Run(string[] names) {
  Stitch s=null;
  for(int i=2;i<names.Length;i++){
   using var rd=new BinaryReader(File.OpenRead(names[i]));
   int w=rd.ReadInt32(),h=rd.ReadInt32();
   int[] px=new int[w*h];
   Buffer.BlockCopy(rd.ReadBytes(px.Length*4),0,px,0,px.Length*4);
   Frame f=new Frame(w,h,px);
   if(s==null)s=new Stitch(f);
   else {
    var move=s.Push(f);
    Console.WriteLine($"{i-2} {move.Status} {move.Delta} error {move.Error:F3}");
    if(move.Status!=Quality.Aligned)return 10;
   }
  }
  var pixels=s.Finish();byte[] data=new byte[pixels.Length*4];
  Buffer.BlockCopy(pixels,0,data,0,data.Length);
  using var stream=new BinaryWriter(File.Create(names[1]));
  stream.Write(s.Width);stream.Write(s.Height);stream.Write(data);
  return 0;
 }
}
