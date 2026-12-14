using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class Cel : Image {
    public bool raw;public Raster raster;
    public System.Windows.Media.Media3D.Vector3D direction;
    RenderTargetBitmap input;
    WriteableBitmap output;
    int[] pixels, colors;
    public Cel(){Stretch=Stretch.Fill; IsHitTestVisible=false;HorizontalAlignment=HorizontalAlignment.Center;}
    static int Lum(int p){return (((p>>16)&255)*3+((p>>8)&255)*5+(p&255))>>3;}
    static int Ink(int p){return (int)((uint)p>>24);}
    static int Paint(int r,int g,int b){return unchecked((int)0xff000000)|(Math.Min(255,r)<<16)|(Math.Min(255,g)<<8)|Math.Min(255,b);}
    public void Release(){if(input!=null){Source=null;input=null;output=null;colors=pixels=null;}}
    public void Draw(FrameworkElement source){
        int w=(int)Math.Round(source.ActualWidth),h=(int)Math.Round(source.ActualHeight);
        if(w<4||h<4)return;
        double scale=Math.Min(1,560.0/h);w=(int)Math.Round(w*scale);h=(int)Math.Round(h*scale);
        if(input==null||input.PixelWidth!=w||input.PixelHeight!=h){
            input=new RenderTargetBitmap(w,h,96*scale,96*scale,PixelFormats.Pbgra32);
            output=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);Source=output;
            pixels=new int[w*h];colors=new int[w*h];
        }
        if(raster!=null)raster.Draw(pixels,w,h,(System.Windows.Media.Media3D.OrthographicCamera)((Viewport3D)source).Camera,direction);else{input.Clear();input.Render(source);input.CopyPixels(pixels,w*4,0);}
        if(raw){output.WritePixels(new Int32Rect(0,0,w,h),pixels,w*4,0);return;}int end=pixels.Length-w-1;
        for(int i=w+1;i<end;i++){
            int p=pixels[i],a=Ink(p),left=pixels[i-1],right=pixels[i+1],up=pixels[i-w],down=pixels[i+w];
            int min=Math.Min(Math.Min(Ink(left),Ink(right)),Math.Min(Ink(up),Ink(down)));
            if(a<115){
                int edge=Math.Max(Math.Max(Ink(left),Ink(right)),Math.Max(Ink(up),Ink(down)));
                colors[i]=edge>165?unchecked((int)0xd3313b62):0;continue;
            }
            int r=((p>>16)&255)*255/a,g=((p>>8)&255)*255/a,b=(p&255)*255/a;
            int l=(3*r+5*g+b)>>3;
            if(b>=r-2&&b-g<51&&l>108){
                int band=l<159?0:l<187?1:l<210?2:l<227?3:l<241?4:5;
                int shade=band==0?128:band==1?163:band==2?184:band==3?205:band==4?224:242;
                int cool=Math.Min(16,Math.Max(0,b-g-9));
                r=shade-cool/2;g=shade+(band<3?5:1);b=shade+(band<3?38:band==3?31:20);
            }else if(r>g+6&&l>160&&Math.Abs(g-b)<19){
                r=l>215?255:243;g=l>215?234:199;b=l>215?231:211;
            }else{r=Math.Max(15,(r*11-154)/10);g=Math.Max(19,(g*11-154)/10);b=Math.Max(29,(b*11-99)/10);}
            if(min<115){r=(r*2+61)/3;g=(g*2+73)/3;b=(b*2+115)/3;}
            else if(l>100){
                int peak=Math.Max(Math.Max(Lum(left),Lum(right)),Math.Max(Lum(up),Lum(down)));
                if(peak-l>46){r=r*72/100;g=g*74/100;b=b*81/100;}
                else if(l-Lum(up)>36&&l>211){r+=12;g+=14;b+=20;}
            }
            colors[i]=Paint(r,g,b);
        }
        output.WritePixels(new Int32Rect(0,0,w,h),colors,w*4,0);
    }
}
