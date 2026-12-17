using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SquareBreath;
internal sealed class OceanBorder : FrameworkElement
{
    private readonly Settings settings;
    private OceanRaster? raster;
    private int rasterW,rasterH;
    private double rasterScale,rasterWidth;
    private double time,position,presence;
    private double speedShownAt=-100;
    private FormattedText? speedText,speedHint;
    private static readonly Brush Panel=new SolidColorBrush(Color.FromArgb(224,18,31,40));
    private static readonly Brush Hint=new SolidColorBrush(Color.FromRgb(188,213,221));
    public OceanBorder(Settings settings) { this.settings=settings; IsHitTestVisible=false; }
    public void Frame(double t,double p,double visible) { time=t; position=p; presence=visible; InvalidateVisual(); }
    public void ShowSpeed(double seconds,double shownAt)
    {
        speedShownAt=shownAt;
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        speedText=new FormattedText($"{seconds:0.0} s per side",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Semibold"),17,Brushes.White,dpi);
        speedHint=new FormattedText("Home: reset speed",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Hint,dpi);
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if(ActualWidth<50||ActualHeight<50) return;
        double width=Math.Clamp(settings.WaveWidth,4,Math.Min(120,Math.Min(ActualWidth,ActualHeight)/4));
        double scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
        int w=(int)Math.Round(ActualWidth*scale), h=(int)Math.Round(ActualHeight*scale);
        if(raster is null||rasterW!=w||rasterH!=h||rasterScale!=scale||rasterWidth!=width)
        {
            raster=new OceanRaster(w,h,scale,width); rasterW=w; rasterH=h; rasterScale=scale; rasterWidth=width;
        }
        raster.Render(time,position,presence,settings.AmbientStrength,settings.WaveStrength);
        dc.DrawImage(raster.Bitmap,new Rect(0,0,ActualWidth,ActualHeight));
        double age=time-speedShownAt;
        if(age>=0&&age<2.4&&speedText is not null&&speedHint is not null)
        {
            double opacity=Math.Clamp((2.4-age)/0.38,0,1);
            double panelWidth=Math.Max(speedText.Width,speedHint.Width)+36;
            double panelHeight=speedText.Height+speedHint.Height+20;
            double x=(ActualWidth-panelWidth)/2,y=width*1.72+8;
            dc.PushOpacity(opacity);
            dc.DrawRoundedRectangle(Panel,null,new Rect(x,y,panelWidth,panelHeight),12,12);
            dc.DrawText(speedText,new Point((ActualWidth-speedText.Width)/2,y+7));
            dc.DrawText(speedHint,new Point((ActualWidth-speedHint.Width)/2,y+speedText.Height+10));
            dc.Pop();
        }
    }
}
