using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Art;

partial class Study {
    public const string MathHint=@" 数学式可单独放在 $...$ 中，用 \frac{a}{b}、\sqrt{x}、x^2。作图时另起行写 [图:函数 a b c] 表示 y=ax²+bx+c，或 [图:三角形 a b c] 三边、[图:矩形 a b]、[图:圆 r]，参数均为具体数字。";
    static FrameworkElement Formula(string code,int size=19,int depth=0){
        var row=Row();
        code=code.Replace(@"\times","×").Replace(@"\div","÷").Replace(@"\pi","π").Replace(@"\cdot","·").Replace(@"\leq","≤").Replace(@"\geq","≥").Replace(@"\pm","±");
        TextBlock Number(string s){
            var t=Latin(s,size,ink);t.FontFamily=new FontFamily("Cambria Math, Microsoft YaHei UI");
            t.HorizontalAlignment=HorizontalAlignment.Center;return t;
        }
        int pos=0;
        string Argument(){
            if(pos>=code.Length)return "";
            if(code[pos]!='{')return code[pos++].ToString();
            int start=++pos,n=1;
            while(pos<code.Length&&n>0){
                char c=code[pos++];if(c=='{')n++;if(c=='}')n--;
            }
            return code.Substring(start,pos-start-(n==0?1:0));
        }
        FrameworkElement Child(int decrease){
            var e=Formula(Argument(),Math.Max(12,size-decrease),depth+1);e.HorizontalAlignment=HorizontalAlignment.Center;return e;
        }
        if(depth>5)return Number(code);
        var plain="";
        void Flush(){if(plain!=""){row.Children.Add(Number(plain));plain="";}}
        while(pos<code.Length){
            if(code.IndexOf(@"\frac",pos,StringComparison.Ordinal)==pos){
                Flush();pos+=5;
                row.Children.Add(M(Col(Child(2),new Border{Height=1.3,Background=B(ink),MinWidth=18},Child(2)),3,0,3));
            }else if(code.IndexOf(@"\sqrt",pos,StringComparison.Ordinal)==pos||code[pos]=='√'){
                Flush();pos+=code[pos]=='√'?1:5;row.Children.Add(Number("√"));
                row.Children.Add(new Border{Child=Child(1),BorderThickness=new Thickness(0,1,0,0),BorderBrush=B(ink),VerticalAlignment=VerticalAlignment.Center});
            }else if(code[pos]=='^'||code[pos]=='_'){
                Flush();bool up=code[pos++]=='^';row.Children.Add(M(Child(5),0,up?0:10,1,up?10:0));
            }else plain+=code[pos++];
        }
        Flush();return row;
    }
    static FrameworkElement Plot(string expression){
        var parts=Regex.Split(expression.Trim(),@"[\s,，]+");
        string kind=parts[0];double[] nums=parts.Skip(1).Select(x=>double.Parse(x,CultureInfo.InvariantCulture)).ToArray();
        if(nums.Any(x=>double.IsNaN(x)||Math.Abs(x)>10000||(kind!="函数"&&x<0.01)))throw new FormatException();
        var canvas=new Canvas{Width=440,Height=270,Background=B("F8FAFF"),ClipToBounds=true};
        void Line(double x,double y,double xx,double yy,string color="DCE6FB",double pen=1){
            canvas.Children.Add(new Line{X1=x,Y1=y,X2=xx,Y2=yy,Stroke=B(color),StrokeThickness=pen});
        }
        void Label(string text,double x,double y){
            var t=T(text,13,ink);Canvas.SetLeft(t,x);Canvas.SetTop(t,y);canvas.Children.Add(t);
        }
        void Triangle(Point a,Point b,Point c){
            canvas.Children.Add(new Polygon{Points=new PointCollection{a,b,c},Stroke=B(blue),StrokeThickness=2,Fill=B("DDEBFF")});
        }
        if(kind=="函数"&&nums.Length==3){
            double a=nums[0],b=nums[1],c=nums[2];
            for(int n=-10;n<=10;n++)Line(220+20*n,15,220+20*n,255);
            for(int n=-6;n<=6;n++)Line(20,135+20*n,420,135+20*n);
            Line(10,135,430,135,muted);Line(220,6,220,264,muted);
            Label("x",425,136);Label("y",226,1);Label("0",206,135);
            foreach(int i in new[]{-8,-4,4,8})Label(i.ToString(),215+20*i,135);
            foreach(int i in new[]{-4,4})Label(i.ToString(),197,125-20*i);
            var plot=new Polyline{Stroke=B(blue),StrokeThickness=2.4};
            for(int i=-500;i<=500;i++){
                double x=i/50d,y=(a*x+b)*x+c;
                plot.Points.Add(new Point(220+x*20,135-20*Math.Max(-20,Math.Min(20,y))));
            }
            canvas.Children.Add(plot);
            string Num(double n)=>n>=0?" + "+n:" − "+(-n);
            Label("y = "+a+"x²"+Num(b)+"x"+Num(c),14,6);
        }else if(kind=="圆"&&nums.Length==1){
            var el=new Ellipse{Width=204,Height=204,Stroke=B(blue),StrokeThickness=2,Fill=B(light)};
            Canvas.SetLeft(el,118);Canvas.SetTop(el,33);canvas.Children.Add(el);
            Line(220,135,322,135,blue,2);Label("O",204,126);Label("r = "+nums[0],233,108);
        }else if(kind=="矩形"&&nums.Length==2){
            double scale=Math.Min(320/nums[0],185/nums[1]),x=nums[0]*scale,y=nums[1]*scale;
            var rect=new Rectangle{Width=x,Height=y,Stroke=B(blue),StrokeThickness=2,Fill=B(light)};
            Canvas.SetLeft(rect,220-x/2);Canvas.SetTop(rect,135-y/2);canvas.Children.Add(rect);
            Label(parts[1],205,139+y/2);Label(parts[2],226+x/2,120);
        }else if(kind=="三角形"&&nums.Length==3){
            Array.Sort(nums);double a=nums[2],b=nums[1],c=nums[0];
            if(b+c<=a)throw new FormatException();
            double u=(a*a+c*c-b*b)/(2*a),v=Math.Sqrt(Math.Max(0,c*c-u*u)),k=Math.Min(330/a,190/v);
            double left=220-a*k/2,top=135+v*k/2;
            Triangle(new Point(left,top),new Point(left+a*k,top),new Point(left+u*k,top-v*k));
            Label(a.ToString(),212,top+4);Label(b.ToString(),left+(a+u)*k/2+7,top-v*k/2-17);Label(c.ToString(),left+u*k/2-29,top-v*k/2-17);
        }else throw new FormatException();
        return new Viewbox{Child=canvas,MaxHeight=270,StretchDirection=StretchDirection.DownOnly};
    }
    static void AddMath(StackPanel p,string text){
        var math=Regex.Matches(text,@"\$([^$\r\n]{1,230})\$|\[图[:：]([^\]\n]{1,90})\]");
        foreach(Match m in math.Cast<Match>().Take(8)){
            try{
                if(m.Groups[2].Success)p.Children.Add(M(Card(Plot(m.Groups[2].Value),"F8FAFF",10),0,2,0,9));
                else p.Children.Add(M(Card(new ScrollViewer{Content=Formula(m.Groups[1].Value),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled},white,10),0,2,0,9));
            }catch(FormatException){}catch(OverflowException){}
        }
    }
    void MathBoard(){
        Modal(Lang.Get("公式与作图"),s=>{
            var input=Field(@"\frac{1}{2} + \frac{1}{4} = \frac{3}{4}",220);
            var view=Col();
            void Render(){
                view.Children.Clear();
                string code=input.Text.Trim().Trim('$');
                try{
                    if(Regex.IsMatch(code,"^(函数|三角形|圆|矩形)"))view.Children.Add(Plot(code));
                    else view.Children.Add(ScrollFormula(code));
                    s.Note.Text="";
                }catch(Exception){s.Note.Text=Lang.Get("请按示例输入数字，并检查是否能组成图形。");}
            }
            var samples=new WrapPanel();
            foreach(var example in new[]{(Lang.Get("分数"),input.Text),(Lang.Get("方程"),@"x^2 + 2x + 1 = 0"),(Lang.Get("根式"),@"\sqrt{a^2+b^2}"),("三角形","三角形 3 4 5"),("圆","圆 5"),("矩形","矩形 6 4"),(Lang.Get("一次函数"),"函数 0 1 2"),(Lang.Get("二次函数"),"函数 1 0 -3")})
                samples.Children.Add(M(ActionBtn(Lang.Get(example.Item1),()=>{input.Text=example.Item2;Render();},false),0,0,6,6));
            s.Add(samples,T(Lang.Get("选择示例再改数字。函数按 a b c 绘制 y = ax² + bx + c，每格 1 单位。三角形填写三边长。"),14,muted),input,ActionBtn(Lang.Get("绘制"),Render),view);
            Render();
        },680);
    }
    static FrameworkElement ScrollFormula(string code)=>new ScrollViewer{Content=Formula(code,23),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
}
