using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SquareBreath;

// One continuous premultiplied-alpha bitmap. Only the four non-overlapping
// edge regions are updated; every pixel uses the same perimeter coordinates.
internal sealed class OceanRaster
{
    private const int Samples = 4096;
    private readonly int w, h, band;
    private readonly double scale, width;
    private readonly double cornerRadius, arcRadius, halfArc, horizontalLength, verticalLength, perimeter;
    private readonly double[] arcDistances = new double[Samples];
    private readonly int[] colors;
    private readonly double[] depths, radialCore, radialHalo;
    private readonly Region[] regions;
    public WriteableBitmap Bitmap { get; }
    private sealed class Region
    {
        public readonly Int32Rect Rect;
        public readonly int[] Map, Pixels;
        public Region(Int32Rect rect) { Rect = rect; Map = new int[rect.Width*rect.Height]; Pixels = new int[Map.Length]; }
    }
    public OceanRaster(int w, int h, double scale, double width)
    {
        this.w=w; this.h=h; this.scale=scale; this.width=width;
        band=Math.Min(Math.Min(w,h)/2-1, (int)Math.Ceiling(width*1.9*scale)+2);
        // Use a rounded distance field spanning the entire glow, rather than
        // selecting a new perpendicular axis abruptly across a 45° corner join.
        cornerRadius=band;
        arcRadius=Math.Max(1,cornerRadius-width*0.45*scale);
        halfArc=arcRadius*Math.PI/4;
        horizontalLength=Math.Max(1,w-1-2*cornerRadius)+2*halfArc;
        verticalLength=Math.Max(1,h-1-2*cornerRadius)+2*halfArc;
        perimeter=2*(horizontalLength+verticalLength);
        for(int i=0;i<Samples;i++) arcDistances[i]=ArcDistance(4.0*i/Samples);
        colors=new int[Samples*band];
        depths=new double[band]; radialCore=new double[band]; radialHalo=new double[band];
        for(int d=0;d<band;d++)
        {
            depths[d]=(d+0.5)/scale;
            double radial=depths[d]-width*0.45;
            radialCore[d]=Gaussian(radial/5.5); radialHalo[d]=Gaussian(radial/15);
        }
        Bitmap=new WriteableBitmap(w,h,96*scale,96*scale,PixelFormats.Pbgra32,null);
        regions=new[] { new Region(new Int32Rect(0,0,w,band)), new Region(new Int32Rect(0,h-band,w,band)),
            new Region(new Int32Rect(0,band,band,h-2*band)), new Region(new Int32Rect(w-band,band,band,h-2*band)) };
        foreach(var r in regions)
        {
            for(int y=0;y<r.Rect.Height;y++)
            for(int x=0;x<r.Rect.Width;x++)
            {
                int px=r.Rect.X+x, py=r.Rect.Y+y;
                double p,depth;
                Project(px,py,out p,out depth);
                int d=(int)Math.Round(Math.Clamp(depth,0,band-1));
                int sample=(int)Math.Round(p*Samples/4)&(Samples-1);
                r.Map[y*r.Rect.Width+x]=sample*band+Math.Min(d,band-1);
            }
        }
    }
    private double ArcDistance(double p)
    {
        p=(p+4)%4;
        int side=(int)p;
        return side switch
        {
            0=>(p-side)*horizontalLength,
            1=>horizontalLength+(p-side)*verticalLength,
            2=>horizontalLength+verticalLength+(p-side)*horizontalLength,
            _=>2*horizontalLength+verticalLength+(p-side)*verticalLength
        };
    }
    private void Project(int x,int y,out double p,out double depth)
    {
        double r=cornerRadius;
        bool left=x<r,right=x>w-1-r,top=y<r,bottom=y>h-1-r;
        if((left||right)&&(top||bottom))
        {
            int corner=top?(left?0:1):(right?2:3);
            double cx=left?r:w-1-r,cy=top?r:h-1-r;
            double dx=x-cx,dy=y-cy;
            depth=r-Math.Sqrt(dx*dx+dy*dy);
            double middle=-3*Math.PI/4+corner*Math.PI/2;
            double offset=Math.Atan2(dy,dx)-middle;
            double next=(corner&1)==0?horizontalLength:verticalLength;
            double previous=(corner&1)==0?verticalLength:horizontalLength;
            p=corner+offset*arcRadius/(offset>=0?next:previous);
            return;
        }
        if(top) { depth=y; p=(halfArc+x-r)/horizontalLength; }
        else if(right) { depth=w-1-x; p=1+(halfArc+y-r)/verticalLength; }
        else if(bottom) { depth=h-1-y; p=2+(halfArc+w-1-r-x)/horizontalLength; }
        else { depth=x; p=3+(halfArc+h-1-r-y)/verticalLength; }
    }
    private static double Clamp(double x) => Math.Clamp(x,0,1);
    private static double Smooth(double x) { x=Clamp(x); return x*x*(3-2*x); }
    private static double Gaussian(double x) => Math.Exp(-x*x);
    public void Render(double time,double position,double presence,double ambientStrength,double waveStrength)
    {
        double phase=position%1;
        double light=(int)position switch {0=>0.62+phase*0.38,1=>1,2=>1-phase*0.38,_=>0.62};
        ambientStrength=Clamp(ambientStrength); waveStrength=Clamp(waveStrength);
        double headArc=ArcDistance(position);
        for(int i=0;i<Samples;i++)
        {
            double p=4.0*i/Samples;
            double water=0.55*Math.Sin(p*Math.PI*4-time*0.55)+0.30*Math.Sin(p*Math.PI*10+time*0.32)+0.15*Math.Sin(p*Math.PI*18-time*0.22);
            double delta=(position-p+6)%4-2; // positive means behind the head
            double wake=Gaussian(delta/(delta>=0?0.36:0.06))*presence;
            double bulge=Gaussian(delta/0.115)*presence;
            // Physical arc distance stays continuous even where the side length
            // changes. The dot and its halo therefore never split at corners.
            double headDistance=(headArc-arcDistances[i]+perimeter*1.5)%perimeter-perimeter/2;
            headDistance/=scale;
            double core=Gaussian(headDistance/10)*presence;
            double halo=Gaussian(headDistance/25)*presence;
            double ambientWidth=width*(0.78+0.12*water);
            double waveWidth=width*(0.60+0.42*wake+0.70*bulge+0.08*water);
            double ambientPower=(0.44+0.08*water)*ambientStrength;
            double wakePower=0.76*wake*light*waveStrength;
            int offset=i*band;
            for(int d=0;d<band;d++)
            {
                double depth=depths[d];
                double ambient=ambientPower*Smooth(1-depth/ambientWidth);
                double wave=wakePower*Smooth(1-depth/waveWidth);
                // The bright pearl rides the leading crest. Its intensity stays
                // visible through every phase even as the wake lights and dims.
                double point=waveStrength*(0.55*core*radialCore[d]+0.17*halo*radialHalo[d]);
                point=Clamp(point);
                // Source-over, explicitly premultiplied for the WPF transparent surface.
                double a=ambient, r=75*ambient, g=144*ambient, b=170*ambient;
                double keep=1-wave;
                r=r*keep+130*wave; g=g*keep+204*wave; b=b*keep+212*wave; a=a*keep+wave;
                keep=1-point;
                r=r*keep+224*point; g=g*keep+249*point; b=b*keep+250*point; a=a*keep+point;
                colors[offset+d]=((int)(a*255+0.5)<<24)|((int)(r+0.5)<<16)|((int)(g+0.5)<<8)|(int)(b+0.5);
            }
        }
        foreach(var region in regions)
        {
            for(int i=0;i<region.Map.Length;i++) region.Pixels[i]=colors[region.Map[i]];
            Bitmap.WritePixels(region.Rect,region.Pixels,region.Rect.Width*4,0);
        }
    }
    private uint Pixel(int x,int y)
    {
        var pixel=new int[1]; Bitmap.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0); return unchecked((uint)pixel[0]);
    }
    public static bool SelfTest()
    {
        var r=new OceanRaster(800,450,1,52);
        r.Render(1,0.5,1,0.95,1);
        if(r.Pixel(400,225)!=0) return false;
        // The entire ambient top edge stays visible, with no gaps, and
        // the eye-following point is brighter than distant water.
        for(int x=0;x<800;x++) if((r.Pixel(x,2)>>24)==0) return false;
        if((r.Pixel(400,23)>>24)<175 || (r.Pixel(650,23)>>24)>150) return false;
        // Sample across every corner bisector as the head arrives, crosses,
        // and departs. Adjacent pixels must not split into separate bands.
        for(int c=0;c<4;c++)
        for(int step=-2;step<=2;step++)
        {
            r.Render(1,(c+4+step*0.006)%4,1,0.95,1);
            for(int d=12;d<80;d+=3)
            {
                int x=(c==0||c==3)?d:799-d;
                int y=(c==0||c==1)?d:449-d;
                int a=(int)(r.Pixel(x-1,y)>>24),b=(int)(r.Pixel(x+1,y)>>24);
                if(Math.Abs(a-b)>48) return false;
            }
        }
        return true;
    }
}
