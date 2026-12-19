using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace QuotaOrb
{
    struct Sample
    {
        public Point Point;
        public double Time;
        public Sample(Point point, double time) { Point=point; Time=time; }
    }

    // Use a short time window rather than the last two Windows mouse events.
    class Flick
    {
        const double Window=.12, MinDistance=56, MinSpeed=550, Pause=.065;
        readonly List<Sample> samples = new List<Sample>();
        public void Start(Point p, double t) {
            samples.Clear();
            Add(p,t);
        }
        public void Add(Point p, double t) {
            if (samples.Count > 0 && samples[samples.Count-1].Point == p) return;
            while (samples.Count > 1 && samples[1].Time < t-Window) samples.RemoveAt(0);
            samples.Add(new Sample(p,t));
        }
        public Vector Release(double t) {
            if (samples.Count < 2) return new Vector();
            Sample last = samples[samples.Count-1];
            double idle = t-last.Time;
            if (idle >= Pause) return new Vector();
            double cutoff=t-Window;
            int i=0;
            while (i+1<samples.Count && samples[i+1].Time<=cutoff) i++;
            Sample first=samples[i];
            if (first.Time < cutoff) {
                Sample b=samples[i+1];
                // After a stationary hold the previous point can be seconds old.
                double f=b.Time-first.Time>Window ? 0 : (cutoff-first.Time)/(b.Time-first.Time);
                first=new Sample(first.Point+(b.Point-first.Point)*f,cutoff);
            }
            Vector delta = last.Point-first.Point;
            if (delta.Length < MinDistance) return new Vector();
            Vector v = delta/Math.Max(.022,t-first.Time);
            if (v.Length < MinSpeed) return new Vector();
            return v*Math.Min(1.45,4200/v.Length);
        }
    }

    enum GravityMode { Throws, Releases, Off }

    // Logical pixels, seconds and a positive-down Y axis. Bounds constrain the center.
    class Flight
    {
        const double Radius=47, Gravity=2100, MinRebound=82;
        public Point Position;
        public Vector Velocity;
        public Rect Bounds;
        double coast;
        bool gravity;
        public bool Active { get; private set; }
        public void Stop() {
            Velocity=new Vector();
            Active=false;
        }
        public void Launch(Point p, Vector v, Rect area, double power=0, bool useGravity=true) {
            Bounds=area;
            Position=p;
            Velocity=v;
            gravity=useGravity;
            coast=28*Math.Pow(Math.Max(0,Math.Min(1,power)),4);
            Active=!area.IsEmpty && area.Width>0 && area.Height>0 &&
                (v.LengthSquared>0 || (gravity && p.Y<area.Bottom));
        }

        // Fraction of this substep before impact, or infinity for a clear path.
        static double WallFraction(double pos,double delta,double lo,double hi) {
            if (delta>0 && pos+delta>=hi) return (hi-pos)/delta;
            if (delta<0 && pos+delta<=lo) return (lo-pos)/delta;
            return double.PositiveInfinity;
        }

        bool Catch(Point pointer,Vector travel) {
            Vector offset=pointer-Position;
            if (offset.LengthSquared>Radius*Radius) {
                double length=travel.Length;
                if (length==0) return false;
                Vector axis=travel/length;
                double along=Vector.Multiply(offset,axis);
                double chord=Radius*Radius-offset.LengthSquared+along*along;
                if (chord<0 || along<=0) return false;
                double entry=along-Math.Sqrt(chord);
                if (entry>length) return false;
                Position+=axis*Math.Max(0,entry);
            }
            Stop();
            return true;
        }

        Vector EndVelocity(double h,bool gliding,bool grounded) {
            double speed=Velocity.Length;
            // Rolling resistance finishes a slide without restarting a tiny bounce.
            if (grounded && !gliding)
                return new Vector(Math.Sign(Velocity.X)*Math.Max(0,Math.Abs(Velocity.X)-950*h),0);
            if (!gravity && !gliding) {
                double next=Math.Max(0,(speed+320)*Math.Exp(-.53*h)-320);
                return speed>0 ? Velocity*(next/speed) : new Vector();
            }
            double drag=gliding ? .012 : .48;
            if (gliding && speed>1400) drag+=1.1*(1-1400/speed);
            double decay=Math.Exp(-drag*h);
            Vector end=Velocity*decay;
            if (gravity && !grounded) end.Y+=Gravity*(1-decay)/drag;
            return end;
        }

        public bool Advance(double dt, Action<Point,Vector> hit,Point? heldPointer=null) {
            while (dt>0 && Active) {
                bool gliding=coast>0;
                double h=Math.Min(dt,1.0/240);
                if (gliding) h=Math.Min(h,coast);
                bool grounded=gravity && Position.Y==Bounds.Bottom && Velocity.Y==0;
                Vector end=EndVelocity(h,gliding,grounded);
                Vector delta=(Velocity+end)*(.5*h);
                double tx=WallFraction(Position.X,delta.X,Bounds.Left,Bounds.Right);
                double ty=WallFraction(Position.Y,delta.Y,Bounds.Top,Bounds.Bottom);
                double fraction=Math.Max(0,Math.Min(1,Math.Min(tx,ty)));
                // Sweep only up to the first collision, then integrate the remaining time.
                if (heldPointer.HasValue && Catch(heldPointer.Value,delta*fraction)) return true;
                Position+=delta*fraction;
                Velocity+=(end-Velocity)*fraction;
                dt-=h*fraction;
                coast=Math.Max(0,coast-h*fraction);
                bool wallX=tx<=fraction,wallY=ty<=fraction;
                bool left=delta.X<0,top=delta.Y<0;
                if (wallX) Position.X=left?Bounds.Left:Bounds.Right;
                if (wallY) Position.Y=top?Bounds.Top:Bounds.Bottom;
                if (wallX) {
                    Velocity.X*=(gliding ? -.993 : -.86);
                    hit(Position,new Vector(left?1:-1,0));
                }
                if (wallY) {
                    bool floor=gravity && !top;
                    double rebound=gliding ? .993 : floor ? .735 : .86;
                    Velocity.Y*=-rebound;
                    if (floor) {
                        Velocity.X*=gliding ? .998 : .91;
                        if (Math.Abs(Velocity.Y)<MinRebound) Velocity.Y=0;
                    }
                    if (!floor || Math.Abs(Velocity.Y)>140)
                        hit(Position,new Vector(0,top?1:-1));
                }
                // At the apex of a vertical throw speed can be zero while still airborne.
                if (gravity) {
                    if (Position.Y==Bounds.Bottom && Velocity.Y==0 && Math.Abs(Velocity.X)<14) Stop();
                } else if (Velocity.Length<42) Stop();
            }
            return false;
        }
    }

    public partial class Orb
    {
        readonly Stopwatch watch = Stopwatch.StartNew();
        readonly Flick flick = new Flick();
        readonly Flight flight = new Flight();
        readonly Tail tail = new Tail();
        readonly ChargeGauge gauge=new ChargeGauge();
        GravityMode gravityMode=GravityMode.Throws;
        bool attached;
        int? catchTick;
        double downTime;
        bool charging;
        Vector direction;
        Window overlay;
        Rect field;
        Point origin, before;
        bool pressed, dragging, animating;
        double previous, bumpTime = -1, bumpStrength;
        Vector normal;
        double Now { get { return watch.Elapsed.TotalSeconds; } }
        Point Center { get { return new Point(x+52,y+52); } }

        void WireMotion() {
            ball.Children.Add(gauge);
            win.PreviewMouseLeftButtonDown += (s,e) => {
                if (CatchOnLeftDown(e.Timestamp,MousePosition())) { e.Handled=true; return; }
                if (!ball.IsMouseOver) return;
                StopMotion();
                origin=MousePosition();
                downTime=Now;
                pressed = ball.CaptureMouse();
                if (pressed) BeginMotion(downTime);
                e.Handled = true;
            };
            ball.MouseMove += (s,e) => {
                if (attached && e.LeftButton==MouseButtonState.Pressed) {
                    FollowPointer(MousePosition());
                    return;
                }
                if (pressed && e.LeftButton == MouseButtonState.Pressed) TrackPress(MousePosition(),Now);
            };
            ball.MouseLeftButtonUp += (s,e) => {
                if (attached) {
                    DropAt(MousePosition());
                    e.Handled=true;
                    return;
                }
                if (!pressed) return;
                double t=Now;
                TrackPress(MousePosition(),t);
                pressed=false;
                ball.ReleaseMouseCapture();
                ReleasePress(t);
                e.Handled=true;
            };
            ball.LostMouseCapture += delegate { if (pressed) StopMotion(); };
        }

        bool CatchOnLeftDown(int timestamp,Point pointer) {
            // A render tick can see the physical press before WPF delivers it.
            bool duplicate=catchTick.HasValue && unchecked(timestamp-catchTick.Value)<=0;
            catchTick=null;
            if (duplicate || attached) return true;
            if (!flight.Active) return false;
            Attach(pointer);
            return true;
        }

        void Attach(Point pointer) {
            // Keep the rendering callback, but leave the old flight and any charge behind.
            flight.Stop();
            attached=true;
            bumpTime=-1;
            Squash(Now);
            tail.Clear();
            if (overlay!=null) overlay.Hide();
            FollowPointer(pointer);
        }

        void FollowPointer(Point pointer) {
            if (!attached) return;
            x=pointer.X-Size/2;
            y=pointer.Y-Size/2;
            win.Left=x;
            win.Top=y;
        }

        void DropAt(Point pointer) {
            if (!attached) return;
            FollowPointer(pointer);
            if (gravityMode==GravityMode.Releases) {
                attached=false;
                Layout();
                FreeFall(Now);
                return;
            }
            StopMotion();
        }

        void FreeFall(double t) {
            Rect bounds=WorkArea();
            if (field!=bounds) {
                if (overlay!=null) overlay.Hide();
                tail.Clear();
                field=bounds;
            }
            bounds.Inflate(-52,-52);
            flight.Launch(Center,new Vector(),bounds);
            dragging=false;
            previous=t;
            if (!flight.Active) {
                Save();
                if (!tail.Dissipating) StopMotion();
            }
        }

        void ReleaseWithoutFlick(double t) {
            bool fall=gravityMode==GravityMode.Releases;
            if (charging) Dissipate(t);
            else if (!fall) StopMotion();
            if (fall) FreeFall(t);
        }

        void BeginMotion(double t) {
            ToolTipService.SetIsEnabled(ball,false);
            previous=t;
            field=WorkArea();
            before=new Point(x,y);
            flick.Start(origin,t);
            direction=new Vector();
            animating=true;
            CompositionTarget.Rendering+=Frame;
        }

        void TrackPress(Point p,double t) {
            DragTo(p,t);
            UpdateCharge(t);
        }

        void UpdateCharge(double t) {
            double held=t-downTime;
            if (held>=Charge.Delay) {
                if (!charging) {
                    charging=true;
                    if (expanded) Fold();
                }
                direction=flick.Release(t);
                if (direction.LengthSquared>0) direction.Normalize();
                gauge.Update(held);
                tail.SetCharge(direction,held);
            }
        }

        void ReleasePress(double t) {
            if (charging || dragging) {
                var bounds=field;
                bounds.Inflate(-52,-52);
                Vector velocity=flick.Release(t);
                if (velocity.LengthSquared==0) { ReleaseWithoutFlick(t); return; }
                if (charging) {
                    velocity=Charge.Launch(velocity,Charge.Power(t-downTime));
                    charging=false;
                    gauge.Visibility=Visibility.Collapsed;
                    tail.EndCharge();
                    tail.Trace(Center,t);
                    tail.Impact(Center,-direction,t);
                    tail.Update(Center,field,t);
                }
                dragging=false;
                flight.Launch(Center,velocity,bounds,Charge.Power(t-downTime),gravityMode!=GravityMode.Off);
                previous=t;
            } else {
                StopMotion();
                expanded=!expanded;
                Layout();
                if (expanded) win.Activate();
            }
        }

        void Dissipate(double t) {
            if (dragging) Save();
            pressed=dragging=charging=false;
            if (ball.IsMouseCaptured) ball.ReleaseMouseCapture();
            gauge.Visibility=Visibility.Collapsed;
            tail.Discharge(Center,field,t,Charge.Power(t-downTime));
            previous=t;
            ShowTail();
        }

        void DragTo(Point p, double t) {
            Vector delta=p-origin;
            flick.Add(p,t);
            if (!dragging) {
                if (delta.Length < 6) return;
                if (expanded) Fold();
                dragging=true;
                tail.Trace(Center,t);
            }
            x=before.X+delta.X; y=before.Y+delta.Y;
            var area=WorkArea();
            if (field != area) {
                field=area;
                tail.Clear();
                if (overlay != null) overlay.Hide();
            }
            x=Math.Max(field.Left,Math.Min(x,field.Right-Size));
            y=Math.Max(field.Top,Math.Min(y,field.Bottom-Size));
            win.Left=x; win.Top=y;
            tail.Trace(Center,t);
        }

        // The tail is on its own transparent tool window so it never intercepts
        // clicks on the desktop and never changes the ball's mouse capture.
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
        static extern int GetStyle(IntPtr hwnd, int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")]
        static extern int SetStyle(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int virtualKey);
        void ShowTail() {
            if (overlay==null) {
                overlay = new Window {
                    ShowInTaskbar=false, ShowActivated=false, Focusable=false,
                    WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                    AllowsTransparency=true, Background=Brushes.Transparent, Topmost=true,
                    IsHitTestVisible=false, Content=tail
                };
                var handle = new WindowInteropHelper(overlay).EnsureHandle();
                const int ExStyle=-20, Transparent=0x20, ToolWindow=0x80, NoActivate=0x08000000;
                SetStyle(handle,ExStyle,GetStyle(handle,ExStyle)|Transparent|ToolWindow|NoActivate);
            }
            if (!overlay.IsVisible) {
                overlay.Left=field.Left; overlay.Top=field.Top;
                overlay.Width=field.Width; overlay.Height=field.Height;
                overlay.Show();
            }
        }

        void Frame(object sender, EventArgs e) {
            double t=Now, dt=Math.Min(.055,t-previous);
            if (dt<=0) return;
            previous=t;
            // If the press began in another app, it still owns the mouse-up event.
            // Check the button on each frame instead of taking capture from that app.
            if (attached) {
                if ((GetAsyncKeyState(0x01)&0x8000)!=0) FollowPointer(MousePosition());
                else DropAt(MousePosition());
                return;
            }
            if (pressed) UpdateCharge(t);
            if (flight.Active) {
                Point? held=settings!=null && (GetAsyncKeyState(0x01)&0x8000)!=0 ? (Point?)MousePosition() : null;
                if (AdvanceFlight(dt,t,held)) return;
            }
            Squash(t);
            if (tail.Update(Center,field,t)) ShowTail();
            else {
                if (overlay != null && overlay.IsVisible) overlay.Hide();
                if (!pressed && !flight.Active) StopMotion();
            }
        }

        bool AdvanceFlight(double dt,double t,Point? held) {
            bool contact=flight.Advance(dt, (p,n) => Impact(p,n,t,flight.Velocity),held);
            if (contact) {
                catchTick=Environment.TickCount;
                Attach(held.Value);
                return true;
            }
            x=flight.Position.X-52; y=flight.Position.Y-52;
            win.Left=x; win.Top=y;
            tail.Trace(Center,t);
            if (!flight.Active) Save();
            return false;
        }

        void Impact(Point p,Vector n,double t,Vector outgoing) {
            normal=n;
            bumpTime=t;
            bumpStrength=Math.Min(1,Math.Abs(Vector.Multiply(n,outgoing))/950);
            tail.Trace(p,t);
            tail.Impact(p-n*46,n,t,bumpStrength);
        }

        void Squash(double t) {
            double phase=(t-bumpTime)/.19;
            double k=phase>=1 ? 0 : .11*bumpStrength*Math.Cos(phase*2*Math.PI)*Math.Pow(1-phase,2);
            var scale=(ScaleTransform)ball.RenderTransform;
            scale.ScaleX=normal.X!=0 ? 1-k : 1+k*.5;
            scale.ScaleY=normal.Y!=0 ? 1-k : 1+k*.5;
        }

        void StopMotion() {
            bool save=dragging || flight.Active || attached;
            if (attached) {
                attached=false;
                if (win.IsVisible) Layout();
            }
            pressed=dragging=charging=false;
            gauge.Visibility=Visibility.Collapsed;
            if (ball.IsMouseCaptured) ball.ReleaseMouseCapture();
            flight.Stop();
            if (animating) {
                CompositionTarget.Rendering -= Frame;
                animating=false;
                tail.Clear();
                if (overlay!=null) overlay.Hide();
                bumpTime=-1;
                Squash(Now);
                ToolTipService.SetIsEnabled(ball,true);
            }
            if (save) Save();
        }
    }
}
