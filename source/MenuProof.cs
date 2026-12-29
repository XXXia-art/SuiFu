using System;
using System.Drawing;
using System.Linq;

namespace SuiFu {
    internal static class MenuProof {
        internal struct Caption {
            public readonly string Text;
            public readonly Rectangle Box;
            internal Caption(string text,Rectangle box){
                Text=VisualCards.Label(text).ToLowerInvariant();
                Box=box;
            }
            public bool Copy {get{return Text=="复制"||Text=="複製"||Text=="copy";}}
            public bool Save {
                get{
                    // Dots are often segmented as smart punctuation. Permit
                    // it only AFTER a complete, exact "Save as" caption.
                    string name=Text.TrimEnd('.','“','”','·','…');
                    return name.Length+3>=Text.Length&&(name=="另存为"||name=="另存為"||name=="saveas");
                }
            }
        }
        static bool Same(Caption[] a,Caption[] b,Func<Caption,bool> predicate,double dpi,out Rectangle box){
            box=Rectangle.Empty;
            var one=a.Where(predicate).ToArray();var two=b.Where(predicate).ToArray();
            if(one.Length!=1||two.Length!=1)return false;
            var x=one[0].Box;var y=two[0].Box;
            box=Rectangle.Intersect(x,y);
            return Math.Abs(x.Left-y.Left)<=6*dpi&&Math.Abs(x.Top-y.Top)<=8*dpi&&
                box.Width>=Math.Min(x.Width,y.Width)*.72&&box.Height>=Math.Min(x.Height,y.Height)*.45;
        }
        internal static bool ConfirmCopy(Caption[] first,Caption[] second,bool photo,Size region,double dpi,
                                         out Rectangle copy){
            copy=Rectangle.Empty;
            if(first.Length<5||second.Length<5||dpi<.7||dpi>4)return false;
            var names=first.Concat(second).Select(l=>l.Text).Distinct().ToArray();
            bool file=names.Any(s=>s=="在文件夹中显示"||s=="在資料夾中顯示"||s=="showinfolder");
            bool image=names.Any(s=>s=="用窗口打开"||s=="用視窗開啟"||s=="openinnewwindow");
            if(image==file||image!=photo)return false;
            return Same(first,second,l=>l.Copy,dpi,out copy)&&copy.Width>=10*dpi&&
                copy.Height>=5*dpi&&copy.Height<=28*dpi&&copy.Top<region.Height/4&&
                new Rectangle(Point.Empty,region).Contains(copy);
        }
        internal static bool Confirm(Caption[] first,Caption[] second,bool photo,Size region,double dpi,
                                     out Rectangle copy,out Rectangle save){
            save=Rectangle.Empty;
            if(!ConfirmCopy(first,second,photo,region,dpi,out copy)||!Same(first,second,l=>l.Save,dpi,out save))return false;
            return save.Width>=16*dpi&&save.Height>=5*dpi&&save.Height<=28*dpi&&Math.Abs(copy.Left-save.Left)<=12*dpi&&
                copy.Bottom+40*dpi<save.Top&&save.Bottom<region.Height-6*dpi&&
                new Rectangle(Point.Empty,region).Contains(Rectangle.Union(copy,save));
        }
    }
}
