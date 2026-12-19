using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace QuotaOrb
{
    class Tail : FrameworkElement
    {
        const double Life=.43, Length=650;
        struct Burst { public Point Point; public Vector Normal; public double Time,Strength; }
        readonly List<Sample> path = new List<Sample>();
        readonly List<Burst> bursts = new List<Burst>();
        readonly Brush[] mist=new Brush[32];
        readonly Pen[] rims=new Pen[32];
        readonly Pen[] cores=new Pen[32];
        readonly Pen[] stream=new Pen[32];
        readonly Pen[] wash=new Pen[32];
        readonly Pen[] dry=new Pen[32];
        Point center;
        Rect field;
        double now;
        double hold;
        double releaseTime,energy;
        Point releasePoint;
        public bool Dissipating { get; private set; }
        Vector direction;
        public void SetCharge(Vector aim,double seconds) { direction=aim; hold=seconds; }
        public void EndCharge() { hold=0; InvalidateVisual(); }
        public void Discharge(Point p,Rect r,double t,double power) {
            Clear();
            energy=power;
            releasePoint=p;
            releaseTime=t;
            Dissipating=true;
            Update(p,r,t);
        }
        double FadeTime { get { return .36+.18*energy; } }

        static Pen Line(Brush b,double w,PenLineCap cap=PenLineCap.Round) {
            var pen = new Pen(b,w) { StartLineCap=cap,EndLineCap=cap };
            pen.Freeze();
            return pen;
        }
        static SolidColorBrush Tint(Color c, double alpha) {
            c.A=(byte)(255*alpha);
            var b=new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
        public Tail() {
            for(int i=0;i<32;i++) {
                double u=i/31.0;
                Color c=Color.FromRgb(13,13,13);
                mist[i]=Tint(c,.65*u);
                rims[i]=Line(Tint(c,.52*u),.5+1.7*u);
                cores[i]=Line(Tint(c,.71*u),1+30*Math.Pow(u,.8),PenLineCap.Flat);
                stream[i]=Line(Tint(Colors.White,.32*u),5+58*Math.Sqrt(u),PenLineCap.Flat);
                wash[i]=Line(Tint(c,.31*u),3+43*Math.Sqrt(u),PenLineCap.Flat);
                dry[i]=Line(Tint(Colors.White,.44*u),.5+1.3*u);
            }
        }
        public void Trace(Point p, double t) {
            if (path.Count>0) {
                var last=path[path.Count-1];
                if ((last.Point-p).LengthSquared<2) return;
                if ((last.Point-p).Length>550) path.Clear();
                else if (t-last.Time < .004 && path.Count>1) path.RemoveAt(path.Count-1);
            }
            path.Add(new Sample(p,t));
        }
        public void Impact(Point p,Vector n,double t,double strength=1) {
            bursts.Add(new Burst { Point=p,Normal=n,Time=t,Strength=strength });
        }
        public void Clear() {
            hold=0;
            Dissipating=false;
            path.Clear(); bursts.Clear();
            InvalidateVisual();
        }
        public bool Update(Point p,Rect r,double t) {
            center=p; field=r; now=t;
            if (Dissipating && t-releaseTime>=FadeTime) Dissipating=false;
            while(path.Count>0 && t-path[0].Time>=Life) path.RemoveAt(0);
            while(bursts.Count>0 && t-bursts[0].Time>=.32) bursts.RemoveAt(0);
            InvalidateVisual();
            return Dissipating || hold>0 || path.Count>=2 || bursts.Count>0;
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            Paint(dc,true);
        }
        public void Paint(DrawingContext dc, bool maskBall) {
            dc.PushTransform(new TranslateTransform(-field.Left,-field.Top));
            if (maskBall) dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(field),new EllipseGeometry(center,46,46)));
            if (hold>0) ChargeGauge.Halo(dc,center,direction,hold);
            if (Dissipating) ChargeGauge.Pop(dc,releasePoint,energy,Math.Max(0,(now-releaseTime)/FadeTime));
            // Walk backward at regular spatial intervals, independent of frame rate.
            double distance=0, ghost=16;
            for(int i=path.Count-1;i>0 && distance<Length;i--) {
                Sample a=path[i], b=path[i-1];
                Vector v=b.Point-a.Point;
                double len=v.Length;
                if (len<.01) continue;
                double power=Math.Max(0,(1-(now-a.Time)/Life)*(1-distance/Length));
                double endPower=Math.Max(0,(1-(now-b.Time)/Life)*(1-(distance+len)/Length));
                int shade=Math.Min(31,(int)(31*power));
                var side=new Vector(-v.Y,v.X)/len;
                // Subdivide long segments so brush width also tapers at high speed.
                int pieces=(int)Math.Ceiling(len/18);
                for(int n=0;n<pieces;n++) {
                    double f0=(double)n/pieces, f1=(double)(n+1)/pieces;
                    int tone=(int)(shade*(1-f0)+Math.Min(31,31*endPower)*f0);
                    Point a0=a.Point+v*f0,b0=a.Point+v*f1;
                    dc.DrawLine(stream[tone],a0,b0);
                    dc.DrawLine(wash[tone],a0,b0);
                    dc.DrawLine(cores[tone],a0,b0);
                }
                double startWidth=Math.Sqrt(power),endWidth=Math.Sqrt(endPower);
                for(int j=-5;j<=5;j++) {
                    double offset=j*5.4+Math.Sin(j*2.35)*2.4;
                    double wa=offset+1.85*Math.Sin(a.Time*28+j*4);
                    double wb=offset+1.85*Math.Sin(b.Time*28+j*4);
                    var pen=j==-2 || j==1 || j==3 ? dry[shade] : rims[shade];
                    dc.DrawLine(pen,a.Point+side*wa*startWidth,b.Point+side*wb*endWidth);
                }
                while(ghost<distance+len && ghost<Length) {
                    double f=(ghost-distance)/len;
                    Point pos=a.Point+v*f;
                    double s=Math.Max(0,(1-(now-a.Time+(a.Time-b.Time)*f)/Life)*(1-ghost/Length));
                    int k=Math.Min(31,(int)(s*31));
                    double seed=Math.Sin(ghost*.243);
                    double radius=(1.0+4.8*seed*seed)*Math.Sqrt(s);
                    Point drop=pos+side*(7+39*seed)*Math.Sqrt(s);
                    dc.DrawEllipse(mist[k],null,drop,radius,radius*.88);
                    dc.DrawEllipse(mist[k],null,drop+side*5+v/len*3,radius*.35,radius*.32);
                    ghost+=9+4*(1+seed);
                }
                distance+=len;
            }
            foreach (var b in bursts) {
                // Mouse-up can schedule a redraw before the next composition tick.
                double age=Math.Max(0,Math.Min(1,(now-b.Time)/.32)), fade=1-age;
                int k=(int)(31*fade*b.Strength);
                Vector cross=new Vector(-b.Normal.Y,b.Normal.X);
                double radius=8+68*b.Strength*(1-fade*fade);
                dc.DrawEllipse(null,rims[k],b.Point,radius,radius);
                for(int j=-4;j<=4;j++) {
                    double angle=j*.37;
                    Vector ray=b.Normal*Math.Cos(angle)+cross*Math.Sin(angle);
                    Point p=b.Point+ray*(radius*(j%2==0?1.1:1.45));
                    dc.DrawLine(rims[k],p,p+ray*(13*fade));
                    dc.DrawEllipse(cores[k].Brush,null,p,(2+j*j*.2)*fade,(2+j*j*.15)*fade);
                }
            }
            if (maskBall) dc.Pop();
            dc.Pop();
        }
    }
}
