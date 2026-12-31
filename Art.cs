using System.Windows.Media.Imaging;
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Globalization;
using System.Collections.Generic;
static class Art {
    public static bool Night;
    public static double FontFactor=1;
    static readonly Dictionary<string,string> DarkColors=new Dictionary<string,string>{
        {"FFFFFF","18233B"},{"F8FAFF","101A2E"},{"EFF3FF","141F37"},{"EAF0FF","243859"},{"EAF1FF","243859"},
        {"E9EEFC","101B32"},{"DEE5F5","354765"},{"DCE6FF","293E68"},{"DAE3F8","354765"},{"F4F7FE","202F4B"},
        {"202952","EFF4FF"},{"647296","B0BED7"},{"4B597F","BDCAE4"},{"3E5ED8","809FFF"},
        {"DBE8FF","324875"},{"C9D5ED","435573"},{"F2F6FF","253650"},{"E4ECFC","354765"},{"AB5326","F49864"},
        {"FFF3E7","513428"},{"FFF1E0","523C26"},{"E6F7F2","183C3B"},{"354875","D3DFFF"},{"314FA7","BED2FF"},
        {"405EAC","B8C9FF"},{"3C5DAF","B4CCFF"},{"EAFAF4","234C45"},{"FFF4E2","503323"},{"126548","84DCC2"},
        {"1A7465","84DCC2"},{"147B6D","80D9BB"},{"F8FBFF","293C5B"},{"FFF0DB","513C26"},{"A55B19","FFBC7B"}
    };
    static Dictionary<string,Brush> cache=new Dictionary<string,Brush>();
    public static Brush B(string hex){
        if(hex==null)return null;
        if(hex=="Transparent")return Brushes.Transparent;
        if(Night&&DarkColors.TryGetValue(hex,out string dark))hex=dark;
        if(!cache.ContainsKey(hex)){
            var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex.StartsWith("#")?hex:"#"+hex);
            b.Freeze();cache[hex]=b;
        }
        return cache[hex];
    }
    public static Pen PenOf(string stroke,double w){
        if(stroke==null)return null;
        var p=new Pen(B(stroke),w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        return p;
    }
    public static void Path(DrawingContext d,string geo,string fill,string line=null,double w=2){
        d.DrawGeometry(B(fill),PenOf(line,w),Geometry.Parse(geo));
    }
    static void Dot(DrawingContext d,double x,double y,double rx,double ry,string f,string edge=null,double w=2){
        d.DrawEllipse(B(f),PenOf(edge,w),new Point(x,y),rx,ry);
    }
    static void Star(DrawingContext d,double x,double y,double size,string col){
        d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(size/10,size/10));
        Path(d,"M0 -11 Q1 -2 9 0 Q1 1 0 11 Q-1 2 -9 0 Q-1 -1 0 -11Z",col);
        d.Pop();d.Pop();
    }
    public static readonly bool HasArt=Array.IndexOf(typeof(Art).Assembly.GetManifestResourceNames(),"pose1.png")>=0;
    static readonly Dictionary<int,BitmapImage> portraits=new Dictionary<int,BitmapImage>();
    static BitmapImage Source(int n) {
        if(!portraits.ContainsKey(n)){
            var bitmap=new BitmapImage();
            using(var file=typeof(Art).Assembly.GetManifestResourceStream("pose"+n+".png")){
                bitmap.BeginInit();bitmap.StreamSource=file;bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth=800;bitmap.EndInit();bitmap.Freeze();
            }
            portraits[n]=bitmap;
        }
        return portraits[n];
    }
    public static Image Pose(int n,double height){
        if(!HasArt){
            var book=Book("语文");book.Width=book.Height=height*0.5;
            book.Margin=new Thickness(0,height*.15,0,0);
            return book;
        }
        var img=Source(n);
        var view=new Image{Source=img,Width=height*img.PixelWidth/img.PixelHeight,Height=height,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center};
        RenderOptions.SetBitmapScalingMode(view,BitmapScalingMode.HighQuality);
        return view;
    }
    public static Border Avatar(double size,bool alternate=false){
        if(!HasArt)return new Border{Child=Icon(3,"335FD8",size*.62),CornerRadius=new CornerRadius(size*.5),Width=size,Height=size,Background=B("D7E6FF")};
        var brush=new ImageBrush(Source(alternate?10:2)){Viewbox=alternate?new Rect(.28,0,.445,.248):new Rect(.17,.06,.55,.55),ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,Stretch=Stretch.Fill};
        var face=new Border{Background=brush,CornerRadius=new CornerRadius(size*.5)};
        RenderOptions.SetBitmapScalingMode(face,BitmapScalingMode.HighQuality);
        return new Border{Child=face,Background=B("D7E6FF"),Width=size,Height=size,CornerRadius=new CornerRadius(size*.5)};
    }
    public static Image Sky(){
        var g=new DrawingGroup();
        using(var d=g.Open()){
            d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(237,243,255),Color.FromRgb(191,212,255),0),null,new Rect(0,0,850,230));
            Dot(d,650,148,135,135,"63FFFFFF");
            Dot(d,650,148,153,153,null,"A3FFFFFF",1.4);
            Path(d,"M100 230 C280 228 364 161 534 194 S737 197 850 121 V230Z","66FFFFFF");
            Path(d,"M296 230 C455 181 531 233 672 203 Q789 176 850 161 V230Z","709CBFFF");
            Path(d,"M350 230 C534 148 722 279 850 184 V230Z","7080A5FB");
            var dash=PenOf("829FEF",1.5);dash.DashStyle=new DashStyle(new double[]{3,4},0);
            d.DrawGeometry(null,dash,Geometry.Parse("M323 178 C458 197 448 90 396 106 C349 124 420 180 481 84"));
            Path(d,"M443 66 L521 40 L491 93 L476 74 L462 85 L463 72 Z","FFFFFF","7395EC",1.4);
            Path(d,"M463 72 L521 40 L473 68 L462 85Z","91AEFF");
            Path(d,"M473 68 L491 93",null,"7395EC",1.3);
            Star(d,546,96,11,"FFE0A0");Star(d,388,52,6,"7393E8");Star(d,782,47,10,"FFFFFF");
            Star(d,809,70,5,"FFF2BE");Star(d,479,148,8,"FFFFFF");Star(d,738,91,6,"FFCD76");
            Dot(d,780,131,6,6,null,"AAFFFFFF",2);Dot(d,373,83,3,3,"FFFFFF");Dot(d,412,191,4,4,"FFFFFF");
        }
        g.ClipGeometry=new RectangleGeometry(new Rect(0,0,850,230));g.Freeze();
        return new Image{Source=new DrawingImage(g),Stretch=Stretch.Fill,IsHitTestVisible=false};
    }
    static readonly string[] icons={
        "M3 10 L12 2.8 21 10 V20 Q21 21 19 21 H15 V14 H9 V21 H5 Q3 21 3 19Z",
        "M20.8 12 Q20.8 20 12 20 Q9 20 7 19 L3 21 4.3 16.5 Q2.7 14 3 11 Q3 3.5 12 3.5 Q21 3.5 20.8 12Z M8 11 H8.3 M12 11 H12.3 M16 11 H16.3",
        "M4 5 H20 V21 H4Z M8 3 V7 M16 3 V7 M4 10 H20 M9 15 L11 17 15 13",
        "M12 6 Q8 3 2 4 V19 Q7 18 12 21 Q16 18 22 19 V4 Q16 3 12 6 V21",
        "M3 11 A9 9 0 1 1 5 18 M3 6 V11 H8 M12 7 V12 L15 14",
        "M12 9 A3 3 0 1 1 11.99 9 M9 4 L10 2 H14 L15 4 18 5 20 5 22 9 20 11 V13 L22 15 20 19 17 19 15 20 14 22 H10 L9 20 6 19 4 19 2 15 4 13 V11 L2 9 4 5 6 5Z",
        "M9 5 L16 12 9 19","M4 12 H20 M14 6 L20 12 14 18","M6 9 L12 15 18 9",
        "M12 4 V20 M4 12 H20","M4 12 L10 18 20 6","M3 11 L21 3 15 21 11 13Z M11 13 L21 3",
        "M20 12 H4 M10 6 L4 12 10 18","M4 7 H20 M7 7 V21 H17 V7 M10 4 H14 M10 11 V17 M14 11 V17",
        "M6 5 H18 Q20 5 20 7 V17 Q20 19 18 19 H6 Q4 19 4 17 V7 Q4 5 6 5Z M8 9 H9 M8 13 H12 M15 9 H16 M15 13 H16",
        "M12 2 Q13 11 22 12 Q13 13 12 22 Q11 13 2 12 Q11 11 12 2Z",
        "M3 6 H16 M3 12 H21 M3 18 H13",
        "M5 5 L19 19 M19 5 L5 19",
        "M3 9 H7 L12 5 V19 L7 15 H3 Z M16 9 Q19 12 16 15 M19 5 Q25 12 19 19",
        "M9 6 A3 3 0 0 1 15 6 V12 A3 3 0 0 1 9 12 Z M5 11 A7 7 0 0 0 19 11 M12 18 V21 M8 21 H16",
        "M4 14 V12 A8 8 0 1 1 20 12 V14 M4 13 H8 V20 H5 Q3 20 3 18 V15 Q3 13 4 13 M20 13 H16 V20 H19 Q21 20 21 18 V15 Q21 13 20 13",
        "M3 10 V14 M7 6 V18 M12 3 V21 M17 7 V17 M21 10 V14",
        "M4 20 L5 15 L17 3 L21 7 L9 19 Z M14 6 L18 10 M13 20 H21",
        "M3 7 L12 3 L21 7 L12 11 Z M3 12 L12 16 L21 12 M3 17 L12 21 L21 17"};
    public static Image Icon(int i,string color,double size=21){
        var g=new DrawingGroup();using(var d=g.Open()){
            d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
            Path(d,icons[i],null,color,1.9);
        }
        g.Freeze();return new Image{Source=new DrawingImage(g),Width=size,Height=size};
    }
    public static Image Book(string sub){
        var g=new DrawingGroup();using(var d=g.Open()){
            d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,48,48));
            if(Learning.MathSubject(Learning.HigherMath,sub)){
                d.PushTransform(new RotateTransform(-10,24,24));
                d.DrawRoundedRectangle(B("4C89E4"),null,new Rect(7,3,34,42),7,7);
                d.DrawRoundedRectangle(B("CEE6FF"),null,new Rect(12,8,24,10),3,3);
                for(int i=0;i<6;i++)Dot(d,16+8*(i%3),25+(i/3)*9,2.6,2.6,i==5?"FFDE6C":"FFFFFF");
                d.Pop();
            }else if(sub=="语文"){
                Path(d,"M2 10 Q14 7 24 14 Q35 7 46 10 V40 Q35 37 24 43 Q14 37 2 40Z","ED7456");
                Path(d,"M5 6 Q14 4 24 10 Q34 4 43 6 V36 Q34 34 24 40 Q14 34 5 36Z","FFAB85");
                Path(d,"M24 11 V39 M10 14 L18 16 M10 21 L18 23 M30 16 L38 14 M30 23 L38 21",null,"FFF5E7",2.6);
            }else if(sub=="英语"){
                d.DrawRoundedRectangle(B("946BE1"),null,new Rect(2,6,44,31),10,10);
                Path(d,"M10 35 V45 L23 35","946BE1");
                d.DrawText(new FormattedText("Aa",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Semibold"),22,Brushes.White,1),new Point(10,5));
            }else if(sub=="科学"||sub=="化学"){
                Path(d,"M17 5 H31 M19 6 V19 L7 37 Q4 43 11 43 H37 Q44 43 41 37 L29 19 V6",null,"249E88",4);
                Path(d,"M16 26 Q22 23 28 26 L36 39 H12Z","58C8A0");
                Dot(d,22,31,2,2,"FFFFFF");Dot(d,28,36,1.5,1.5,"FFFFFF");Dot(d,37,12,3,3,"65CEAE");
            }else{
                string c=sub=="历史"?"E4993E":sub=="生物"?"43AD74":sub=="物理"?"528ADD":sub=="地理"?"389FBB":"DE758D";
                d.DrawRoundedRectangle(B(c),null,new Rect(4,4,40,40),13,13);
                d.DrawText(new FormattedText(sub.Substring(0,1),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),23,Brushes.White,1),new Point(12,8));
            }
        }
        return new Image{Source=new DrawingImage(g),Width=39,Height=39};
    }
}
