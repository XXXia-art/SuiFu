using System;
using System.IO;
using System.IO.Compression;


namespace SuiFu {
    // Transport checks. These reject incomplete downloads before a candidate
    // reaches the clipboard. They cannot establish the intended revision.
    internal static class ContentChecks {
        static uint Be(byte[] b,int p){
            return ((uint)b[p]<<24)|((uint)b[p+1]<<16)|((uint)b[p+2]<<8)|b[p+3];
        }
        static bool At(byte[] b,int p,string text){
            if(p<0||p>b.Length-text.Length)return false;
            for(int i=0;i<text.Length;i++)if(b[p+i]!=text[i])return false;
            return true;
        }
        static bool Space(byte v){return v==9||v==10||v==12||v==13||v==32;}
        static bool Digit(byte v){return v>=48&&v<=57;}
        static void Trim(byte[] b,ref int end){while(end>0&&Space(b[end-1]))end--;}
        static void Skip(byte[] b,ref int p,int end){while(p<end&&Space(b[p]))p++;}
        static bool Number(byte[] b,ref int p,int end){
            int start=p;
            while(p<end&&Digit(b[p]))p++;
            return p>start&&p-start<=10&&p<end&&Space(b[p]);
        }
        // Require the last revision to be closed. Do not accept an old EOF
        // somewhere in a partly downloaded incremental update.
        internal static bool Pdf(byte[] b){
            if(b==null||b.Length<36||!At(b,0,"%PDF-")||!Digit(b[5])||b[6]!='.'||!Digit(b[7])||!Space(b[8]))return false;
            int end=b.Length;
            Trim(b,ref end);
            if(end<24||!At(b,end-5,"%%EOF")||!Space(b[end-6]))return false;
            end-=5;Trim(b,ref end);
            int pos=end;
            while(pos>0&&Digit(b[pos-1]))pos--;
            if(pos==end||end-pos>10||pos==0||!Space(b[pos-1]))return false;
            long offset=0;
            for(int i=pos;i<end;i++)offset=offset*10+b[i]-48;
            Trim(b,ref pos);
            int stop=pos-9;
            if(stop<10||!At(b,stop,"startxref")||!Space(b[stop-1])||offset<9||offset>=stop)return false;
            int p=(int)offset;
            Skip(b,ref p,stop);
            if(At(b,p,"xref")&&p+4<stop&&Space(b[p+4])){
                p+=4;Skip(b,ref p,stop);
                if(!Number(b,ref p,stop))return false;
                Skip(b,ref p,stop);
                if(!Number(b,ref p,stop))return false;
                for(int i=stop-7;i>=p;i--){
                    if(b[i]!='t'||!At(b,i,"trailer"))continue;
                    int at=i+7;Skip(b,ref at,stop);
                    if(At(b,at,"<<"))return true;
                }
                return false;
            }
            // PDF 1.5+ may use a compressed cross-reference stream instead.
            if(!Number(b,ref p,stop))return false;
            Skip(b,ref p,stop);
            if(!Number(b,ref p,stop))return false;
            Skip(b,ref p,stop);
            if(!At(b,p,"obj"))return false;
            p+=3;Skip(b,ref p,stop);
            if(!At(b,p,"<<"))return false;
            bool type=false;
            for(int i=p;i<stop;i++){
                if(b[i]=='/'&&At(b,i,"/Type")){
                    int at=i+5;Skip(b,ref at,stop);
                    if(At(b,at,"/XRef"))type=true;
                }
                if(b[i]=='s'&&At(b,i,"stream")){
                    if(!type)return false;
                    for(int z=stop-9;z>i+6;z--)if(b[z]=='e'&&At(b,z,"endstream"))return true;
                    return false;
                }
            }
            return false;
        }
        static readonly uint[] Table=InitCrc();
        static uint[] InitCrc(){
            var t=new uint[256];
            for(int n=0;n<t.Length;n++){
                uint v=(uint)n;
                for(int j=0;j<8;j++)v=(v&1)!=0?(v>>1)^0xedb88320u:v>>1;
                t[n]=v;
            }
            return t;
        }
        static uint Crc(byte[] b,int start,int end){
            uint c=0xffffffff;
            for(int i=start;i<end;i++)c=(c>>8)^Table[(c^b[i])&255];
            return ~c;
        }
        static int Channels(int type,int depth){
            if(depth!=1&&depth!=2&&depth!=4&&depth!=8&&depth!=16)return 0;
            if(type==0)return 1;
            if(type==3&&depth!=16)return 1;
            if(depth<8)return 0;
            return type==2?3:type==4?2:type==6?4:0;
        }
        internal static bool Png(byte[] b){
            if(b==null||b.Length<57||Be(b,0)!=0x89504e47||Be(b,4)!=0x0d0a1a0a||
                Be(b,8)!=13||!At(b,12,"IHDR")||Be(b,16)==0||Be(b,20)==0||
                Be(b,16)>int.MaxValue||Be(b,20)>int.MaxValue||
                Channels(b[25],b[24])==0||b[26]!=0||b[27]!=0||b[28]>1)return false;
            bool palette=false,data=false,ended=false;
            int bytes=0;
            for(int p=8;p<=b.Length-12;){
                uint size=Be(b,p);
                if(size>b.Length-p-12)return false;
                int tag=p+4,n=(int)size,crc=p+8+n;
                if(Crc(b,tag,crc)!=Be(b,crc))return false;
                if(At(b,tag,"IDAT")){
                    if(ended||b[25]==3&&!palette)return false;
                    data=true;bytes+=n;
                }else{
                    if(data)ended=true;
                    if(At(b,tag,"IEND"))return bytes>=8&&n==0&&crc+4==b.Length;
                    if(At(b,tag,"IHDR")&&p!=8)return false;
                    if(At(b,tag,"PLTE")){
                        if(data||palette||n==0||n%3!=0||n>768)return false;
                        palette=true;
                    }
                }
                p=crc+4;
            }
            return false;
        }
        // Decode bounded scanlines, not a rendered image. The DeflateStream in
        // both supported runtimes expects the raw deflate stream inside zlib.
        static readonly int[,] Adam={{0,0,8,8},{4,0,8,8},{0,4,4,8},{2,0,4,4},{0,2,2,4},{1,0,2,2},{0,1,1,2},{0,0,1,1}};
        internal static bool PngPixels(byte[] b){
            if(!Png(b))return false;
            int w=(int)Be(b,16),h=(int)Be(b,20),bits=b[24]*Channels(b[25],b[24]);
            if(w>100000||h>100000||(long)w*h>100000000||((long)w*h*bits+7)/8+h>256L*1024*1024)return false;
            try{
                using(var packed=new MemoryStream()){
                    for(int p=8;p<=b.Length-12;){
                        int n=(int)Be(b,p);
                        if(At(b,p+4,"IDAT"))packed.Write(b,p+8,n);
                        p+=12+n;
                    }
                    int len=(int)packed.Length;
                    var z=packed.GetBuffer();
                    if((z[0]&15)!=8||z[0]>120||(z[1]&32)!=0||(256*z[0]+z[1])%31!=0)return false;
                    using(var ms=new MemoryStream(z,2,len-6,false))
                    using(var input=new DeflateStream(ms,CompressionMode.Decompress)){
                        uint a=1,c=0;var row=new byte[1+(bits*w+7)/8];
                        for(int j=b[28]==0?7:0;j<=(b[28]==0?7:6);j++){
                            int dx=Adam[j,2],dy=Adam[j,3];
                            int nx=(w-Adam[j,0]+dx-1)/dx,ny=(h-Adam[j,1]+dy-1)/dy;
                            if(nx<=0||ny<=0)continue;
                            int count=1+(bits*nx+7)/8;
                            for(int y=0;y<ny;y++){
                                for(int i=0;i<count;){
                                    int n=input.Read(row,i,count-i);
                                    if(n<=0)return false;
                                    i+=n;
                                }
                                if(row[0]>4)return false;
                                for(int i=0;i<count;){
                                    int stop=Math.Min(count,i+5552);
                                    for(;i<stop;i++){a+=row[i];c+=a;}
                                    a%=65521;c%=65521;
                                }
                            }
                        }
                        return input.ReadByte()==-1&&((c<<16)|a)==Be(z,len-4);
                    }
                }
            }catch(InvalidDataException){return false;}
             catch(IOException){return false;}
        }
    }
}
