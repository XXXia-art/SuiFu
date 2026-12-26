using System;
using System.Drawing;
using System.Windows.Forms;
namespace SuiFu {
    sealed class SelectOverlay: Form {
        readonly Bitmap screen;
        readonly string preview;
        Point anchor;
        bool pressed;
        Rectangle rect;
        readonly float ratio;
        public Rectangle Chosen{get;private set;}
        public SelectOverlay(Rectangle bounds,Bitmap picture,string attachmentPreview=null) {
            preview=attachmentPreview;
            screen=picture;
            StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            Bounds=bounds;DoubleBuffered=true;KeyPreview=true;Cursor=Cursors.Cross;
            using(var g=Graphics.FromImage(screen)){ratio=Math.Max(1,Math.Min(2.2f,bounds.Width/1580f));}
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.DrawImageUnscaled(screen,0,0);
            using(var mask=new SolidBrush(Color.FromArgb(120,6,20,28)))g.FillRectangle(mask,ClientRectangle);
            if(rect.Width>0&&rect.Height>0) {
                g.DrawImage(screen,rect,rect,GraphicsUnit.Pixel);
                using(var p=new Pen(Color.FromArgb(42,226,171),2))g.DrawRectangle(p,rect);
            }
            string text=pressed?string.Format("{0} × {1}  |  松开开始滚动，F8 完成，Esc 取消",rect.Width,rect.Height):"框住滚动的消息区，避开标题、输入框和滚动条   ·   Esc 取消";
            if(!pressed&&!string.IsNullOrEmpty(preview))text=preview+"　·　请框选对应聊天，F8 合并复制，Esc 取消";
            using(var font=Win.Ui(15*ratio,FontStyle.Bold)){
                var size=TextRenderer.MeasureText(text,font);
                int w=Math.Min(Width-12,size.Width+36),h=size.Height+22;
                var box=new Rectangle(pressed?Math.Min(Width-w-6,Math.Max(6,rect.Left)):(Width-w)/2,pressed?(rect.Top>h+12?rect.Top-h-9:Math.Min(Height-h-6,rect.Bottom+9)):32,w,h);
                using(var brush=new SolidBrush(Win.Ink))g.FillRectangle(brush,box);
                TextRenderer.DrawText(g,text,font,box,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;return;}
            if(e.Button!=MouseButtons.Left)return;
            Capture=pressed=true;anchor=e.Location;rect=new Rectangle(anchor,Size.Empty);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(!pressed)return;
            var r=Rectangle.FromLTRB(Math.Min(e.X,anchor.X),Math.Min(e.Y,anchor.Y),Math.Max(e.X,anchor.X),Math.Max(e.Y,anchor.Y));
            rect=Rectangle.Intersect(ClientRectangle,r);Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(!pressed||e.Button!=MouseButtons.Left)return;
            OnMouseMove(e);pressed=Capture=false;
            if(rect.Width<180||rect.Height<150){rect=Rectangle.Empty;Invalidate();return;}
            Chosen=RectangleToScreen(rect);DialogResult=DialogResult.OK;
        }
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape)DialogResult=DialogResult.Cancel;else base.OnKeyDown(e);}
    }
    sealed class Meter:Form,ICaptureMeter {
        public event Action<bool> End;
        readonly Label info;
        readonly Button done,cancel;
        public Meter(Rectangle region,Rectangle monitor,bool lineMode=false){
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;
            BackColor=Win.Ink;ForeColor=Color.White;Font=Win.Ui(14);
            var spaces=new[]{
              Rectangle.FromLTRB(monitor.Left,monitor.Top,monitor.Right,region.Top-4),
              Rectangle.FromLTRB(monitor.Left,region.Bottom+4,monitor.Right,monitor.Bottom),
              Rectangle.FromLTRB(monitor.Left,monitor.Top,region.Left-4,monitor.Bottom),
              Rectangle.FromLTRB(region.Right+4,monitor.Top,monitor.Right,monitor.Bottom)};
            Rectangle area=Rectangle.Empty;int best=0;
            foreach(var s in spaces)if(s.Width>=154&&s.Height>=42){
                int score=Math.Min(s.Width,600)*(s.Height>=105?2:1);
                if(score>best){best=score;area=s;}
            }
            if(area.IsEmpty)throw new InvalidOperationException("请在选区上方或下方留出至少 50 像素，用于显示控制条。");
            bool slim=area.Width<485;
            int width=Math.Min(588,area.Width),height=Math.Min(area.Height,slim?140:50);
            if(slim&&height<95)throw new InvalidOperationException("选区外空间太小，请给控制条留 50 像素。");
            int x=Math.Min(area.Right-width,Math.Max(area.Left,region.Left+(region.Width-width)/2));
            int y=area.Bottom<region.Top?area.Bottom-height:Math.Min(area.Bottom-height,Math.Max(area.Top,region.Top));
            Bounds=new Rectangle(x,y,width,height);
            done=ActionButton(lineMode?"重选起点":"完成 F8",Win.Teal);cancel=ActionButton("取消 Esc",Color.FromArgb(62,80,87));
            int bw=slim?Math.Min(100,(width-18)/2):88;
            done.SetBounds(width-2*bw-12,height-38,bw,32);cancel.SetBounds(width-bw-6,height-38,bw,32);
            done.Click+=(s,e)=>End(true);cancel.Click+=(s,e)=>End(false);
            info=new Label{TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.White,AutoEllipsis=true};
            info.SetBounds(10,1,slim?width-18:width-2*bw-28,slim?height-43:height-2);
            Controls.AddRange(new Control[]{info,done,cancel});
        }
        Button ActionButton(string title,Color color){
            var b=new Button{Text=title,FlatStyle=FlatStyle.Flat,BackColor=color,ForeColor=Color.White,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;return b;
        }
        public void Retrieving(){
            done.Enabled=false;done.Text="取件中";cancel.Text="停止 Esc";
            UpdateInfo("回看刚截过的微信消息，请暂时不要滚动…",false);
        }
        public void UpdateInfo(string text,bool alert=false){
            if(info.Text!=text)info.Text=text;
            info.ForeColor=alert?Color.FromArgb(255,206,127):Color.White;
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x80;return c;}}
    }
}
