using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace SuiFu {
    // Numbering lives entirely in the added strip: no branding, no contact
    // name, no filename labels over client material, no resampling.
    static class FolioMargin {
        const int Paper=0xf5f1e8,Ink=0x1c2437,Blue=0x2563eb;
        static byte[] Load(){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Numerals")){
                if(stream==null||stream.Length!=8640)throw new InvalidDataException();
                using(var reader=new BinaryReader(stream))return reader.ReadBytes(8640);
            }
        }
        static readonly Lazy<byte[]> Coverage=new Lazy<byte[]>(Load);
        static int Over(int background,int foreground,int alpha){
            int r=(((background>>16)&255)*(255-alpha)+((foreground>>16)&255)*alpha+127)/255;
            int g=(((background>>8)&255)*(255-alpha)+((foreground>>8)&255)*alpha+127)/255;
            int b=((background&255)*(255-alpha)+(foreground&255)*alpha+127)/255;
            return unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;
        }
        public static int[] Add(int[] source,int width,int height,IList<Delivery.Folio> pins,out int stride){
            const int pad=68;
            stride=width+pad;
            if(width<1||height<36||pins.Count==0||source.Length!=(long)width*height||
               (long)stride*height>40000000)return null;
            int last=-100;
            foreach(var pin in pins){
                if(pin.Number<2||pin.Number>31||pin.Middle<16||pin.Middle>height-16||pin.Middle-last<34)return null;
                last=pin.Middle;
            }
            var cover=Coverage.Value;
            int[] target=new int[checked(stride*height)];
            for(int y=0;y<height;y++){
                int dest=y*stride;
                Array.Copy(source,y*width,target,dest,width);
                for(int x=width;x<stride;x++)target[dest+x]=Over(Paper,Ink,x==width?28:0);
            }
            foreach(var pin in pins){
                int mid=pin.Middle;
                for(int x=0;x<17;x++)target[mid*stride+width+x]=Over(Paper,Blue,225);
                for(int dx=-3;dx<=3;dx++)for(int dy=-3;dy<=3;dy++){
                    int distance=dx*dx+dy*dy;
                    if(distance<=8)target[(mid+dy)*stride+width+16+dx]=Over(Paper,Blue,distance<=5?255:105);
                }
                int top=Math.Max(0,Math.Min(mid-18,height-36));
                for(int i=0;i<2;i++){
                    int digit=i==0?pin.Number/10:pin.Number%10;
                    int start=width+20+16*i;
                    for(int y=0;y<36;y++)for(int x=0;x<24;x++){
                        int alpha=cover[y*240+digit*24+x];
                        if(alpha>0){
                            int index=(top+y)*stride+start+x;
                            target[index]=Over(target[index],Ink,alpha);
                        }
                    }
                }
            }
            return target;
        }
    }
}
