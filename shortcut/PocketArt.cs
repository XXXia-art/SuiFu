using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SuiFu {
    internal enum PocketState { Idle,Loaded,Sealed,Settings,Warning }

    // All embroidery and microgeometry is baked in Blender. Only the
    // pocket width, paper positions and independent layers animate here.
    // No persistent render tick, file I/O or real-time 3D renderer.
    internal sealed class PocketArt:FrameworkElement {
        internal const double R=560,B=232,SettingsRise=82;
        const double Full=532,Pitch=(532-48+Math.PI*16.4+62.4)/72.0;
        const double Side=56;
        static readonly Dictionary<string,BitmapSource> sprites=new Dictionary<string,BitmapSource>();
        static readonly Brush paper=Gradient(0xfffffefc,0xfff2ede6);
        static readonly Brush stationery=Gradient(0xffffffff,0xfff3f4f8);
        static readonly Brush crease=Gradient(0x00041634,0x3207132e);
        static readonly Pen rim=new Pen(Solid(0xdbffffff),1.2);
        static readonly Pen photoEdge=new Pen(Solid(0x24071838),.65);
        static readonly Brush pdfRed=Solid(0xffd63227),fileBlue=Solid(0xff285cb7);
        static readonly Typeface badgeFace=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        static readonly Brush[] shadows=Mist();
        static Brush Solid(uint argb){
            var b=new SolidColorBrush(Color.FromArgb((byte)(argb>>24),(byte)(argb>>16),(byte)(argb>>8),(byte)argb));
            b.Freeze();return b;
        }
        static Brush Gradient(uint a,uint b){
            var g=new LinearGradientBrush(((SolidColorBrush)Solid(a)).Color,((SolidColorBrush)Solid(b)).Color,90);
            g.Freeze();return g;
        }
        static Brush[] Mist(){
            var a=new Brush[120];for(int i=0;i<a.Length;i++)a[i]=Solid(((uint)i<<24)|0x13131f);
            return a;
        }
        internal static BitmapSource Sprite(string key){
            BitmapSource bitmap;
            if(!sprites.TryGetValue(key,out bitmap)){
                using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Pouch."+key)){
                    if(s==null)throw new InvalidOperationException("缺少文件袋资源 "+key);
                    bitmap=BitmapFrame.Create(s,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
                }
                bitmap.Freeze();sprites.Add(key,bitmap);
            }
            return bitmap;
        }
        internal static bool Motion{get{return SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;}}
        internal PocketState State{get;private set;}
        internal double BodyWidth{get;private set;}=178;
        internal double BodyHeight{get;private set;}=69;
        internal double Above {get{return State==PocketState.Settings?SettingsRise:State==PocketState.Warning?73:State==PocketState.Loaded?43:0;}}
        internal static double Rise(int index){return index==0?43:31;}
        internal double X{get{return R-BodyWidth;}}
        internal double Y{get{return B-BodyHeight;}}
        readonly Stopwatch clock=new Stopwatch();
        readonly Spring sheet;
        internal event Action SheetChanged;
        internal double SheetLevel{get{return sheet.Value;}}
        internal double SheetTop{get{return B-h+29-(SettingsRise+29)*sheet.Value*sheet.Value;}}
        internal double SheetLeft{get{return R-w+17;}}
        internal double Lip{get{return B-h+29;}}
        internal double Expansion{get{return Ease(sheet.Value);}}
        PocketBatch batch,oldBatch;
        PocketState prior;
        int[] slots=new int[0],previous=new int[0];
        double startWidth,startHeight,startExpansion,w=178,h=69,progress=1;
        bool moving;
        public PocketArt(){
            sheet=new Spring(.24,MoveSheet);
            Width=R+30;Height=B+32;
            IsHitTestVisible=false;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            Unloaded+=(s,e)=>Stop();
        }
        void StopClock(){
            if(moving)CompositionTarget.Rendering-=Tick;
            moving=false;clock.Stop();progress=1;
            oldBatch=null;w=BodyWidth;h=BodyHeight;
        }
        public void Stop(){StopClock();sheet.Snap();}
        void MoveSheet(double level){
            // Widen first, then reveal the paper through the opening. The
            // same path in reverse keeps the text behind the leather lip.
            if(State==PocketState.Settings||State==PocketState.Idle){
                // The settings shortcut is also available on a full bag.
                // Interpolate the remaining distance from its actual size.
                double expanded=Ease(level);
                bool opening=State==PocketState.Settings;
                double distance=opening?1-startExpansion:startExpansion;
                double rest=distance<1e-9?0:(opening?1-expanded:expanded)/distance;
                w=Math.Max(164,Math.Min(Full,BodyWidth+(startWidth-BodyWidth)*rest));
                h=Math.Max(69,Math.Min(84,BodyHeight+(startHeight-BodyHeight)*rest));
            }
            SheetChanged?.Invoke();
            InvalidateVisual();
        }
        public void Show(PocketState target,PocketBatch current,int page,bool animate){
            startWidth=w;startHeight=h;StopClock();
            prior=State;oldBatch=batch;previous=slots;
            State=target;batch=target==PocketState.Loaded?current:null;
            slots=batch==null?new int[0]:batch.Visible(page);
            bool small=target==PocketState.Idle||target==PocketState.Sealed;
            BodyWidth=small?178:batch!=null?PocketBatch.Width(slots.Length):344;
            BodyHeight=small?69:84;
            if(target==PocketState.Settings||target==PocketState.Idle&&prior==PocketState.Settings){
                startExpansion=Expansion;
                oldBatch=null;
                sheet.To(target==PocketState.Settings?1:0,animate);
                MoveSheet(sheet.Value);
                return;
            }
            if(sheet.Value!=0||prior==PocketState.Settings)sheet.To(0,false);
            if(animate&&Motion&&(prior!=target||batch!=null)){
                moving=true;progress=0;w=startWidth;h=startHeight;
                clock.Restart();CompositionTarget.Rendering+=Tick;
            }else StopClock();
            InvalidateVisual();
        }
        static double Clamp(double t){return t<=0?0:t>=1?1:t;}
        static double Ease(double t){t=Clamp(t);return 1-(1-t)*(1-t)*(1-t);}
        void Tick(object sender,EventArgs e){
            progress=Clamp(clock.Elapsed.TotalMilliseconds/(State==PocketState.Loaded?460:330));
            double grow=Ease(State==PocketState.Sealed?(progress-.35)/.65:progress*1.6);
            w=startWidth+(BodyWidth-startWidth)*grow;h=startHeight+(BodyHeight-startHeight)*grow;
            if(progress>=1)StopClock();
            InvalidateVisual();
        }
        // A layered penumbra avoids applying a live blur to the whole
        // transparent window. No visible or mouse-active rectangular panel.
        static void Shade(DrawingContext dc,Rect rc,double r,double blur,double y,double opacity){
            const int steps=12;
            for(int i=steps-1;i>=0;i--){
                double k=i/(double)steps,d=blur*(k-.35);
                var box=rc;box.Offset(0,y);box.Inflate(d,d);
                int alpha=(int)Math.Round(opacity*255*(1-k*k)*1.65/steps);
                if(alpha>0&&!box.IsEmpty)dc.DrawRoundedRectangle(shadows[Math.Min(shadows.Length-1,alpha)],null,box,Math.Max(.01,r+d),Math.Max(.01,r+d));
            }
        }
        static void Layer(DrawingContext dc,string key,double x,double y,double width,double height){
            // Remove whole stitches, keeping the ends round and the pitch
            // constant. Only sub-stitch rounding is spread across the width.
            var sprite=Sprite(key);
            double count=Math.Round((Full-width*84/height)/Pitch);
            double scale=width/(Full-Pitch*count);
            double sw=Full*scale,cap=Side*scale;
            if(count<1){dc.DrawImage(sprite,new Rect(x,y,width,height));return;}
            dc.PushClip(new RectangleGeometry(new Rect(x,y,cap+1,height)));
            dc.DrawImage(sprite,new Rect(x,y,sw,height));dc.Pop();
            dc.PushClip(new RectangleGeometry(new Rect(x+cap,y,width-cap,height)));
            dc.DrawImage(sprite,new Rect(x+width-sw,y,sw,height));dc.Pop();
        }
        static void Badge(DrawingContext dc,string text,double x,double y,Brush colour){
            var label=new FormattedText(text,System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,badgeFace,8.5,Brushes.White,1);
            var rect=new Rect(x,y,Math.Ceiling(label.Width)+8,13);
            dc.DrawRoundedRectangle(colour,null,rect,3.25,3.25);
            dc.DrawText(label,new Point(rect.Left+(rect.Width-label.Width)/2,rect.Top+(rect.Height-label.Height)/2-.4));
        }
        static void Slip(DrawingContext dc,PocketBatch pack,int index,Rect page){
            string kind=pack.Kind(index);
            var preview=pack.Thumbnail(index);
            if(preview==null&&kind!="image"){
                PocketShadow.Paper(dc,page,kind);dc.DrawImage(Sprite(kind),page);
                return;
            }
            // A pale, recessed photo edge. Its visible area ends at the
            // leather lip, well before the bottom of the physical slip.
            PocketShadow.Paper(dc,page,"image");
            dc.DrawRoundedRectangle(paper,rim,page,9,9);
            var inner=new Rect(page.Left+2,page.Top+2,page.Width-4,page.Height-4);
            double visible=Rise(index)+27;
            if(preview==null){
                Badge(dc,Formats.Extension(pack.Name(index)).ToUpperInvariant(),inner.Left+7,inner.Top+12,fileBlue);
                return;
            }
            bool photo=kind=="image",chat=kind=="chat",pdf=kind=="pdf";
            var clip=new RectangleGeometry(inner,7.3,7.3);
            dc.PushClip(clip);
            double ratio=inner.Width/preview.PixelWidth;
            // Preserve the width of landscape artwork, including dimension
            // lines near the edge. Portrait photos focus on the centre.
            if(photo&&preview.PixelHeight>preview.PixelWidth)
                ratio=Math.Min(ratio,visible*1.45/preview.PixelHeight);
            double width=preview.PixelWidth*ratio,height=preview.PixelHeight*ratio;
            double y=photo?(visible-height)*.5:Math.Max(0,((chat||pdf?visible:visible-16)-height)*.5);
            dc.DrawImage(preview,new Rect(inner.X+(inner.Width-width)*.5,inner.Y+y,width,height));
            if(!chat&&!photo){
                var ext=Formats.Extension(pack.Name(index)).ToUpperInvariant();
                Badge(dc,ext,inner.X+4,inner.Y+visible-17,pdf?pdfRed:fileBlue);
            }
            dc.Pop();
            dc.DrawGeometry(null,photoEdge,clip);
        }
        void Slips(DrawingContext dc,PocketBatch pack,int[] ids,double t,bool sinking){
            if(pack==null)return;
            int n=ids.Length;
            for(int i=0;i<n;i++){
                // A page turn keeps the long chat above the lip, even on the
                // shorter final page. Only the newly visible attachments rise.
                bool pinned=!sinking&&i==0&&pack==oldBatch&&prior==PocketState.Loaded;
                double level=pinned?1:sinking?1-Ease(t*1.74-i*.04):Ease((t-.15-i*.065)*1.79);
                if(level<=0)continue;
                double rise=Rise(ids[i]);
                double x=R-PocketBatch.Width(n)+PocketBatch.Left(n,i);
                if(pinned){
                    double old=PocketBatch.Left(previous.Length,0);
                    x=R-w+old+(PocketBatch.Left(n,0)-old)*Ease(t*1.6);
                }
                double y=B-h-rise+(rise+33)*(1-level);
                if(!sinking&&level<1)y-=Math.Sin(Math.PI*level)*2.3;
                var page=new Rect(x,y,76,96);
                Slip(dc,pack,ids[i],page);
            }
        }
        void Lining(DrawingContext dc){
            double left=R-w,top=B-h;
            Layer(dc,"back",left,top,w,h);
            dc.PushClip(new RectangleGeometry(new Rect(left+6,0,w-12,top+h*.63)));
            if(sheet.Value>0){
                var rc=new Rect(SheetLeft,SheetTop,w-34,SettingsRise+49);
                var background=SystemParameters.HighContrast?SystemColors.WindowBrush:stationery;
                Shade(dc,rc,17,14,4,.17);Shade(dc,rc,17,3,1,.18);
                dc.DrawRoundedRectangle(background,rim,rc,17,17);
            }else if(State==PocketState.Warning){
                double t=Ease(progress*1.28);
                var rc=new Rect(R-327,top-Above+(1-t)*(Above+28),310,Above+49);
                Shade(dc,rc,14,16,5,.24);Shade(dc,rc,14,4,1,.25);
                dc.DrawRoundedRectangle(paper,rim,rc,14,14);
            }else{
                int gaps=State==PocketState.Loaded?slots.Length-1:2;
                for(int i=0;i<gaps;i++){
                    double factor=h/84;
                    double x=State==PocketState.Loaded?
                        left+PocketBatch.Left(slots.Length,i)+38+PocketBatch.Step(slots.Length)*.5:
                        left+w*(i+1)/3;
                    var divider=new Rect(x-6*factor,top+14*factor,12*factor,26*factor);
                    Shade(dc,divider,5,5,2,.53);
                    dc.DrawImage(Sprite("divider"),divider);
                }
                if(prior==PocketState.Loaded&&State==PocketState.Sealed&&progress<.7)
                    Slips(dc,oldBatch,previous,progress,true);
                if(batch!=null)Slips(dc,batch,slots,progress,false);
            }
            dc.DrawRectangle(crease,null,new Rect(left+6,top+h*.19,w-12,h*.21));
            dc.Pop();
            Layer(dc,"front",left,top,w,h);
        }
        protected override void OnRender(DrawingContext dc){
            var box=new Rect(R-w,B-h,w,h);
            PocketShadow.Body(dc,box);
            double lid=State==PocketState.Sealed?Ease((progress-.63)/.37):
                prior==PocketState.Sealed?1-Ease(progress*2):0;
            if(progress>=1)lid=State==PocketState.Sealed?1:0;
            if(lid<1)Lining(dc);
            if(lid>0){
                dc.PushOpacity(lid);
                dc.DrawImage(Sprite("closed"),box);
                dc.Pop();
            }
        }
    }
}
