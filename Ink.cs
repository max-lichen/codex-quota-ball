using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuotaOrb
{
    // High-resolution paper, mountain washes and a dry circular brush stroke.
    // Only regenerated when the displayed quota changes.
    static class Ink
    {
        // Hand-drawn outlines in a 17 x 25 em box. The points of the strokes
        // are left open and tapered like a loaded brush lifting off paper.
        static readonly string[] figures={
            "M11,1 C4,-.5 -1,13 1,21 C3,28 12,25 15,15 C18,6 16,1 10,1 Z M11,3 C16,3 10,24 5,23 C2,22 6,4 11,3 Z",
            "M1,8 Q5,4 7,1 Q8,-1 11,2 C12,4 10,5 9,9 L5,23 3,25 2,22 2,18 6,6 Q4,8 1,8 Z",
            "M2,8 C2,2 13,-3 16,4 C18,9 9,15 5,20 Q10,19 14,19 L17,21 14,22 Q9,22 3,25 C0,25 -1,22 1,20 C7,13 14,6 12,4 Q9,2 4,9 L3,10 Z",
            "M2,3 Q7,3 12,0 C15,0 17,2 16,4 L9,11 C22,12 9,28 2,24 L0,21 Q6,25 11,16 Q13,11 6,14 L4,12 11,4 C7,6 4,8 2,3 Z",
            "M10,1 Q9,6 3,15 L9,14 Q10,7 12,5 L15,6 12,14 16,13 17,15 12,17 9,24 7,25 7,20 8,18 2,19 0,17 Q5,7 7,1 Z",
            "M4,2 Q9,2 15,0 L17,2 Q13,5 6,5 L4,11 C17,4 19,17 9,23 Q3,27 0,21 C6,25 12,17 11,13 Q10,10 4,14 L1,13 Z",
            "M16,0 C12,2 7,8 6,12 C12,7 18,11 14,19 C10,27 1,27 1,19 Q1,8 12,1 Z M5,16 C2,26 9,23 11,15 Q11,11 5,16 Z",
            "M.2,2.5 Q2,3.5 8,1.8 L14,0 Q17,.2 18,3 Q12,9 7,21 L4,25 4.4,22 3,24 C4,17 9,9 12.7,4 Q6,6 3.5,6.7 Q1,6.5 .2,2.5 Z",
            "M6,12 C-4,4 14,-5 16,4 Q17,8 10,12 C23,21 1,31 .5,21 Q0,16 6,12 Z M8,10 C17,3 11,0 7,5 Q5,7 8,10 Z M7,14 C-3,25 17,25 7,14 Z",
            "M13,1 C6,-2 -3,11 2,15 Q5,18 11,12 C9,17 5,23 .3,24 Q5,26 10,21 C16,15 19,1 12,1 Z M11,3 Q14,4 11,9 C3,17 3,9 9,4 Z",
            "M17,1 Q13,9 2,24 L0,24 C2,19 12,6 15,1 Z M6,3 C1,1 -2,11 2,12 C7,13 11,3 6,3 Z M6,4 C8,5 3,13 2,10 Q2,6 6,4 Z M14,14 C9,13 6,22 10,23 C16,25 20,13 14,14 Z M14,15 C17,15 12,24 11,21 Q11,17 14,15 Z"
        };
        static readonly BitmapSource[] letters=new BitmapSource[101];
        public static BitmapSource Lettering(int value) {
            if (letters[value]!=null) return letters[value];
            const int width=72,height=31;
            string chars=value.ToString()+"%";
            double advance=0;
            foreach(char ch in chars) advance+=ch=='1'?12:18;
            double scale=Math.Min(.98,64/advance);
            var drawing=new DrawingVisual();
            using (var dc=drawing.RenderOpen()) {
                double x=(width-advance*scale)*.5;
                foreach(char ch in chars) {
                    int index=ch=='%'?10:ch-'0';
                    dc.PushTransform(new TranslateTransform(x, ch=='%' ? 5.5:3));
                    dc.PushTransform(new ScaleTransform(scale,ch=='%'?.81:.97));
                    dc.DrawGeometry(Brushes.Black,null,Geometry.Parse(figures[index]));
                    dc.Pop(); dc.Pop();
                    x+=scale*(ch=='1'?12:18);
                }
            }
            var original=new RenderTargetBitmap(width*S,height*S,96*S,96*S,PixelFormats.Pbgra32);
            original.Render(drawing);
            var rgba=new byte[width*height*S*S*4];
            original.CopyPixels(rgba,width*S*4,0);
            var ink=new byte[rgba.Length];
            for(int y=0;y<height*S;y++) for(int x=1;x<width*S-1;x++) {
                int i=4*(y*width*S+x);
                double grain=Noise(x,y);
                double warp=Wash(x*.05,y*.25)-.5+(grain-.5)*.46;
                double cover=(rgba[i+3]*(1-Math.Abs(warp))+rgba[i+3+4*Math.Sign(warp)]*Math.Abs(warp))/255;
                double dry=Sat((Wash((x+y*.37)*.77,y*.057)-.66)*3.4);
                Pixel(ink,i,4+grain*14,cover*(1-dry*.64));
            }
            return letters[value]=Bitmap(width,height,ink);
        }
        const int S=3;
        static double Sat(double n) { return Math.Max(0,Math.Min(1,n)); }
        static double Noise(int x,int y) {
            unchecked {
                uint v=(uint)(x*19349663 ^ y*73856093);
                v ^= v>>16; v*=0x7feb352d; v^=v>>15; v*=0x846ca68b; v^=v>>16;
                return (v&65535)/65535.0;
            }
        }
        static double Wash(double u,double v) {
            int x=(int)Math.Floor(u),y=(int)Math.Floor(v);
            double a=u-x,b=v-y;
            a*=a*(3-2*a); b*=b*(3-2*b);
            return ((1-a)*Noise(x,y)+a*Noise(x+1,y))*(1-b)+((1-a)*Noise(x,y+1)+a*Noise(x+1,y+1))*b;
        }
        static double Peak(double x,double at,double width) {
            return Math.Exp(-Math.Abs(x-at)/width);
        }
        static double Ridge(double x,int i) {
            double z=0;
            for(int j=0;j<7;j++) {
                double f=1<<j;
                z+=(Wash(x*f/25,41+i*17)-.5)*18/Math.Pow(f,.76);
            }
            if(i==0) return 41+z-25*Peak(x,154,28)-29*Peak(x,222,35)-20*Peak(x,262,22);
            if(i==1) return 54+z-18*Peak(x,190,24)-36*Peak(x,245,21)-19*Peak(x,262,25);
            return 66+z-39*Peak(x,289,32)-20*Peak(x,271,14)-15*Peak(x,119,17);
        }
        // Three receding riverbanks leave a band of mist under the lettering.
        static double Bank(double x,int layer) {
            double rough=0;
            for(int j=0;j<5;j++) {
                double f=1<<j;
                rough+=(Wash(x*f/9,12+layer*7)-.5)*5/Math.Pow(f,.79);
            }
            if (layer==0) return 76+rough-9*Peak(x,40,10)-11*Peak(x,66,9)-6*Peak(x,76,9);
            if (layer==1) return 82+rough-15*Peak(x,28,15)-12*Peak(x,73,11)-6*Peak(x,63,8);
            return 92+.7*rough-21*Peak(x,22,16)-19*Peak(x,83,19);
        }
        static void Pixel(byte[] pixels,int i,double n,double alpha) {
            byte level=(byte)Math.Max(0,Math.Min(255,n));
            pixels[i]=pixels[i+1]=pixels[i+2]=level;
            pixels[i+3]=(byte)(255*Sat(alpha));
        }
        static BitmapSource Bitmap(int w,int h,byte[] data) {
            var src=BitmapSource.Create(w*S,h*S,96*S,96*S,PixelFormats.Bgra32,null,data,4*w*S);
            src.Freeze();
            return src;
        }
        public static BitmapSource Art(bool ball,int amount) {
            int w=ball?104:302,h=ball?104:72;
            var data=new byte[w*h*S*S*4];
            for(int i=0;i<w*S;i++) {
                double x=(i+.5)/S;
                double u=ball?(x-7)*3.3:x;
                double[] ridges=ball ? new[]{Bank(x,0),Bank(x,1),Bank(x,2)} :
                    new[]{Ridge(u,0),Ridge(u,1),Ridge(u,2)};
                for(int j=0;j<h*S;j++) {
                    double y=(j+.5)/S, v=y;
                    double grain=Noise(i,j);
                    double r=Math.Sqrt((x-52)*(x-52)+(y-52)*(y-52));
                    if(ball && r>52) continue;
                    double alpha=ball?Sat((47.2-r)*3):1;
                    double n=248+(grain-.5)*9+(Wash(x*.18,y*.38)-.5)*5;
                    if (ball && y<37) {
                        double sky=Sat((36-y)/11);
                        double moon=Sat((7.4-Math.Sqrt((x-62)*(x-62)+(y-23.5)*(y-23.5)))*2);
                        double cloud=Wash(x*.066,y*.37)*.55+Wash(x*.11,y*.71)*.2+.25;
                        n-=sky*(1-moon)*cloud*(29+19*Wash(x*.11,y*.09));
                        n+=moon*5;
                    }
                    if(ball && y>61) {
                        for(int k=0;k<3;k++) {
                            double d=y-ridges[k];
                            if(d< -1.2) continue;
                            double wash=Sat((d+.45+grain*.5)*1.7)*Math.Exp(-Math.Max(0,d)/(3.3+1.4*k));
                            double fissures=.47+.37*Wash((x+y*.26)*.64,y*.14)+.16*grain;
                            n-=(91+82*k)*wash*fissures*Sat((y-61)/5);
                        }
                        double fog=Sat(1-Math.Abs(y-80)/3)*Sat(1-Math.Abs(x-52)/23);
                        n=n*(1-.76*fog)+248*.76*fog;
                        if(y>80 && y<90) n-=21*Wash(x*.19,y*1.75);
                    } else if (!ball) {
                        for(int k=0;k<3;k++) {
                            double d=v-ridges[k];
                            if (d< -2) continue;
                            double strength=Sat((d+1.3+grain)/2.4)*Math.Exp(-Math.Max(0,d)/(13+2*k));
                            double rock=.42+.36*Wash((u+.35*v)/5,v/17)+.16*Wash(u*1.1,v*.26)+.12*grain;
                            double edge=Sat((x-86)/64);
                            n-=(55+k*55)*strength*rock*edge;
                        }
                    }
                    if(ball && r>34) {
                        // Broad inky first contact, tapering into individual bristle tracks.
                        double a=(Math.Atan2(y-52,x-52)+Math.PI*2+.84)%(2*Math.PI);
                        double t=a/(2*Math.PI);
                        double core=43+.62*Math.Sin(a*3)+.31*Math.Sin(a*7)+.35*Wash(a*9,1);
                        double b=r-core;
                        double width=1.18+3.25*Math.Pow(1-t,.72)+.58*Math.Sin(a*2.5)+.9*(Wash(11*a,21)-.5);
                        double radius=Math.Abs(b)+.56*(grain-.5)+.7*(Wash(30*a,b*2)-.5);
                        double ink=Sat((width-radius)*1.45+.45);
                        if (b>width && radius<width+2) ink+=.55*Sat((Wash(5*a,4*b)-.54)*4);
                        double hair=Wash(a*4,b*3.6);
                        double dry=Sat((t-.44)*1.9)*Sat((hair-.36)*3.8);
                        ink=Sat(ink*(1-.88*dry));
                        double load=t<=amount/100.0?1:.17;
                        double black=8+18*grain+19*hair+22*t;
                        n=n*(1-ink*load)+black*ink*load;
                        alpha=Math.Max(alpha,ink);
                        if (Math.Abs(b+width+1.45)<.32 && t<.77) n*=1-.42*load;
                    }
                    if(!ball) n=n*Sat((72-v)/13)+249*(1-Sat((72-v)/13));
                    Pixel(data,4*(j*w*S+i),n,alpha);
                }
            }
            var scene=new DrawingVisual();
            using(var dc=scene.RenderOpen()) {
                dc.DrawImage(Bitmap(w,h,data),new Rect(0,0,w,h));
                if(!ball) {
                    Bird(dc,169,17,5);
                    Bird(dc,180,12,3.4);
                    Bird(dc,183,19,2.5);
                    var rng=new Random(976);
                    for(int i=0;i<19;i++) {
                        double x=262+rng.NextDouble()*39;
                        Pine(dc,x,Ridge(x,2)+3,3+rng.NextDouble()*9,rng);
                    }
                } else {
                    dc.PushClip(new EllipseGeometry(new Point(52,52),41.5,41.5));
                    Landscape(dc);
                    dc.Pop();
                    var rng=new Random(88);
                    for (int j=0;j<42;j++) {
                        double a=-1.2+.81*rng.NextDouble()+(j%3==0?Math.PI:0);
                        double rad=46+5*rng.NextDouble(),size=.15+Math.Pow(rng.NextDouble(),3)*1.4;
                        dc.DrawEllipse(Brushes.Black,null,new Point(52+Math.Cos(a)*rad,52+Math.Sin(a)*rad),size,size*.81);
                    }
                }
            }
            var bitmap=new RenderTargetBitmap(w*S,h*S,96*S,96*S,PixelFormats.Pbgra32);
            bitmap.Render(scene);
            bitmap.Freeze();
            return bitmap;
        }
        static void Landscape(DrawingContext dc) {
            Bird(dc,62,29,3.8);
            Bird(dc,70,25.5,2.65);
            Bird(dc,75,28.5,1.85);
            var pine=new Random(654);
            for(int i=0;i<16;i++) {
                double x=i<8?23+pine.NextDouble()*14:71+pine.NextDouble()*12;
                Pine(dc,x,Bank(x,2)+1.6,2+pine.NextDouble()*5,pine);
            }
        }
        static void Bird(DrawingContext dc,double x,double y,double scale) {
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(scale,scale));
            dc.DrawGeometry(Brushes.Black,null,Geometry.Parse("M-1,-.36 Q-.4,-.4 0,.1 Q.38,-.65 1,-.64 Q.44,-.51 0,.35 Q-.48,-.21 -1,-.36 Z"));
            dc.Pop(); dc.Pop();
        }
        static void Pine(DrawingContext dc,double x,double y,double height,Random rng) {
            dc.PushOpacity(.45+rng.NextDouble()*.35);
            dc.DrawLine(new Pen(Brushes.Black,.55),new Point(x,y),new Point(x-.7,y-height));
            for(int i=1;i<18;i++) {
                double f=i/18.0;
                double dx=height*.26*(rng.NextDouble()-.5)*2*f;
                dc.DrawEllipse(Brushes.Black,null,new Point(x-.7+dx,y-height+f*height*.79),.4+rng.NextDouble()*.75,.32+rng.NextDouble()*.38);
            }
            dc.Pop();
        }
    }
}
