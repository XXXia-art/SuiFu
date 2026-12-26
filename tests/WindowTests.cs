using SuiFu;
using System.Drawing;
static class WindowTests {
    public static Frame MockMain(int scale=100,bool dark=true,bool titleAcross=false,bool rounded=true,int scroll=0,int extra=0){
        int D(int n)=>n*scale/100;
        int w=D(1361),h=D(1016),c=dark?0x1f1f1f:0xf5f5f5;
        int[] p=new int[w*h];
        Array.Fill(p,c);
        void Box(int x,int y,int dx,int dy,int ink){
            for(int j=D(y);j<D(y+dy);j++)Array.Fill(p,ink,j*w+D(x),D(x+dx)-D(x));
        }
        int edge=dark?0x262626:0xe2e2e2,bar=dark?0x242424:0xeaeaea,entry=dark?0x343434:0xdedede;
        Box(0,0,1361,1016,bar);
        Box(90,48,414,962,dark?0x3c3c3e:0xebebeb);
        Box(504,48,851,962,c);
        for(int x=1124;x<=1330;x+=66)Box(x,23,13,2,0x898989);
        for(int y=120;y<968;y+=97){
            Box(108,y+7,55,54,0x435476);
            Box(178,y+16,153,13,0x929291);
            Box(176,y+33,301,10,0x827574);
            Box(175,y+33,328,1,0x484848);
        }
        Box(90,545,414,97,0x07ae6b);
        Box(529,73,43,20,0xcccccc);
        for(int x=1175;x<=1310;x+=40)Box(x,76,12,4,0x939393);
        if(titleAcross)Box(1,48,1354,1,edge);
        Box(504,119,851,1,edge);
        Box(534,120,54,37,0xbca695);
        Box(608,120,80,38,0x303030);
        Box(534,188,54,54,0x987631);
        Box(609,188,100,54,0x303030);
        Box(1268,272,54,54,0x887856);
        Box(1181,272,65,54,0x35cc8e);
        Box(1151,357,95,54,0x35cc8e);
        Box(908,451,43,15,0x888888);
        Box(534,503,54,54,0xbca695);
        Box(609,503,201,183,0x895783);
        if(scroll>0)Box(1340,638,12,77,0x666666);
        if(extra>0)Box(527,626,804,2,entry);
        Box(527,719,804,2,entry);
        if(rounded){
            Box(515,731,2,253,entry);Box(1340,731,2,253,entry);Box(527,995,804,2,entry);
        }
        Box(534,737,3,27,0x06b966);
        for(int i=0;i<6;i++)Box(537+i*46,956,22,17,0x999999);
        return new Frame(w,h,p);
    }
    public static void Run(){
        int count=0;
        foreach(int scale in new[]{100,80,115,125,150,175,200})
        foreach(bool dark in new[]{true,false})
        foreach(bool title in new[]{false,true})
        foreach(int extra in new[]{0,1}){
            int D(int n)=>n*scale/100;
            var f=MockMain(scale,dark,title,true,1,extra);
            var found=ChatLayout.Find(f,new Point(D(905),D(392)),out string reason);
            if(found.Top!=D(120)||found.Bottom!=D(719)||found.Left<D(504)||found.Left>D(510)||found.Right>D(1355)||found.Right<D(1347))
                throw new Exception($"main layout {scale} dark={dark} title={title} extra={extra}, {found} {reason}");
            count++;
        }
        foreach(var p in new[]{new Point(20,612),new Point(465,350),new Point(844,85),new Point(924,810)})
            if(!ChatLayout.Find(MockMain(),p).IsEmpty)throw new Exception("accepted editor, title or left pane");
        Console.WriteLine($"PASS {count} three-column layouts with two top separators, an inset editor and a moving scrollbar. Thread list, title and editor excluded.");
    }
}
