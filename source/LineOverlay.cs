using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace SuiFu {
    // The overlay owns clicks only inside the detected message pane. It
    // never activates WeChat buttons. No mouse or keyboard hooks are used.
    sealed class LineOverlay:Form {
        Bitmap view;
        int cursorY=-1;
        int cursorX;
        readonly bool motion=Penmanship.Animate;
        readonly Timer glide=new Timer{Interval=16};
        float inkX=-1;
        [DllImport("user32.dll")]static extern IntPtr SetCursor(IntPtr hCursor);
        void PointAt(int x,int y,bool immediate){
            int next=Edge(y);
            if(cursorY==next&&cursorX==x&&!immediate)return;
            cursorX=x;
            if(!motion||immediate||cursorY<0)inkX=x;
            else if(!glide.Enabled)glide.Start();
            // Only the flourish moves with easing. The boundary is always
            // exactly the pixel under the mouse, even on a fast gesture.
            cursorY=next;
            Invalidate();
        }
        int? anchor;
        string hint;
        public void Hint(string value){
            if(value==hint)return;
            hint=value;Invalidate();
        }
        bool down,uncertain;
        public bool Dragging{get{return down;}}
        public event Action<int> Confirm;
        public event Action Cancel;
        public event Action<int> ScrollChat;

        public LineOverlay(Rectangle pane){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            Bounds=pane;DoubleBuffered=true;Cursor=Cursors.Cross;
            glide.Tick+=(s,e)=>{
                if(cursorY<0||!Visible||down){glide.Stop();return;}
                inkX+=(cursorX-inkX)*.26f;
                if(Math.Abs(cursorX-inkX)<.25f){inkX=cursorX;glide.Stop();}
                Invalidate();
            };
            BackColor=Color.FromArgb(238,238,238);
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{
            var c=base.CreateParams;c.ExStyle|=0x08000000|0x80;return c;
        }}
        protected override void WndProc(ref Message m){
            // Hide the pointer only over this window's client area. Do not
            // change the global cursor scheme or the system visibility count.
            if(m.Msg==0x20&&(m.LParam.ToInt64()&65535)==1&&!SystemInformation.HighContrast){
                SetCursor(IntPtr.Zero);m.Result=new IntPtr(1);return;
            }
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
            if(!down)PointAt(e.X,e.Y,false);
        }
        protected override void OnMouseLeave(EventArgs e){
            if(!down){cursorY=-1;Invalidate();}
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Right){Cancel();return;}
            if(e.Button==MouseButtons.Left&&!down){
                PointAt(e.X,e.Y,true);down=true;Capture=true;Invalidate();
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
                if(ClientRectangle.Contains(p))PointAt(p.X,p.Y,cursorY<0);
                else cursorY=-1;
            }
            if(!Visible)Show();
            Invalidate();Update();
        }
        protected override void OnPaint(PaintEventArgs e){
            if(view==null)return;
            var g=e.Graphics;g.DrawImageUnscaled(view,0,0);
            bool strong=SystemInformation.HighContrast;
            Color ink=strong?SystemColors.WindowText:Penmanship.Ink;
            Color active=strong?SystemColors.Highlight:uncertain?Penmanship.Ochre:Penmanship.Blue;
            if(anchor.HasValue&&cursorY>=0){
                int top=Math.Max(0,Math.Min(anchor.Value,cursorY));
                int bottom=Math.Min(Height,Math.Max(anchor.Value,cursorY));
                using(var wash=new SolidBrush(Color.FromArgb(strong?76:40,Penmanship.Ink))){
                    if(top>0)g.FillRectangle(wash,0,0,Width,top);
                    if(bottom<Height)g.FillRectangle(wash,0,bottom,Width,Height-bottom);
                }
            }
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(anchor.HasValue&&anchor>=0&&anchor<=Height)Rule(g,anchor.Value,ink,"起",false);
            if(cursorY>=0&&(!anchor.HasValue||Math.Abs(cursorY-anchor.Value)>1))
                Rule(g,cursorY,active,hint??(anchor.HasValue?(uncertain?"请回滚":anchor.Value<0?"↑  止":anchor.Value>Height?"↓  止":"止"):"起"),true);
            else if(cursorY>=0&&anchor.HasValue){
                float scale=Math.Max(1,DeviceDpi/96f);
                float markX=Math.Max(8*scale,Math.Min(Width-45*scale,inkX-2*scale));
                if(markX>52*scale)Penmanship.Draw(g,markX,cursorY-36*scale*32/220,36*scale,active,0,true);
            }
        }
        void Rule(Graphics g,int edge,Color color,string label,bool moving){
            float d=Math.Max(1,DeviceDpi/96f),glyph=(down&&moving?32:36)*d;
            float y=Math.Min(Height-1,edge);
            bool high=SystemInformation.HighContrast;
            var backing=high?SystemColors.Window:Penmanship.Paper;
            float x=moving?Math.Max(8*d,Math.Min(Width-glyph-9*d,inkX-2*d)):11*d;
            float top=y+glyph*.58f<Height?y-glyph*32/220:y-glyph*.76f;
            float r=3.2f*d,stroke=(high?2.7f:1.45f)*d;
            using(var outline=new Pen(backing,stroke+2*d))
            using(var rule=new Pen(color,stroke))
            using(var bg=new SolidBrush(backing))
            using(var ink=new SolidBrush(color)){
                // The overbar of the website's handwritten radical continues
                // across the selected row. Hollow moving pin, solid fixed pin.
                foreach(var pen in new[]{outline,rule}){
                    if(x>12*d)g.DrawLine(pen,0,y,x-4*d,y);
                    g.DrawLine(pen,top<y-glyph*.3f?0:x+glyph*.60f,y,Width,y);
                }
                foreach(float cx in new[]{5*d,Width-5*d}){
                    g.FillEllipse(bg,cx-r-d,y-r-d,2*(r+d),2*(r+d));
                    if(moving)g.DrawEllipse(rule,cx-r,y-r,2*r,2*r);
                    else g.FillEllipse(ink,cx-r,y-r,2*r,2*r);
                }
                Penmanship.Draw(g,x,top,glyph,color,0,true);
                if(!moving&&cursorY>=0&&Math.Abs(cursorY-edge)<34*d)return;
                bool note=label.Length>5;
                using(var font=new Font(note?"Microsoft YaHei UI":"SimSun",(note?13:15)*d,FontStyle.Regular,GraphicsUnit.Pixel))
                using(var sf=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
                    float w=Math.Min(Width-24*d,g.MeasureString(label,font).Width+9*d),h=23*d;
                    float tx=x+glyph>Width-w-18*d?12*d:Width-w-12*d;
                    float ty=y>=h+4*d?y-h-3*d:y+3*d;
                    var rect=new RectangleF(tx,ty,w,h);
                    using(var pill=new GraphicsPath()){
                        float a=Math.Min(w,h);
                        pill.AddArc(rect.Left,rect.Top,a,h,90,180);
                        pill.AddArc(rect.Right-a,rect.Top,a,h,-90,180);
                        pill.CloseFigure();
                        using(var paper=new SolidBrush(Color.FromArgb(high?255:245,backing)))g.FillPath(paper,pill);
                    }
                    g.DrawString(label,font,ink,rect,sf);
                }
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing)glide.Dispose();
            if(disposing&&view!=null){view.Dispose();view=null;}
            base.Dispose(disposing);
        }
    }
}
