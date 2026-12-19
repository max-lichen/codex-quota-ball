using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace QuotaOrb
{
    public partial class Orb
    {
        static void Check(bool condition,[System.Runtime.CompilerServices.CallerLineNumber] int line=0) {
            if (!condition) throw new Exception("Assertion failed at Test.cs line "+line);
        }

        void TestGravity(Rect bounds) {
            Point start=new Point(-720,320);
            var f=new Flight();
            f.Launch(start,new Vector(),bounds);
            Check(f.Active);
            f.Advance(.2,delegate {});
            Check(f.Position.X==start.X && f.Position.Y>start.Y+39 && f.Position.Y<start.Y+43);
            Check(f.Velocity.Y>395);
            f.Launch(start,new Vector(900,0),bounds);
            f.Advance(.2,delegate {});
            Check(f.Position.X>start.X+160 && f.Position.Y>start.Y+39);
            f.Launch(start,new Vector(900,0),bounds,0,false);
            f.Advance(.2,delegate {});
            Check(f.Position.Y==start.Y && f.Velocity.Y==0);
            f.Launch(start,new Vector(0,-850),bounds);
            f.Advance(.36,delegate {});
            Check(f.Active && f.Position.Y<start.Y && Math.Abs(f.Velocity.Y)<42);
            f.Advance(.18,delegate {});
            Check(f.Active && f.Velocity.Y>0);

            double baseline=0;
            foreach (int fps in new[]{24,60,120,165}) {
                f.Launch(start,new Vector(),bounds);
                int hits=0;
                double top=start.Y,previousHeight=double.PositiveInfinity;
                for (int i=0;i<fps*6 && f.Active;i++) {
                    f.Advance(1.0/fps,(p,n)=>{
                        Check(p.Y==bounds.Bottom && n.Y==-1);
                        Check(bounds.Bottom-top<previousHeight);
                        previousHeight=bounds.Bottom-top;
                        top=bounds.Bottom;
                        hits++;
                    });
                    top=Math.Min(top,f.Position.Y);
                    Check(bounds.Contains(f.Position));
                }
                Check(!f.Active && hits>=3 && hits<12 && f.Position.Y==bounds.Bottom);
                Point resting=f.Position;
                f.Advance(.5,delegate { throw new Exception("Repeated floor impact at rest"); });
                Check(!f.Active && f.Position==resting);
                f.Launch(start,new Vector(810,-475),bounds);
                for (int frame=0;frame<fps;frame++)
                    f.Advance(1.0/fps,delegate {});
                if(fps==24) baseline=f.Position.Y;
                else Check(Math.Abs(f.Position.Y-baseline)<1);
            }
            f.Launch(new Point(start.X,bounds.Bottom),new Vector(510,0),bounds);
            f.Advance(1,delegate { throw new Exception("Spurious floor impact while sliding"); });
            Check(!f.Active && f.Position.Y==bounds.Bottom && f.Position.X>start.X);
            f.Launch(new Point(start.X,bounds.Bottom),new Vector(),bounds);
            Check(!f.Active);
        }

        void Capture(string name) {
            win.UpdateLayout();
            Layout();
            win.UpdateLayout();
            var view = (FrameworkElement)win.Content;
            int width = (int)Math.Ceiling(win.Width), height = (int)Math.Ceiling(win.Height);
            view.Measure(new Size(width,height));
            view.Arrange(new Rect(0,0,width,height));
            view.UpdateLayout();
            var bmp = new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);
            bmp.Render(view);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using (var file = File.Create(name + ".png")) png.Save(file);
        }

        void TestMotion() {
            var gesture = new Flick();
            gesture.Start(new Point(),0);
            gesture.Add(new Point(54,0),.018);
            Check(gesture.Release(.018).Length==0);
            gesture.Start(new Point(),0);
            for(int i=1;i<=60;i++) gesture.Add(new Point(i*8,0),i*.02);
            Check(gesture.Release(1.2).Length==0);
            gesture.Add(new Point(565,0),1.25);
            Check(gesture.Release(1.25).X>0 && gesture.Release(1.32).Length==0);
            gesture.Start(new Point(),0);
            gesture.Add(new Point(100,0),.04);
            gesture.Add(new Point(2,0),.085);
            Check(gesture.Release(.085).Length==0);
            gesture.Start(new Point(100,150),0);
            gesture.Add(new Point(108,152),.045);
            gesture.Add(new Point(116,155),.09);
            Check(gesture.Release(.09).Length==0);
            gesture.Add(new Point(90,180),.12);
            gesture.Add(new Point(25,210),.15);
            var v=gesture.Release(.15);
            Check(v.X<0 && v.Y>0 && v.Length>1000);
            Check(gesture.Release(.24).Length==0);
            gesture.Start(new Point(50,50),0);
            gesture.Add(new Point(650,50),.009);
            Check(gesture.Release(.01).Length<=4200.01);
            var bounds = new Rect(-1484,52,1432,720);
            TestGravity(bounds);
            foreach(int fps in new[]{24,60,120,165}) {
                var f = new Flight();
                f.Launch(bounds.TopLeft,new Vector(-3150,-2300),bounds);
                int bounces=0;
                for (int n=0; n<fps*7 && f.Active; n++) {
                    double energy=.5*f.Velocity.LengthSquared+2100*(bounds.Bottom-f.Position.Y);
                    f.Advance(1.0/fps,delegate { bounces++; });
                    Check(bounds.Contains(f.Position));
                    Check(.5*f.Velocity.LengthSquared+2100*(bounds.Bottom-f.Position.Y)<=energy+16);
                    if (n==0) Check(f.Velocity.X>0 && f.Velocity.Y>0);
                }
                Check(!f.Active && bounces>=5 && f.Position.Y==bounds.Bottom);
                foreach(Vector axis in new[]{new Vector(1,0),new Vector(0,1),new Vector(.8,.6)}) {
                    f.Launch(new Point(-700,360),axis*5600,bounds,1);
                    int impacts=0,frames=0;
                    while(f.Active && frames<fps*35) {
                        f.Advance(1.0/fps,delegate { impacts++; });
                        Check(bounds.Contains(f.Position));
                        frames++;
                    }
                    Check(!f.Active && frames>28*fps && frames<34*fps && impacts>=18 && f.Position.Y==bounds.Bottom);
                }
            }
            var pass=new Flight();
            var startPoint=new Point(-1200,320);
            pass.Launch(startPoint,new Vector(5600,0),bounds,1);
            var target=new Point(-680,320);
            Check(!pass.Advance(.14,delegate {}));
            Point free=pass.Position;
            Check(free.X>target.X+100);
            pass.Launch(startPoint,new Vector(5600,0),bounds,1);
            Check(!pass.Advance(.14,delegate {},target-new Vector(0,48)) && pass.Position==free);
            pass.Launch(startPoint,new Vector(5600,0),bounds,1);
            Check(pass.Advance(.14,delegate {},target) && !pass.Active);
            Check(Math.Abs((pass.Position-target).Length-47)<.0001);
            Point stopped=pass.Position;
            pass.Advance(.5,delegate {});
            Check(pass.Position==stopped);
            pass.Launch(startPoint,new Vector(5600,0),bounds,1);
            Check(pass.Advance(.01,delegate {},startPoint) && pass.Position==startPoint);
            pass.Launch(startPoint,new Vector(5600,0),bounds,1);
            Check(!pass.Advance(.02,delegate {},target));
            Check(!pass.Advance(.12,delegate {}) && pass.Position.X>target.X);
            field=new Rect(0,0,320,180);
            ShowTail();
            overlay.UpdateLayout();
            const int flags=0x08000020;
            Check((GetStyle(new WindowInteropHelper(overlay).Handle,-20)&flags)==flags);
            overlay.Hide();
            overlay.Opacity=0;
            tail.Trace(new Point(10,10),0);
            tail.Trace(new Point(60,10),.02);
            Check(tail.Update(new Point(60,10),field,.04));
            Check(tail.Update(new Point(60,10),field,.32));
            Check(!tail.Update(new Point(60,10),field,.47));
            // Reproduce a launch burst added after the last render, before Update().
            tail.Impact(new Point(60,10),new Vector(1,0),.56);
            using(var dc=new DrawingVisual().RenderOpen()) tail.Paint(dc,true);
            tail.Clear();
            // Run a real WPF render loop without moving the pointer or persisting the test position.
            field=WorkArea();
            var testArea=field;
            testArea.Inflate(-52,-52);
            flight.Launch(new Point(testArea.Right-6,testArea.Top+120),new Vector(260,15),testArea);
            previous=Now;
            animating=true;
            CompositionTarget.Rendering+=Frame;
            var loop=new DispatcherFrame();
            var timeout=new DispatcherTimer(DispatcherPriority.Send) {Interval=TimeSpan.FromMilliseconds(30)};
            double start=Now;
            timeout.Tick+=delegate { if (!animating || Now-start>5) loop.Continue=false; };
            timeout.Start();
            Dispatcher.PushFrame(loop);
            timeout.Stop();
            Check(!flight.Active && !animating && !overlay.IsVisible && x<testArea.Right-62 && Center.Y==testArea.Bottom);
            DefaultPosition();
            Layout();
        }

        void TestGravityMenu() {
            using(var menu=new Forms.ContextMenuStrip()) {
                AddGravityMenu(menu);
                var drop=menu.Items[0];
                var modes=((Forms.ToolStripMenuItem)menu.Items[1]).DropDownItems;
                Check(((Forms.ToolStripMenuItem)modes[0]).Checked && gravityMode==GravityMode.Throws);
                drop.PerformClick();
                Check(flight.Active && flight.Velocity.LengthSquared==0 && animating);
                var start=Center;
                AdvanceFlight(.1,Now,null);
                Check(Center.Y>start.Y && Center.X==start.X);
                StopMotion();
                modes[1].PerformClick();
                Check(gravityMode==GravityMode.Releases && !((Forms.ToolStripMenuItem)modes[0]).Checked);
                origin=Center;
                downTime=Now;
                BeginMotion(downTime);
                TrackPress(origin-new Vector(18,0),downTime+.1);
                ReleasePress(downTime+.2);
                Check(flight.Active && !charging && !dragging);
                Attach(start);
                DropAt(start);
                Check(!attached && flight.Active && Center==start);
                AdvanceFlight(.1,Now,null);
                Check(Center.Y>start.Y);
                StopMotion();
                modes[2].PerformClick();
                Check(gravityMode==GravityMode.Off && !drop.Enabled);
                origin=Center;
                downTime=Now;
                BeginMotion(downTime);
                TrackPress(origin-new Vector(140,0),downTime+.08);
                ReleasePress(downTime+.08);
                AdvanceFlight(.1,Now,null);
                Check(Center.Y==origin.Y && flight.Active);
                StopMotion();
                modes[0].PerformClick();
                Check(gravityMode==GravityMode.Throws && drop.Enabled);
            }
            DefaultPosition();
            Layout();
        }

        void TestCharge() {
            Check(Charge.Power(.25)==0 && Charge.Power(2.4)==1 && Charge.Power(12)==1);
            double speed=0;
            foreach(double held in new[]{.34,.85,1.4,2.1,2.4}) {
                DefaultPosition();
                Layout();
                origin=Center;
                before=new Point(x,y);
                pressed=true;
                downTime=Now-held;
                BeginMotion(downTime);
                TrackPress(origin,downTime+.325);
                Check(charging && !dragging && gauge.IsVisible && direction.Length==0);
                TrackPress(origin+new Vector(-60,80),downTime+held);
                Check(Math.Abs(direction.X+.6)<.001 && Math.Abs(direction.Y-.8)<.001 && Center==origin+new Vector(-60,80));
                Check(charging && dragging);
                pressed=false;
                ReleasePress(downTime+held);
                Check(flight.Position==Center && Center!=origin);
                Check(!charging && !gauge.IsVisible && flight.Active && flight.Velocity.Length>speed);
                speed=flight.Velocity.Length;
                StopMotion();
            }
            Check(Math.Abs(speed-5600)<.01);
            origin=Center;
            downTime=Now-3;
            BeginMotion(downTime);
            TrackPress(origin,Now);
            ReleasePress(Now);
            Check(!flight.Active && animating && Center==origin && tail.Dissipating && !gauge.IsVisible);
            var dissipating=new DispatcherFrame();
            var finish=new DispatcherTimer(DispatcherPriority.Send) {Interval=TimeSpan.FromMilliseconds(50)};
            double began=Now;
            finish.Tick+=delegate { if(!animating || Now-began>3) dissipating.Continue=false; };
            finish.Start();
            Dispatcher.PushFrame(dissipating);
            finish.Stop();
            Check(!animating && !tail.Dissipating && !overlay.IsVisible && Center==origin);
            downTime=Now-3;
            BeginMotion(downTime);
            for(int j=1;j<=150;j++) TrackPress(origin-new Vector(j*2,0),downTime+j*.02);
            ReleasePress(downTime+3);
            Check(!flight.Active && !charging && Center==origin-new Vector(300,0) && tail.Dissipating);
            StopMotion();
            origin=Center;
            pressed=true;
            downTime=Now-.8;
            BeginMotion(downTime);
            var loop=new DispatcherFrame();
            var wait=new DispatcherTimer(DispatcherPriority.Send) {Interval=TimeSpan.FromMilliseconds(180)};
            wait.Tick+=delegate { loop.Continue=false; };
            wait.Start();
            Dispatcher.PushFrame(loop);
            wait.Stop();
            Check(charging && overlay.IsVisible && gauge.IsVisible);
            StopMotion();
            Check(!charging && !flight.Active && !animating && !overlay.IsVisible && !gauge.IsVisible);
            // Release between rendering callbacks, then run the ball through a wall impact.
            origin=Center;
            downTime=Now-2.8;
            BeginMotion(downTime);
            TrackPress(origin+new Vector(1,-100),Now);
            ReleasePress(Now);
            var flying=new DispatcherFrame();
            var probe=new DispatcherTimer(DispatcherPriority.Send) {Interval=TimeSpan.FromMilliseconds(420)};
            probe.Tick+=delegate { flying.Continue=false; };
            probe.Start();
            Dispatcher.PushFrame(flying);
            probe.Stop();
            Check(flight.Active && overlay.IsVisible && Center!=origin && bumpTime>=0);
            var capturePoint=Center+new Vector(8,5);
            Check(CatchOnLeftDown(Environment.TickCount,capturePoint));
            Check(attached && !flight.Active && !pressed && animating && !expanded && !overlay.IsVisible && Center==capturePoint);
            Point drop=field.TopLeft+new Vector(field.Width/2,field.Height/2);
            FollowPointer(drop);
            Check(Center==drop && !charging && !dragging);
            DropAt(drop);
            FollowPointer(capturePoint);
            Check(!attached && !animating && !flight.Active && Center==drop);
            // A held pointer that began in another app follows the same path.
            Vector axis=new Vector(Center.X>field.Left+field.Width/2?-1:1,0);
            BeginMotion(Now);
            flight.Launch(Center,axis*5600,field,1);
            var waiting=Center+axis*140;
            Check(AdvanceFlight(.05,Now,waiting));
            Check(!flight.Active && attached && animating && !pressed && !dragging && !charging && !expanded);
            Check(Center==waiting);
            Check(CatchOnLeftDown(catchTick.Value,waiting));
            FollowPointer(drop);
            Check(Center==drop);
            DropAt(drop+new Vector(35,10));
            Check(!attached && !flight.Active && !animating && Center==drop+new Vector(35,10));
            Check(!CatchOnLeftDown(Environment.TickCount+10,Center));
            DefaultPosition();
            Layout();
            origin=Center;
            before=new Point(x,y);
            downTime=Now;
            flick.Start(origin,downTime);
            BeginMotion(downTime);
            TrackPress(origin+new Vector(-15,0),downTime+.1);
            Check(dragging && !charging);
            TrackPress(origin+new Vector(-65,0),downTime+1.5);
            Check(charging && dragging && Center==origin+new Vector(-65,0));
            TrackPress(origin+new Vector(-65,-100),downTime+1.64);
            Check(direction.Y<-.99 && charging && dragging);
            ReleasePress(downTime+1.65);
            Check(flight.Active && flight.Velocity.Y<0 && flight.Position==origin+new Vector(-65,-100));
            StopMotion();
            origin=Center;
            downTime=Now-3;
            BeginMotion(downTime);
            TrackPress(origin+new Vector(-120,0),downTime+2.8);
            UpdateCharge(downTime+2.9);
            Check(direction.Length==0);
            ReleasePress(downTime+3);
            Check(!flight.Active && !charging && tail.Dissipating);
            StopMotion();
            origin=Center;
            downTime=Now;
            BeginMotion(downTime);
            TrackPress(origin+new Vector(-10,0),downTime+.1);
            ReleasePress(downTime+.2);
            Check(!flight.Active && !tail.Dissipating && Center==origin+new Vector(-10,0));
            StopMotion();
            DefaultPosition();
            Layout();
        }

        void Demo(bool charge) {
            tail.Clear();
            bumpTime=-1;
            Squash(0);
            const int width=640,height=350;
            var area=new Rect(0,0,width,height);
            var bounds=area;
            bounds.Inflate(-52,-52);
            var f=new Flight();
            f.Launch(new Point(83,260),new Vector(820,-930),bounds);
            var mouse=new Flick();
            if(charge) {
                f.Launch(new Point(135,175),new Vector(),bounds);
                mouse.Start(f.Position,0);
            }
            win.UpdateLayout();
            var sprite=new RenderTargetBitmap(104,104,96,96,PixelFormats.Pbgra32);
            sprite.Render(ball);
            Point? pointer=null;
            int grabbed=-1;
            var arrow=Geometry.Parse("M0,0 L2,22 L7,17 L12,27 L17,24 L12,15 L20,15 Z");
            var sky=new LinearGradientBrush(Color.FromRgb(238,238,238),Color.FromRgb(210,210,210),34);
            var grid=Paint("#1A626262");
            string folder=charge?"charge-frames":"frames";
            Directory.CreateDirectory(folder);
            double dt=charge?.025:.02;
            int launch=charge?114:8;
            for (int i=0;i<(charge?226:190);i++) {
                double t=i*dt;
                double travel=Math.Max(0,t-.35);
                if(charge && i<=launch) {
                    double burst=Math.Max(0,t-2.65);
                    f.Position=new Point(135+85*travel+850*burst,175-58*Math.Sin(travel*2.6)-250*burst);
                    mouse.Add(f.Position,t);
                }
                Vector aim=mouse.Release(t);
                if(aim.Length>0) aim.Normalize();
                if (charge && i==launch) {
                    tail.EndCharge();
                    f.Launch(f.Position,Charge.Launch(mouse.Release(t),Charge.Power(t)),bounds,Charge.Power(t));
                    tail.Impact(f.Position,-aim,t);
                }
                if (charge && i<launch && t>=Charge.Delay) tail.SetCharge(aim,t);
                if (charge && i==159) {
                    var predict=new Flight();
                    predict.Launch(f.Position,f.Velocity,bounds,1);
                    predict.Advance(.39,delegate {});
                    pointer=predict.Position;
                }
                bool hitPointer=i>launch && grabbed<0 &&
                    f.Advance(dt,(p,n)=>Impact(p,n,t,f.Velocity),i>=163?pointer:null);
                if (hitPointer) {
                    grabbed=i;
                    tail.Clear();
                    bumpTime=-1;
                }
                if (grabbed>=0) {
                    double u=Math.Min(1,(i-grabbed)/32.0);
                    var end=new Point(175,210);
                    pointer=pointer.Value+(end-pointer.Value)*Math.Min(1,1.0/Math.Max(1,32-(i-grabbed)));
                    if (u<1) f.Position=pointer.Value;
                    else pointer=end+new Vector(9,-4)*(i-grabbed-32);
                } else tail.Trace(f.Position,t);
                tail.Update(f.Position,area,t);
                Squash(t);
                var scene=new DrawingVisual();
                using (var dc=scene.RenderOpen()) {
                    dc.DrawRectangle(sky,null,area);
                    for(int u=8;u<width;u+=24)
                        for(int j=8;j<height;j+=24)
                            dc.DrawEllipse(grid,null,new Point(u,j),1,1);
                    tail.Paint(dc,true);
                    var scale=(ScaleTransform)ball.RenderTransform;
                    dc.PushTransform(new ScaleTransform(scale.ScaleX,scale.ScaleY,f.Position.X,f.Position.Y));
                    dc.DrawImage(sprite,new Rect(f.Position.X-52,f.Position.Y-52,104,104));
                    if (charge && i<launch && t>=Charge.Delay) {
                        dc.PushTransform(new TranslateTransform(f.Position.X-52,f.Position.Y-52));
                        ChargeGauge.Paint(dc,Charge.Power(t),t-Charge.Delay);
                        dc.Pop();
                    }
                    dc.Pop();
                    if(pointer.HasValue) {
                        dc.PushTransform(new TranslateTransform(pointer.Value.X,pointer.Value.Y));
                        if(i>=163 && grabbed<0) dc.DrawEllipse(null,new Pen(Paint(Black),2),new Point(),10,10);
                        if(grabbed>=0 && i-grabbed<16) {
                            double phase=(i-grabbed)/16.0;
                            dc.PushOpacity(1-phase);
                            dc.DrawEllipse(null,new Pen(Paint(Black),3),new Point(),5+phase*25,5+phase*25);
                            dc.Pop();
                        }
                        dc.DrawGeometry(Brushes.White,new Pen(Brushes.Black,1.5),arrow);
                        dc.Pop();
                    }
                }
                var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                bmp.Render(scene);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bmp));
                using(var fs=File.Create(folder+"/shot"+i.ToString("000")+".png")) png.Save(fs);
            }
        }

        void PopDemo() {
            tail.Clear();
            bumpTime=-1;
            Squash(0);
            var area=new Rect(0,0,420,304);
            var p=new Point(210,152);
            win.UpdateLayout();
            var sprite=new RenderTargetBitmap(104,104,96,96,PixelFormats.Pbgra32);
            sprite.Render(ball);
            Directory.CreateDirectory("pop-frames");
            var bg=new LinearGradientBrush(Color.FromRgb(238,238,238),Color.FromRgb(210,210,210),34);
            for (int i=0;i<92;i++) {
                double t=i*.025;
                double hold=1.55+t;
                if(i<48) tail.SetCharge(new Vector(),hold);
                if(i==48) tail.Discharge(p,area,t,1);
                tail.Update(p,area,t);
                var scene=new DrawingVisual();
                using (var dc=scene.RenderOpen()) {
                    dc.DrawRectangle(bg,null,area);
                    tail.Paint(dc,true);
                    dc.PushTransform(new TranslateTransform(p.X-52,p.Y-52));
                    dc.DrawImage(sprite,new Rect(0,0,104,104));
                    if(i<48) ChargeGauge.Paint(dc,Charge.Power(hold),hold-Charge.Delay);
                    dc.Pop();
                }
                var bmp=new RenderTargetBitmap(420,304,96,96,PixelFormats.Pbgra32);
                bmp.Render(scene);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bmp));
                using(var fs=File.Create("pop-frames/shot"+i.ToString("000")+".png")) png.Save(fs);
            }
        }

        // Render the public demos through the normal refresh path, using synthetic data only.
        static Task<WindowLimit[]> DemoLimits() {
            var now = DateTimeOffset.Now;
            return Task.FromResult(new[] {
                new WindowLimit { usedPercent = 3, windowDurationMins = 300, resetsAt = now.AddHours(4).AddMinutes(15).ToUnixTimeSeconds() },
                new WindowLimit { usedPercent = 12, windowDurationMins = 10080, resetsAt = now.AddDays(3).AddHours(8).ToUnixTimeSeconds() }
            });
        }

        static int Test() {
            try {
                var app = new Application();
                var digits=new DrawingVisual();
                using(var dc=digits.RenderOpen()) {
                    dc.DrawRectangle(Brushes.White,null,new Rect(0,0,324,160));
                    int i=0;
                    foreach(int v in new[]{97,100,88,0,73,54,26,19,69,42,31,58,8,10,11,12}) {
                        dc.DrawImage(Ink.Lettering(v),new Rect(i%4*81+4,i/4*40+4,72,31));
                        i++;
                    }
                }
                var sheet=new RenderTargetBitmap(972,480,288,288,PixelFormats.Pbgra32);
                sheet.Render(digits);
                var sheetPng=new PngBitmapEncoder();
                sheetPng.Frames.Add(BitmapFrame.Create(sheet));
                using(var fs=File.Create("digits.png")) sheetPng.Save(fs);
                var orb = new Orb(false, DemoLimits);
                orb.DefaultPosition();
                orb.win.Opacity = 0;
                orb.win.ShowActivated = false;
                orb.win.Show();
                orb.TestMotion();
                orb.TestGravityMenu();
                orb.TestCharge();
                orb.expanded = true;
                orb.limits = new [] {
                    new WindowLimit {usedPercent = 100,windowDurationMins = 300, resetsAt = DateTimeOffset.Now.AddMinutes(25).ToUnixTimeSeconds()},
                    new WindowLimit {usedPercent = 52,windowDurationMins = 10080, resetsAt = DateTimeOffset.Now.AddDays(1.5).ToUnixTimeSeconds()}
                };
                orb.synced = DateTime.Now;
                orb.Capture("dual");
                Check(orb.percent.Text == "0%" && orb.rows.Items.Count == 2);
                orb.limits[0].resetsAt = DateTimeOffset.Now.AddMinutes(-1).ToUnixTimeSeconds();
                orb.Draw();
                Check(orb.percent.Text == "—");
                orb.error = "同步失败，请检查网络和 Codex 登录状态。";
                orb.limits = new[] { orb.limits[1] };
                orb.Capture("offline");
                Check(orb.warning.Text.Contains("上次同步") && orb.percent.Text == "48%");
                orb.limits = new WindowLimit[0];
                orb.Draw();
                Check(orb.percent.Text == "—");
                orb.error = null;
                orb.synced = default(DateTime);
                var frame = new DispatcherFrame();
                var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                tick.Tick += delegate { if (!orb.busy) frame.Continue = false; };
                orb.win.Dispatcher.BeginInvoke((Action)orb.Sync);
                tick.Start();
                Dispatcher.PushFrame(frame);
                tick.Stop();
                Check(orb.error == null && orb.synced != default(DateTime));
                Check(orb.nextSync-orb.lastAttempt==TimeSpan.FromMinutes(1));
                Check(orb.percent.Text == "88%" && orb.rows.Items.Count == 2);
                orb.Capture("preview");
                orb.Fold();
                orb.Capture("compact");
                Check(orb.win.FindName("Label")==null && orb.win.FindName("ShortTime")==null);
                Check(orb.win.Width == Size && orb.win.Height == Size);
                if (Array.IndexOf(Environment.GetCommandLineArgs(),"--demo")>=0) orb.Demo(false);
                if (Array.IndexOf(Environment.GetCommandLineArgs(),"--charge")>=0) orb.Demo(true);
                if (Array.IndexOf(Environment.GetCommandLineArgs(),"--pop")>=0) orb.PopDemo();
                File.WriteAllText("result.txt","OK " + orb.percent.Text + " " + orb.ball.ToolTip, System.Text.Encoding.UTF8);
                app.Shutdown();
                return 0;
            } catch (Exception ex) {
                File.WriteAllText("result.txt", ex.ToString(),System.Text.Encoding.UTF8);
                return 1;
            }
        }
    }
}
