using System;
using System.Windows;
using System.Windows.Media;

namespace QuotaOrb
{
    // The same clock drives the gauge, the aiming guide and launch speed.
    static class Charge
    {
        public const double Delay=.32, Duration=2.08;
        public static double Power(double held) {
            return Math.Max(0,Math.Min(1,(held-Delay)/Duration));
        }
        public static Vector Launch(Vector flick, double power) {
            double speed=flick.Length;
            if (speed==0) return new Vector();
            return flick*(1+(5600-speed)*Math.Pow(power,1.15)/speed);
        }
    }

    class ChargeGauge : FrameworkElement
    {
        static readonly Point mid=new Point(52,52);
        static readonly Brush dark=Brushes.Black;
        static readonly Brush track=Brushes.WhiteSmoke;
        double power,elapsed;
        public ChargeGauge() {
            IsHitTestVisible=false;
            Visibility=Visibility.Collapsed;
        }
        public void Update(double held) {
            power=Charge.Power(held);
            elapsed=held-Charge.Delay;
            Visibility=Visibility.Visible;
            InvalidateVisual();
        }
        static Pen Stroke(Brush brush,double width) {
            return new Pen(brush,width) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
        }
        static Vector Unit(double a) { return new Vector(Math.Sin(a),-Math.Cos(a)); }
        static void Segment(DrawingContext dc,Point p,double r,double a,double length,Pen pen) {
            var arc=new StreamGeometry();
            using (var ctx=arc.Open()) {
                ctx.BeginFigure(p+Unit(a)*r,false,false);
                ctx.ArcTo(p+Unit(a+length)*r,new Size(r,r),0,length>Math.PI,SweepDirection.Clockwise,true,false);
            }
            dc.DrawGeometry(null,pen,arc);
        }
        protected override void OnRender(DrawingContext dc) { Paint(dc,power,elapsed); }
        public static void Paint(DrawingContext dc,double q,double t) {
            bool full=q>=1;
            Brush color=dark;
            double spin=3*t+4*t*Math.Min(t,Charge.Duration);
            double pulse=.5+.5*Math.Sin(t*10);
            dc.DrawEllipse(null,Stroke(Brushes.White,1),mid,46,46);
            dc.PushOpacity(.1+.1*q+.1*pulse);
            dc.DrawEllipse(null,Stroke(color,12),mid,40,40);
            dc.Pop();
            dc.DrawEllipse(null,Stroke(track,5),mid,39,39);
            if (full) dc.DrawEllipse(null,Stroke(dark,4),mid,39,39);
            else if (q>0) Segment(dc,mid,39,0,Math.PI*2*q,Stroke(color,4));
            dc.DrawEllipse(Brushes.White,null,mid+Unit(Math.PI*2*q)*39,2.5,2.5);
            var spinPen=Stroke(Brushes.White,1.5);
            for(int j=0;j<3;j++) Segment(dc,mid,43,spin+j*Math.PI*2/3,.32+.65*q,spinPen);
        }

        public static void Pop(DrawingContext dc,Point p,double q,double age) {
            Brush color=dark;
            double fade=1-age, spread=1-fade*fade*fade;
            double radius=47+(29+34*q)*spread;
            dc.PushOpacity(fade*fade);
            dc.DrawEllipse(null,Stroke(color,1+3*fade),p,radius,radius);
            dc.PushOpacity(.24);
            dc.DrawEllipse(null,Stroke(color,12*fade+1),p,radius-4,radius-4);
            dc.Pop();
            dc.Pop();
            int count=14+(int)(q*18);
            var hot=Stroke(Brushes.DimGray,1.6);
            var ray=Stroke(color,1.6+q);
            for(int i=0;i<count;i++) {
                double seed=(.618034*i)%1;
                Vector axis=Unit(2*Math.PI*i/count+.13*seed);
                double u=Math.Max(0,(age-.075*seed)/(1-.075*seed));
                double life=1-u;
                double r=47+(1-life*life*life)*(25+62*q)*(.5+.68*seed);
                Point head=p+axis*r+new Vector(0,24*u*u);
                dc.PushOpacity(Math.Pow(life,1.35)*(.7+.3*q));
                dc.DrawLine(i%3==0?hot:ray,head-axis*(5+14*seed)*life,head);
                double size=(1.4+3.2*seed)*life;
                dc.DrawEllipse(color,null,head,size,size*.89);
                dc.DrawEllipse(color,null,head+axis*(size+3),size*.4,size*.39);
                dc.Pop();
            }
        }

        public static void Halo(DrawingContext dc,Point p,Vector dir,double held) {
            double q=Charge.Power(held), t=held-Charge.Delay;
            double phase=t+Math.Min(t,Charge.Duration)*t*.65;
            Brush color=dark;
            double pulse=.5+.5*Math.Sin(t*10);
            var pen=Stroke(color,1.4);
            dc.PushOpacity(.16+.18*pulse);
            dc.DrawEllipse(null,Stroke(color,6),p,50,50);
            dc.Pop();
            int count=10+(int)(q*12);
            for (int i=0;i<count;i++) {
                double f=(phase+i*.618)%1;
                double a=i*2.4+phase*.92+f*.48;
                Vector axis=Unit(a);
                Point head=p+axis*(49+(1-f)*(32+36*q));
                dc.PushOpacity(.84*Math.Sin(f*Math.PI));
                dc.DrawLine(pen,head,head+axis*(2+4*q));
                dc.DrawEllipse(color,null,head,1.3+i%3*.75,1.3+i%3*.65);
                dc.Pop();
            }
            if(q>=1) {
                double f=(t*1.7)%1;
                dc.PushOpacity(.65*(1-f));
                dc.DrawEllipse(null,pen,p,55+f*36,55+f*36);
                dc.Pop();
            }
            if (dir.LengthSquared==0) return;
            Vector side=new Vector(-dir.Y,dir.X);
            for(int j=0;j<3;j++) {
                Point tip=p+dir*(69+q*22+j*11+3*pulse);
                dc.PushOpacity(.35+.32*j);
                Pen arrow=Stroke(color,3.2);
                dc.DrawLine(arrow,tip-dir*7+side*7,tip);
                dc.DrawLine(arrow,tip-dir*7-side*7,tip);
                dc.Pop();
            }
        }
    }
}
