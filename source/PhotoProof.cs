using System;
using System.Drawing;
using System.Linq;

namespace SuiFu {
    // Use the encoded size, never the file name, to compare the picture
    // returned by WeChat with the photo card the user actually selected.
    internal static class PhotoProof {
        static int Short(byte[] b,int p){return (b[p]<<8)|b[p+1];}
        static int Le(byte[] b,int p){return b[p]|b[p+1]<<8|b[p+2]<<16;}
        static int Be(byte[] b,int p){return Short(b,p)<<16|Short(b,p+2);}
        static Size Jpeg(byte[] b){
            int p=2;
            while(p<b.Length&&b[p]==255){
                while(p<b.Length&&b[p]==255)p++;
                if(p>=b.Length)return Size.Empty;
                int tag=b[p++];
                if(tag==0xda||tag==0xd9||p>b.Length-2)return Size.Empty;
                if(tag==1||tag>=0xd0&&tag<=0xd8)continue;
                int n=Short(b,p);
                if(n<2||n>b.Length-p)return Size.Empty;
                if(n>=8&&tag>=0xc0&&tag<=0xcf&&tag!=0xc4&&tag!=0xc8&&tag!=0xcc)
                    return new Size(Short(b,p+5),Short(b,p+3));
                p+=n;
            }
            return Size.Empty;
        }
        internal static Size Dimensions(Asset asset){
            if(asset==null||asset.Bytes==null)return Size.Empty;
            var b=asset.Bytes;
            if(b.Length<10)return Size.Empty;
            switch(Formats.Extension(asset.Name)){
                case "png":
                    if(b.Length>=24)return new Size(Be(b,16),Be(b,20));
                    break;
                case "jpg":case "jpeg":return Jpeg(b);
                case "gif":return new Size(b[6]|b[7]<<8,b[8]|b[9]<<8);
                case "bmp":
                    if(b.Length<26)break;
                    if(BitConverter.ToInt32(b,14)==12)return new Size(BitConverter.ToUInt16(b,18),BitConverter.ToUInt16(b,20));
                    int height=BitConverter.ToInt32(b,22);
                    if(height!=int.MinValue)return new Size(BitConverter.ToInt32(b,18),Math.Abs(height));
                    break;
                case "webp":
                    if(b.Length<25||b[12]!='V'||b[13]!='P'||b[14]!='8')break;
                    if(b[15]=='L'&&b[20]==47)return new Size(1+(Le(b,21)&16383),1+((Le(b,22)>>6)&16383));
                    if(b.Length<30)break;
                    if(b[15]=='X')return new Size(1+Le(b,24),1+Le(b,27));
                    if(b[15]==' '&&Le(b,23)==0x2a019d)return new Size(Le(b,26)&16383,BitConverter.ToUInt16(b,28)&16383);
                    break;
            }
            return Size.Empty;
        }
        internal static bool Usable(Asset file,Rectangle card){
            if(file==null||!Asset.IsImage(file.Name)||file.Name.StartsWith("剪贴板副本-",StringComparison.Ordinal))return false;
            var size=Dimensions(file);
            if(size.Width<=0||size.Height<=0)return false;
            // Some UIA implementations expose a full-width row with margins.
            // Only classify as visibly too small when both axes fall short.
            return size.Width>=card.Width||size.Height>=card.Height;
        }
        internal static bool SameShape(Size a,Size b){
            if(a.Width<=0||a.Height<=0||b.Width<=0||b.Height<=0)return false;
            double x=(double)a.Width*b.Height,y=(double)b.Width*a.Height;
            return Math.Abs(x-y)<=.03*Math.Max(x,y);
        }
        internal static bool SamePreview(byte[] a,byte[] b){
            if(a==null||b==null||a.Length!=48*48*3||b.Length!=a.Length)return false;
            // Average small neighborhoods so one-pixel edges do not dominate
            // when the preview was downsampled with a different filter.
            int total=0,outliers=0;
            for(int y=0;y<48;y+=4)for(int x=0;x<48;x+=4){
                int delta=0;
                for(int ch=0;ch<3;ch++){
                    int sum=0;
                    for(int j=0;j<4;j++)for(int k=0;k<4;k++){
                        int i=((y+j)*48+x+k)*3+ch;
                        sum+=a[i]-b[i];
                    }
                    delta+=Math.Abs(sum);
                }
                total+=delta;
                if(delta>16*3*45)outliers++;
            }
            return total<=a.Length*10&&outliers<=3;
        }
        internal static Asset Choose(Asset copy,Asset save,Rectangle card,out string issue){
            issue=null;
            bool first=Usable(copy,card),second=Usable(save,card);
            if(!first&&!second){issue="图片可能是缩略图，请在微信查看原图";return null;}
            if(copy==null||save==null)return first?copy:save;
            if(copy.Bytes.SequenceEqual(save.Bytes))return first?copy:save;
            var a=Dimensions(copy);var b=Dimensions(save);
            if(!SameShape(a,b)||a==b||!SamePreview(Win.PhotoSamples(copy.Bytes,a),Win.PhotoSamples(save.Bytes,b))){
                issue="两份图片不一致，请核对原图";return null;
            }
            // The thumbnail and original can have rounding differences.
            if(second&&b.Width>a.Width&&b.Height>a.Height)return save;
            if(first&&a.Width>b.Width&&a.Height>b.Height)return copy;
            issue="图片分辨率无法核对";return null;
        }
    }
}
