using System;
using System.Drawing;
using System.Windows.Forms;

namespace SuiFu {
    // The overlay owns clicks only inside the detected message pane. It
    // never activates WeChat buttons. No mouse or keyboard hooks are used.
    sealed class LineOverlay:Form {
        Bitmap view;
        int cursorY=-1;
        int? anchor;
        bool down,uncertain;
        public bool Dragging{get{return down;}}
        public event Action<int> Confirm;
        public event Action Cancel;
        public event Action<int> ScrollChat;

        public LineOverlay(Rectangle pane){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            Bounds=pane;DoubleBuffered=true;Cursor=Cursors.Cross;
            BackColor=Color.FromArgb(238,238,238);
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{
            var c=base.CreateParams;c.ExStyle|=0x08000000|0x80;return c;
        }}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;} // MA_NOACTIVATE
            if(m.Msg==0x20a){
                int delta=unchecked((short)(m.WParam.ToInt64()>>16));
                if(!down&&delta!=0)ScrollChat(delta);
                m.Result=IntPtr.Zero;return;
            }
            base.WndProc(ref m);
        }
        int Edge(int y){return y<=2?0:y>=Height-3?Height:Math.Min(Height,Math.Max(0,y));}
        protected override void OnMouseMove(MouseEventArgs e){
            if(!down&&cursorY!=Edge(e.Y)){cursorY=Edge(e.Y);Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){
            if(!down){cursorY=-1;Invalidate();}
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Right){Cancel();return;}
            if(e.Button==MouseButtons.Left&&!down){
                cursorY=Edge(e.Y);down=true;Capture=true;Invalidate();
            }
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(!down||e.Button!=MouseButtons.Left)return;
            int at=cursorY;
            down=false;Capture=false;
            // A horizontal stroke and a simple click are equivalent. A drag
            // far outside the pane cannot accidentally select the next line.
            if(e.Y>=-3&&e.Y<=Height+3&&Math.Abs(e.Y-at)<Math.Max(32,Height/7))Confirm(at);
            else{cursorY=-1;Invalidate();}
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            if(!Capture&&down){down=false;Invalidate();}
        }
        public void Guides(ChatLines lines,bool bad){
            int? next=lines==null?(int?)null:lines.StartInView;
            if(anchor==next&&bad==uncertain)return;
            anchor=next;uncertain=bad;Invalidate();
        }
        public void PaintFrame(Frame frame,ChatLines lines,bool bad){
            if(view==null)view=new Bitmap(frame.Width,frame.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            Win.Fill(view,frame.Pixels);
            anchor=lines==null?(int?)null:lines.StartInView;
            uncertain=bad;
            if(!down){
                var p=PointToClient(Cursor.Position);
                cursorY=ClientRectangle.Contains(p)?Edge(p.Y):-1;
            }
            if(!Visible)Show();
            Invalidate();Update();
        }
        protected override void OnPaint(PaintEventArgs e){
            if(view==null)return;
            var g=e.Graphics;g.DrawImageUnscaled(view,0,0);
            var green=Color.FromArgb(0,114,85);
            var blue=uncertain?Color.FromArgb(174,79,24):Color.FromArgb(28,82,177);
            if(anchor.HasValue&&cursorY>=0){
                int top=Math.Max(0,Math.Min(anchor.Value,cursorY));
                int bottom=Math.Min(Height,Math.Max(anchor.Value,cursorY));
                using(var dim=new SolidBrush(Color.FromArgb(62,15,33,46))){
                    if(top>0)g.FillRectangle(dim,0,0,Width,top);
                    if(bottom<Height)g.FillRectangle(dim,0,bottom,Width,Height-bottom);
                }
            }
            if(anchor.HasValue&&anchor.Value>=0&&anchor.Value<=Height)Rule(g,anchor.Value,green,"起点",false);
            if(cursorY>=0)Rule(g,cursorY,anchor.HasValue?blue:green,
                anchor.HasValue?(uncertain?"请先回滚":"点选终点"):"点选起点",true);
        }
        void Rule(Graphics g,int y,Color color,string text,bool moving){
            int scale=Math.Max(1,(int)Math.Round(DeviceDpi/96.0));
            y=Math.Min(Height-1,y);
            using(var halo=new Pen(Color.FromArgb(228,255,255,255),4*scale))
            using(var ink=new Pen(color,2*scale))
            using(var fill=new SolidBrush(color))
            using(var font=Win.Ui(14f*DeviceDpi/96f,FontStyle.Bold)){
                g.DrawLine(halo,0,y,Width,y);
                g.DrawLine(ink,0,y,Width,y);
                int h=font.Height+8*scale,w=Math.Min(Width-8,TextRenderer.MeasureText(text,font).Width+16*scale);
                int top=y<h+6?y+2:y-h-2;
                var rect=new Rectangle(moving?Width-w-4:4,Math.Max(0,Math.Min(Height-h,top)),w,h);
                g.FillRectangle(fill,rect);
                TextRenderer.DrawText(g,text,font,rect,Color.White,TextFormatFlags.HorizontalCenter|
                    TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing&&view!=null){view.Dispose();view=null;}
            base.Dispose(disposing);
        }
    }
}
