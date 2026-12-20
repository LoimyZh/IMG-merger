using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.Xml.Serialization;

public class Settings {
    public double Left=9, Right=6.5, Top=8, Bottom=14, Lift=1.5, Size=10;
    public string Paper="#FFFFFF", Font="龙藏体 · 随笔";
    public int Line=0, Weight=1, Ink=0;
    public bool Mirror=true, Guide, Date, Repeat, Png;
}
public class Photo {
    public string FileName, Caption="";
    public int Turns;
    public double Zoom=1, X, Y;
    public bool Fill, Multi;
    public DateTime Taken;
    public override string ToString(){return Path.GetFileName(FileName);}
    public void Reset(){ Zoom=1; X=Y=0; }
}
public class Source {
    public BitmapSource Pixels;
    public int Orientation=1;
    static object Query(BitmapMetadata meta, string key){
        try {return meta==null?null:meta.GetQuery(key);} catch {return null;}
    }
    public static DateTime ReadDate(BitmapFrame frame){
        try {
            var meta=frame.Metadata as BitmapMetadata;
            DateTime d;
            if(meta!=null && DateTime.TryParse(meta.DateTaken,out d))return d;
        } catch {}
        return DateTime.MinValue;
    }
    public static DateTime SortDate(Photo p){
        if(p.Taken!=DateTime.MinValue)return p.Taken;
        try {
            using(var f=File.OpenRead(p.FileName)){
                p.Taken=ReadDate(BitmapFrame.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None));
            }
        }catch{}
        return p.Taken==DateTime.MinValue?File.GetLastWriteTime(p.FileName):p.Taken;
    }
    public Source(Photo p){
        using(var f=File.OpenRead(p.FileName)){
            var frame=BitmapFrame.Create(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            p.Taken=ReadDate(frame);
            try {
                var m=frame.Metadata as BitmapMetadata;
                Orientation=Convert.ToInt32(Query(m,"/app1/ifd/{ushort=274}")??Query(m,"/ifd/{ushort=274}")??1);
            } catch {}
            Pixels=frame;
            Pixels.Freeze();
        }
    }
}
public static class Print {
    public const int W=1748,H=1181;
    public static Rect Box(Settings s,int n){
        double x=W/148.0,y=H/100.0;
        return new Rect(Math.Round((74*n+(s.Mirror&&n==1?s.Right:s.Left))*x),Math.Round(s.Top*y),
            Math.Round((74-s.Right)*x)-Math.Round(s.Left*x),Math.Round((100-s.Bottom)*y)-Math.Round(s.Top*y));
    }
    // Work in output pixels. Normalize EXIF orientation before rotating landscape shots.
    public static Matrix Pose(Source src,Photo p,Rect box,out Vector travel){
        double w=src.Pixels.PixelWidth,h=src.Pixels.PixelHeight;
        int o=src.Orientation;
        Matrix m=Matrix.Identity;
        m.Translate(-w/2,-h/2);
        if(o==2||o==4||o==5||o==7)m.Scale(-1,1);
        int exif=o==3||o==4?2:o==5||o==8?3:o==6||o==7?1:0;
        int turns=exif+((exif%2==0?w>h:h>w)?1:0)+p.Turns;
        m.Rotate(90*turns);
        if(turns%2!=0){double t=w;w=h;h=t;}
        double scale=(p.Fill?Math.Max(box.Width/w,box.Height/h):Math.Min(box.Width/w,box.Height/h))*p.Zoom;
        travel=new Vector(Math.Abs(w*scale-box.Width)/2,Math.Abs(h*scale-box.Height)/2);
        m.Scale(scale,scale);
        m.Translate(box.X+box.Width/2+p.X*travel.X,box.Y+box.Height/2+p.Y*travel.Y);
        return m;
    }
    public static readonly string[] Hand={"龙藏体 · 随笔","马善政 · 毛笔","志莽行书 · 行草","霞鹜文楷","流江毛笔草体","站酷快乐体","站酷庆科黄油体","站酷小薇体"};
    public static FontFamily Family(string name){
        int i=Array.IndexOf(Hand,name);
        if(i<0){string uri;if(Library.Names.TryGetValue(name,out uri))return new FontFamily(uri);
            if(name.StartsWith("导入 · "))throw new Exception("请重新导入模板使用的字体："+name);
            return new FontFamily(name);}
        string family=new[]{"Long Cang","Ma Shan Zheng","Zhi Mang Xing","LXGW WenKai","Liu Jian Mao Cao","ZCOOL KuaiLe","ZCOOL QingKe HuangYou","站酷小薇体"}[i];
        return new FontFamily(new Uri("pack://application:,,,/"),"./fonts/#"+family);
    }
    public static FormattedText Typeset(Settings s,Photo p,double width){
        string label=p.Caption.Trim().Replace("\r\n","\n").Replace('\r','\n');
        if(!p.Multi)label=label.Replace("\n"," ");
        if(s.Date && p.Taken!=DateTime.MinValue)
            label=(p.Taken.ToString("yyyy.MM.dd")+(p.Multi?"\n":"   ")+label).Trim();
        if(label.Length==0)return null;
        var ft=new FormattedText(label,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
            new Typeface(Family(s.Font),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),s.Size*300/72,Brushes.DimGray,1.0);
        ft.TextAlignment=TextAlignment.Center;
        ft.Trimming=TextTrimming.None;
        ft.MaxTextWidth=p.Multi?Math.Max(width,s.Size*300/72*1.1):Math.Max(width,ft.WidthIncludingTrailingWhitespace+2);
        return ft;
    }
    static void CutMarks(DrawingContext d,Settings s){
        var ink=new[]{new SolidColorBrush(Color.FromRgb(65,65,65)),Brushes.Black,Brushes.Gray,Brushes.DarkGray}[s.Ink];
        int width=2*(s.Weight+1);
        Action<int,int> stroke=(y,h)=>d.DrawRectangle(ink,null,new Rect((W-width)/2,y,width,h));
        switch(s.Line){
            case 0: for(int y=0;y<H;y+=52)stroke(y,Math.Min(30,H-y));break;
            case 1: stroke(0,H);break;
            case 2: for(int y=width;y<H;y+=20)d.DrawEllipse(ink,null,new Point(W/2,y),width/2.0,width/2.0);break;
            default: stroke(0,71);stroke(H-71,71);if(s.Line==4)stroke(H/2-24,48);break;
        }
    }
    public static BitmapSource Page(Settings s,Photo[] photos,Func<Photo,Source> load){
        var visual=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
        using(var d=visual.RenderOpen()){
            d.PushTransform(new ScaleTransform(96.0/300,96.0/300));
            d.DrawRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString(s.Paper)),null,new Rect(0,0,W,H));
            for(int n=0;n<2;n++){
                var p=photos[n];
                if(p==null)continue;
                Source src=load(p);
                if(src==null)continue;
                Rect box=Box(s,n);
                Vector travel;
                Matrix m=Pose(src,p,box,out travel);
                d.PushClip(new RectangleGeometry(box));
                d.PushTransform(new MatrixTransform(m));
                d.DrawImage(src.Pixels,new Rect(0,0,src.Pixels.PixelWidth,src.Pixels.PixelHeight));
                d.Pop();d.Pop();
                var ft=Typeset(s,p,box.Width);
                if(ft!=null && s.Bottom>0){
                    double space=H-box.Bottom;
                    double lift=Math.Min(space*0.30,s.Lift*H/100);
                    double k=Math.Min(1,Math.Min(box.Width/Math.Max(1,ft.Width),(space*0.88-2*lift)/ft.Height));
                    d.PushClip(new RectangleGeometry(new Rect(n*W/2,box.Bottom,W/2,H-box.Bottom)));
                    d.PushTransform(new TranslateTransform(box.X+box.Width/2-ft.MaxTextWidth*k/2,(H+box.Bottom-ft.Height*k)/2-lift));
                    d.PushTransform(new ScaleTransform(k,k));
                    d.DrawText(ft,new Point());d.Pop();d.Pop();d.Pop();
                }
            }
            if(s.Guide)CutMarks(d,s);
            d.Pop();
        }
        var target=new RenderTargetBitmap(W,H,300,300,PixelFormats.Pbgra32);
        target.Render(visual);target.Freeze();return target;
    }
    public static void Save(BitmapSource page,string path,bool png){
        BitmapEncoder enc=png?(BitmapEncoder)new PngBitmapEncoder():new JpegBitmapEncoder{QualityLevel=98};
        enc.Frames.Add(BitmapFrame.Create(page));
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write)){
            try{enc.Save(f);}catch{f.Close();File.Delete(path);throw;}
        }
    }
}





