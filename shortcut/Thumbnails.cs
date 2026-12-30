using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SuiFu {
    internal sealed partial class PocketBatch {
        // Requested by the dispatcher for visible slips only. Nothing here is
        // necessary for publication, and no path is put in a global image cache.
        static readonly SemaphoreSlim readers=new SemaphoreSlim(2);
        Task<BitmapSource>[] previews;
        internal BitmapSource Thumbnail(int index){
            var task=previews?[index];
            return task!=null&&task.Status==TaskStatus.RanToCompletion?task.Result:null;
        }
        internal Task<BitmapSource> RequestThumbnail(int index){
            var kind=Kind(index);
            if(NeedsReference||kind!="chat"&&kind!="image"&&kind!="pdf"&&Card(index).IsEmpty)return null;
            if(previews==null)previews=new Task<BitmapSource>[Count];
            if(previews[index]!=null)return previews[index];
            return previews[index]=Task.Run(async ()=>{
                await readers.WaitAsync().ConfigureAwait(false);
                try{
                    if(kind=="chat"||kind=="image"||kind=="pdf"){
                        using(var stream=OpenPreview(index)){
                            if(stream==null)return null;
                            try{
                                var bitmap=kind=="pdf"?PagePreview.First(stream):SmallImage.Decode(stream,index==0);
                                if(bitmap!=null||index==0)return bitmap;
                            }catch(Exception)when(index>0&&!Card(index).IsEmpty){
                                // If this machine cannot decode the format, the
                                // same selected message is still available.
                            }
                        }
                    }
                    // For archives, drawings and office documents use the
                    // actual WeChat card without opening the attachment.
                    using(var chat=OpenPreview(0)){
                        var box=Card(index);
                        if(chat==null||box.Width<18||box.Height<18)return null;
                        return SmallImage.Decode(chat,false,new Int32Rect(box.X,box.Y,box.Width,box.Height));
                    }
                }catch(Exception){
                    // An unsupported codec, locked PDF or unavailable file is
                    // just a type icon. Never ask the shell to open this file.
                    return null;
                }finally{readers.Release();}
            });
        }
    }

    internal static class SmallImage {
        // A compact, detached bitmap serves both the slip and the hover view.
        // Limit only the preview work, never the copied file.
        internal const int Edge=480;
        internal static BitmapSource Decode(Stream input,bool chat,Int32Rect crop=default(Int32Rect)){
            var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation|
                BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
            var frame=decoder.Frames[0];
            int w=frame.PixelWidth,h=frame.PixelHeight;
            if(w<1||h<1||w>65535||h>65535||(long)w*h>120000000)return null;
            if(!crop.IsEmpty){
                if(crop.X<0||crop.Y<0||crop.X>w-crop.Width||crop.Y>h-crop.Height)return null;
                w=crop.Width;h=crop.Height;
            }
            // Only the start of a long conversation is legible at this size.
            int visible=chat?Math.Min(h,w*2):h;
            var rotation=Rotation.Rotate0;
            if(!chat&&decoder is JpegBitmapDecoder){
                try{
                    var metadata=frame.Metadata as BitmapMetadata;
                    int order=Convert.ToInt32(metadata?.GetQuery("/app1/ifd/{ushort=274}"));
                    if(order==3)rotation=Rotation.Rotate180;
                    if(order==6)rotation=Rotation.Rotate90;
                    if(order==8)rotation=Rotation.Rotate270;
                }catch(NotSupportedException){}
            }
            input.Position=0;
            var image=new BitmapImage();
            image.BeginInit();
            image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            image.CacheOption=BitmapCacheOption.OnLoad;
            image.StreamSource=input;
            if(!crop.IsEmpty)image.SourceRect=crop;
            else if(visible!=h)image.SourceRect=new Int32Rect(0,0,w,visible);
            if(chat||w>=visible)image.DecodePixelWidth=Math.Min(Edge,w);
            else image.DecodePixelHeight=Math.Min(Edge,visible);
            image.Rotation=rotation;
            image.EndInit();
            if(image.PixelWidth>Edge||image.PixelHeight>2*Edge+1)return null;
            // Copy just these downsampled pixels. No decoder or file stream
            // survives, and the result can be drawn on the WPF thread.
            var detached=new WriteableBitmap(image);
            detached.Freeze();
            return detached;
        }
    }

    // Use the built-in Windows PDF renderer with the already verified read
    // handle. The optional WinRT projection is resolved only for PDF slips,
    // so a missing renderer does not affect other files or the hotkey.
    internal static class PagePreview {
        static Type Project(string name){
            return Type.GetType(name+", Windows, ContentType=WindowsRuntime",true);
        }
        static readonly Assembly runtime=Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
        static readonly Type doc=Project("Windows.Data.Pdf.PdfDocument");
        static readonly Type page=Project("Windows.Data.Pdf.PdfPage");
        static readonly Type options=Project("Windows.Data.Pdf.PdfPageRenderOptions");
        static readonly MethodInfo wrap=runtime.GetType("System.IO.WindowsRuntimeStreamExtensions",true)
            .GetMethod("AsRandomAccessStream",new[]{typeof(Stream)});
        static readonly MethodInfo[] tasks=runtime.GetType("System.WindowsRuntimeSystemExtensions",true)
            .GetMethods().Where(m=>m.Name=="AsTask"&&m.GetParameters().Length==2&&
                m.GetParameters()[1].ParameterType==typeof(CancellationToken)).ToArray();
        static readonly MethodInfo load=doc.GetMethods().Single(m=>m.Name=="LoadFromStreamAsync"&&m.GetParameters().Length==1);
        static readonly MethodInfo render=page.GetMethods().Single(m=>m.Name=="RenderToStreamAsync"&&m.GetParameters().Length==2);
        static readonly MethodInfo loading=tasks.Single(m=>m.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1").MakeGenericMethod(doc);
        static readonly MethodInfo drawing=tasks.Single(m=>m.GetParameters()[0].ParameterType.Name=="IAsyncAction");

        internal static BitmapSource First(Stream input){
            using(var limit=new CancellationTokenSource(3500))
            using(var source=(IDisposable)wrap.Invoke(null,new object[]{input})){
                var open=(Task)loading.Invoke(null,new[]{load.Invoke(null,new[]{source}),(object)limit.Token});
                open.GetAwaiter().GetResult();
                var document=open.GetType().GetProperty("Result").GetValue(open,null);
                if((uint)doc.GetProperty("PageCount").GetValue(document,null)==0)return null;
                using(var first=(IDisposable)doc.GetMethod("GetPage").Invoke(document,new object[]{0u}))
                using(var bytes=new MemoryStream())
                using(var output=(IDisposable)wrap.Invoke(null,new object[]{bytes})){
                    var size=page.GetProperty("Size").GetValue(first,null);
                    double w=Convert.ToDouble(size.GetType().GetProperty("Width").GetValue(size,null));
                    double h=Convert.ToDouble(size.GetType().GetProperty("Height").GetValue(size,null));
                    if(!(w>0&&h>0&&w<1000000&&h<1000000))return null;
                    var opt=Activator.CreateInstance(options);
                    double factor=SmallImage.Edge/Math.Max(w,h);
                    options.GetProperty("DestinationWidth").SetValue(opt,(uint)Math.Max(1,Math.Round(factor*w)),null);
                    options.GetProperty("DestinationHeight").SetValue(opt,(uint)Math.Max(1,Math.Round(factor*h)),null);
                    var request=render.Invoke(first,new[]{output,opt});
                    ((Task)drawing.Invoke(null,new[]{request,(object)limit.Token})).GetAwaiter().GetResult();
                    bytes.Position=0;
                    return SmallImage.Decode(bytes,false);
                }
            }
        }
    }
}
