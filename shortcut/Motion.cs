using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SuiFu {
    // Exact critically damped solution. A change of target keeps both the
    // on-screen position and its velocity, even between two render ticks.
    internal sealed class Spring {
        readonly Action<double> draw;
        readonly double omega;
        readonly Stopwatch clock=new Stopwatch();
        double velocity,target;
        public double Value{get;private set;}
        public Spring(double response,Action<double> draw){
            this.draw=draw;omega=2*Math.PI/response;
        }
        public void To(double next,bool animate){
            target=next;
            if(!animate||!PocketArt.Motion){Snap();return;}
            if(clock.IsRunning||Value==target)return;
            clock.Restart();
            CompositionTarget.Rendering+=Tick;
        }
        public void Snap(){
            if(clock.IsRunning)CompositionTarget.Rendering-=Tick;
            clock.Reset();velocity=0;Value=target;
            draw(Value);
        }
        void Tick(object sender,EventArgs e){
            double elapsed=clock.Elapsed.TotalSeconds;
            clock.Restart();
            if(!PocketArt.Motion){Snap();return;}
            Step(elapsed);
        }
        internal void Step(double seconds){
            double offset=Value-target,k=velocity+omega*offset,decay=Math.Exp(-omega*seconds);
            Value=target+(offset+k*seconds)*decay;
            velocity=(velocity-k*omega*seconds)*decay;
            if(Math.Abs(Value-target)<.0007&&Math.Abs(velocity)<.025)Snap();
            else draw(Value);
        }
    }

    // The track, thumb and press feedback are one control. The checked state
    // always comes from the registered shortcut, including a failed change.
    internal sealed class PowerSwitch {
        readonly ToggleButton button;
        readonly Spring position,press;
        readonly TranslateTransform slide=new TranslateTransform();
        readonly ScaleTransform stretch=new ScaleTransform(1,1,10,10);
        Border green;
        public PowerSwitch(ToggleButton button){
            this.button=button;
            position=new Spring(.175,v=>Paint());
            press=new Spring(.105,v=>Paint());
            button.Loaded+=(s,e)=>Attach();
            button.Unloaded+=(s,e)=>Finish();
            button.PreviewMouseLeftButtonDown+=(s,e)=>press.To(1,true);
            button.PreviewMouseLeftButtonUp+=(s,e)=>press.To(0,true);
            button.MouseEnter+=(s,e)=>{if(button.IsPressed)press.To(1,true);};
            button.LostMouseCapture+=(s,e)=>press.To(0,true);
            button.MouseLeave+=(s,e)=>press.To(0,true);
        }
        void Attach(){
            button.ApplyTemplate();
            green=(Border)button.Template.FindName("Green",button);
            var knob=(Ellipse)button.Template.FindName("Knob",button);
            var transform=new TransformGroup();
            transform.Children.Add(stretch);transform.Children.Add(slide);
            knob.RenderTransform=transform;
            if(SystemParameters.HighContrast){
                var track=(Border)button.Template.FindName("Track",button);
                track.Background=SystemColors.WindowTextBrush;
                green.Background=SystemColors.HighlightBrush;
                knob.Fill=SystemColors.WindowBrush;
            }
            Paint();
        }
        void Paint(){
            double x=position.Value,s=press.Value;
            slide.X=16*x+(1-2*x)*1.5*s;
            stretch.ScaleX=1+.15*s;
            if(green!=null)green.Opacity=x;
        }
        public void Set(bool on,bool animate){
            button.IsChecked=on;
            position.To(on?1:0,animate);
        }
        public void Finish(){press.To(0,false);position.Snap();}
    }
}
