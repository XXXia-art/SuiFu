using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace SuiFu {
    // A live input surface. WeChat paints its own scrolling content. There is
    // no copied background bitmap, pointer animation or full-pane repaint.
    sealed class LineOverlay:Form {
        readonly GuideBand first=new GuideBand(false),moving=new GuideBand(true);
        readonly MotionProbe motion=new MotionProbe();
        readonly Rectangle area;
        Bitmap scratch;
        Frame firstBank,secondBank;
        int cursorY=-1;
        int? anchor;
        bool down,uncertain,coasting,closing;
        string hint;
        // An input client may activate the transparent surface OR either
        // guide before button-down. Use the caller's foreground snapshot
        // and never create a handle just to check ownership.
        public bool ReceivingInput(IntPtr foreground){
            return down||Visible&&foreground!=IntPtr.Zero&&(
                IsHandleCreated&&foreground==Handle||
                first.IsHandleCreated&&foreground==first.Handle||
                moving.IsHandleCreated&&foreground==moving.Handle);
        }
        public event Action<int> Confirm;
        public event Action Cancel;
        public event Action<int> ScrollChat;
        public LineOverlay(Rectangle pane){
            area=pane;FormBorderStyle=FormBorderStyle.None;TopMost=true;
            Text=AccessibleName="随附 · 选择聊天范围";
            AccessibleDescription="在两条消息之间单击，滚动后再次单击。右键取消。";
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            Bounds=pane;Cursor=Cursors.Cross;
            // Alpha 1 accepts local mouse input. No global mouse hook. The
            // entire surface is removed before sampling native chat pixels.
            BackColor=Color.FromArgb(127,127,127);Opacity=1.0/255;
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{
            // Use an independent, named surface for accessibility hit testing.
            // NOACTIVATE keeps it out of the taskbar without a hidden owner.
            const int NoActivate=0x08000000,AppWindow=0x00040000;
            var c=base.CreateParams;c.ExStyle=(c.ExStyle|NoActivate)&~AppWindow;return c;
        }}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            if(m.Msg==0x20a){
                int delta=unchecked((short)(m.WParam.ToInt64()>>16));
                if(!down&&delta!=0&&ScrollChat!=null)ScrollChat(delta);
                m.Result=IntPtr.Zero;return;
            }
            base.WndProc(ref m);
        }
        int Edge(int y){return y<=2?0:y>=Height-3?Height:Math.Min(Height,Math.Max(0,y));}
        protected override void OnMouseMove(MouseEventArgs e){
            if(down||closing)return;
            int y=Edge(e.Y);
            if(y==cursorY)return;
            cursorY=y;
            DrawGuides();
        }
        protected override void OnMouseLeave(EventArgs e){
            if(!down&&!closing&&Visible){cursorY=-1;DrawGuides();}
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Right){Cancel?.Invoke();return;}
            if(e.Button==MouseButtons.Left&&!down){
                cursorY=Edge(e.Y);down=true;Capture=true;coasting=false;DrawGuides();
            }
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(!down||e.Button!=MouseButtons.Left)return;
            int at=cursorY;
            down=false;Capture=false;
            if(e.Y>=-3&&e.Y<=Height+3&&Math.Abs(e.Y-at)<Math.Max(32,Height/7))
                Confirm?.Invoke(at);
            else{cursorY=-1;DrawGuides();}
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            if(!Capture&&down){down=false;DrawGuides();}
        }
        public void Hint(string value){
            if(value==hint)return;
            hint=value;DrawGuides();
        }
        public void Guides(ChatLines lines,bool bad){
            int? next=lines==null?(int?)null:lines.StartInView;
            if(anchor==next&&bad==uncertain)return;
            anchor=next;uncertain=bad;DrawGuides();
        }
        public void Coasting(bool active){
            if(coasting==active)return;
            coasting=active;DrawGuides();
        }
        // Reuse one native bitmap and a pair of pixel arrays for the entire
        // gesture. Stitch stores only the newly revealed strips on the heap.
        Frame Grab(Frame keep,bool probe){
            if(scratch==null)scratch=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb);
            bool useSecond=keep!=null&&ReferenceEquals(keep,firstBank);
            var free=useSecond?secondBank:firstBank;
            var pixels=free==null?new int[checked(area.Width*area.Height)]:free.Pixels;
            using(var g=Graphics.FromImage(scratch))
                g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
            var bits=scratch.LockBits(new Rectangle(Point.Empty,area.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try{
                if(bits.Stride==area.Width*4)Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);
                else for(int y=0;y<area.Height;y++)
                    Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),pixels,y*area.Width,area.Width);
            }finally{scratch.UnlockBits(bits);}
            if(free==null){
                free=new Frame(area.Width,area.Height,pixels);
                if(useSecond)secondBank=free;else firstBank=free;
            }else if(!probe)free.RefreshSamples();
            return free;
        }
        public bool Changed(Frame keep){
            int pad=(int)Math.Ceiling((hint==null?8:37)*Win.ScaleAt(area));
            return motion.Wake(keep,Grab(keep,true).Pixels,cursorY,anchor??-1,pad);
        }
        public Frame ReadClean(Frame keep){
            if(Visible)throw new InvalidOperationException("请重新选段");
            return Grab(keep,false);
        }
        public void Present(ChatLines lines,bool bad){
            anchor=lines==null?(int?)null:lines.StartInView;
            uncertain=bad;
            if(!down){
                var p=Cursor.Position;
                cursorY=area.Contains(p)?Edge(p.Y-area.Top):-1;
            }
            if(!Visible)Show();
            DrawGuides();
        }
        void DrawGuides(){
            if(closing||!Visible||coasting){first.Hide();moving.Hide();return;}
            bool start=anchor.HasValue&&anchor.Value>=0&&anchor.Value<=Height;
            if(start)first.Place(area,anchor.Value,null,false);
            else first.Hide();
            if(cursorY>=0&&(!start||Math.Abs(cursorY-anchor.Value)>1||hint!=null))
                moving.Place(area,cursorY,hint,uncertain);
            else moving.Hide();
        }
        protected override void OnVisibleChanged(EventArgs e){
            if(!Visible&&first!=null){first.Hide();moving.Hide();}
            base.OnVisibleChanged(e);
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!closing){closing=true;first.Dispose();moving.Dispose();scratch?.Dispose();firstBank=secondBank=null;}
            base.Dispose(disposing);
        }
    }

    // Thin independent windows let the compositor translate one rule without
    // copying the full chat on each mouse move. All marks stay at fixed Xs.
    sealed class GuideBand:Form {
        readonly bool active;
        int edge=-1;
        string note;
        bool caution;
        float d;
        public GuideBand(bool live){
            active=live;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            DoubleBuffered=true;BackColor=Color.Fuchsia;TransparencyKey=BackColor;
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{
            var c=base.CreateParams;c.ExStyle|=0x08000000|0x80|0x20;return c;
        }}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            base.WndProc(ref m);
        }
        public void Place(Rectangle pane,int y,string label,bool warning){
            float scale=d>0?d:Win.ScaleAt(pane);
            int h=(int)Math.Ceiling((label==null?12:36)*scale);
            int line=Math.Min(pane.Height-1,y);
            int top=Math.Max(0,Math.Min(pane.Height-h,line-h/2));
            int offset=line-top;
            bool repaint=d!=scale||edge!=offset||caution!=warning||note!=label;
            d=scale;edge=offset;note=label;caution=warning;
            var r=new Rectangle(pane.X,pane.Y+top,pane.Width,h);
            if(Bounds!=r)Bounds=r;
            if(!Visible)Show();
            if(repaint)Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            if(edge<0)return;
            var g=e.Graphics;
            var color=SystemInformation.HighContrast?SystemColors.Highlight:
                caution?Color.FromArgb(255,159,10):active?Color.FromArgb(10,132,255):Color.FromArgb(46,188,172);
            // No antialiased fringe against the colour key.
            g.SmoothingMode=SmoothingMode.None;
            int pen=Math.Max(SystemInformation.HighContrast?3:1,(int)Math.Round(1.25*d));
            int r=Math.Max(3,(int)Math.Round(3.2*d)),at=Math.Max(8,(int)Math.Round(9*d));
            using(var ink=new SolidBrush(color))
            using(var light=new SolidBrush(Color.White))
            using(var dark=new SolidBrush(Color.FromArgb(22,25,32))){
                g.FillRectangle(ink,at,edge-pen/2,Width-2*at,pen);
                foreach(int x in new[]{at,Width-at}){
                    g.FillEllipse(light,x-r-1,edge-r-1,2*r+2,2*r+2);
                    g.FillEllipse(ink,x-r,edge-r,2*r,2*r);
                    if(active)g.FillEllipse(light,x-r/2,edge-r/2,r,r);
                }
                if(!String.IsNullOrEmpty(note)){
                    using(var font=new Font("Microsoft YaHei UI",12*d,GraphicsUnit.Pixel)){
                        int w=Math.Min(Width-2*at-12,TextRenderer.MeasureText(note,font).Width+(int)(18*d));
                        int h=(int)(24*d);
                        var box=new Rectangle(Width-w-2*at,(Height-h)/2,w,h);
                        g.FillRectangle(dark,box.X+h/2,box.Y,box.Width-h,h);
                        g.FillEllipse(dark,box.X,box.Y,h,h);g.FillEllipse(dark,box.Right-h,box.Y,h,h);
                        TextRenderer.DrawText(g,note,font,box,Color.White,TextFormatFlags.HorizontalCenter|
                            TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
                    }
                }
            }
        }
    }
}
