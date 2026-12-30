using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Markup;
using static Art;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Study:Window {
    const string ink="202952",muted="647296",blue="3E5ED8",light="EAF0FF",edge="DEE5F5",white="FFFFFF",warn="AB5326";
    Data activeData;
    Data data {
        get=>activeData;
        set{activeData=value;Learning.Bind(value?.CustomExams);}
    }
    public Grid root=new Grid();
    Grid body;
    int page;
    string subject="数学",mode=Ai.Modes[0],reported="",filter="";
    Profile verified;
    CancellationTokenSource pending;
    Lesson current;
    string draft="",error="";
    static readonly string[] labels={"今天","提问与练习","学习计划","知识笔记","学习记录","设置","考试","随便聊聊","个人记忆","首次设置","数据切换 · 本地","切换学习方向","复习与分析","学习工具","开发者模式"};
    public Study(Data d){
        data=d;Title=Lang.Get("deepseek伴学 · 测试版");
        foreach(var c in data.Chats.Where(x=>x.Closing&&x.Attempts==0&&!x.Unscored))c.Closing=false;
        Width=Math.Min(1136,SystemParameters.WorkArea.Width);Height=Math.Min(784,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(886,SystemParameters.WorkArea.Width);MinHeight=Math.Min(580,SystemParameters.WorkArea.Height);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=14;Foreground=B(ink);
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        Background=B("F8FAFF");Content=root;
        SizeChanged+=(s,e)=>SetAppearance();
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(193)});
        root.ColumnDefinitions.Add(new ColumnDefinition());
        var calendarTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
        void RefreshCalendar(){
            if(lastDay!=today()&&pending==null&&!readingPane&&page!=5&&page!=6&&string.IsNullOrEmpty(draft)){
                Go(page==1?0:page);
            }
        }
        calendarTimer.Tick+=(s,e)=>{RefreshCalendar();BreakTick();};
        Activated+=(s,e)=>RefreshCalendar();
        calendarTimer.Start();
        answerTimer.Tick+=(s,e)=>FlushAnswers();
        ContentRendered+=StartupCheck;
        Closing+=(s,e)=>{updateStop.Cancel();FlushAnswers();StopVoice();calendarTimer.Stop();pending?.Cancel();};
        Go(0);
    }
    static readonly ControlTemplate template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Border Name='box' CornerRadius='11' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>
        <Grid><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Grid></Border>
        <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='#7295FF'/><Setter TargetName='box' Property='Opacity' Value='0.84'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='box' Property='Opacity' Value='0.65'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='box' Property='Opacity' Value='0.55'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate>");
    static T M<T>(T el,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement{el.Margin=new Thickness(l,t,r,b);return el;}
    static StackPanel Row(params UIElement[] es){var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=V.Center};foreach(var e in es)p.Children.Add(e);return p;}
    static StackPanel Col(params UIElement[] es){var p=new StackPanel();foreach(var e in es)p.Children.Add(e);return p;}
    static TextBlock T(string s,double n=14,string c=ink,bool bold=false)=>new TextBlock{Text=s,Foreground=B(c),FontSize=n*FontFactor,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,LineHeight=Math.Ceiling(n*1.55*FontFactor),VerticalAlignment=V.Center};
    static TextBlock Short(string s,double n=14,string c=ink,bool bold=false,double max=9999){
        var t=T((s??"").Replace('\n',' ').Replace('\r',' '),n,c,bold);t.TextWrapping=TextWrapping.NoWrap;t.TextTrimming=TextTrimming.CharacterEllipsis;t.MaxWidth=max;t.ToolTip=s;return t;
    }
    static Border Card(UIElement e,string bg=white,int pad=20,int radius=16,string stroke=edge)=>new Border{Child=e,Padding=new Thickness(pad),Background=B(bg),CornerRadius=new CornerRadius(radius),BorderBrush=B(stroke),BorderThickness=new Thickness(stroke==null?0:1)};
    static Button Btn(UIElement e,Action f,string bg="Transparent",int px=12,int py=8,string border=null,bool left=false){
        var b=new Button{Content=e,Template=template,Padding=new Thickness(px,py,px,py),Background=B(bg),BorderThickness=new Thickness(1),BorderBrush=B(border??bg),Cursor=Cursors.Hand,HorizontalContentAlignment=left?H.Stretch:H.Center,VerticalContentAlignment=V.Center};
        b.Click+=(s,a)=>f();return b;
    }
    static Button ActionBtn(string label,Action f,bool primary=true,int icon=-1){
        string color=primary?white:blue;
        var r=Row(T(label,14,color,true));
        if(icon>=0)r.Children.Add(M(Icon(icon,color,17),9));
        var b=Btn(r,f,primary?blue:white,16,9,primary?blue:edge);
        b.HorizontalAlignment=H.Left;return b;
    }
    static Viewbox FitRow(UIElement content)=>new Viewbox{
        Child=content,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=H.Left
    };
    static Grid Pair(UIElement left,UIElement right,double fixedWidth=0){
        var g=new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=fixedWidth==0?GridLength.Auto:new GridLength(fixedWidth)});
        g.Children.Add(left);g.Children.Add(right);Grid.SetColumn(right,1);return g;
    }
    static DockPanel Between(UIElement top,UIElement middle,UIElement bottom=null){
        var p=new DockPanel();DockPanel.SetDock(top,Dock.Top);p.Children.Add(top);
        if(bottom!=null){DockPanel.SetDock(bottom,Dock.Bottom);p.Children.Add(bottom);}
        p.Children.Add(middle);return p;
    }
    static ScrollViewer Scroll(UIElement e)=>new ScrollViewer{Content=e,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,PanningMode=PanningMode.VerticalOnly};
    static new Border Tag(string text,string bg=light,string fg=blue){
        var b=Card(T(text,12,fg,true),bg,0,7,null);b.Padding=new Thickness(9,4,9,4);b.HorizontalAlignment=H.Left;b.VerticalAlignment=V.Center;return b;
    }
    static void Menu(Button owner,IEnumerable<string> items,Action<string> pick,bool localize=false){
        var menu=new ContextMenu{Placement=PlacementMode.Bottom,PlacementTarget=owner,FontSize=14,FontFamily=new FontFamily("Microsoft YaHei UI")};
        foreach(var name in items){var item=new MenuItem{Header=localize?Lang.Get(name):name,Padding=new Thickness(9,6,18,6)};item.Click+=(s,e)=>pick(name);menu.Items.Add(item);}
        menu.IsOpen=true;
    }
    static Button Choose(string label,IEnumerable<string> items,Action<string> pick){
        Button b=null;b=Btn(Row(T(Lang.Get(label),14,ink,true),M(Icon(8,muted,16),11)),()=>Menu(b,items,pick,true),white,12,7,edge);return b;
    }
    void Save(){
        try{Store.Write(data);}catch{MessageBox.Show(Lang.Get("未能写入本地文件，请检查磁盘空间与写入权限。"),"deepseek伴学");}
    }
    DateTime lastDay;
    Func<DateTime> today=()=>Learning.BeijingNow().Date;
    void Go(int n){
        if(pending!=null)return;
        if(n!=5)versionPresses=0;
        if(n==14&&Lab.Current==null)n=5;
        FlushAnswers();
        LeaveReading();
        lastDay=today();
        int grade=Learning.GradeAt(data,lastDay);
        if(grade!=data.Grade){
            data.Grade=grade;
            if(!Learning.Subjects(grade).Contains(subject))subject=Learning.Subjects(grade)[0];
            current=null;filter="";error="";draft="";
        }
        if(data.Owner=="")n=10;
        else if(initial&&n!=5&&n!=8&&n!=10&&n!=11&&n!=14)n=9;
        if(n==1&&!Learning.Subjects(grade).Contains(subject))subject=Learning.Subjects(grade)[0];
        if(!initial&&n==9)n=0;
        if(n==6&&page!=6){paper=null;paperError="";}
        if(n==7&&current?.Social()!=true){
            current=data.Talk??new Lesson{Grade=data.Grade,Subject="随便聊聊",Mode="自由聊天"};
            current.Grade=data.Grade;draft=error="";
        }
        if(n==1&&(current==null||current.Grade!=data.Grade||current.Subject!=subject||current.Summary!=null))
            LoadSubject(subject);
        if(n!=page)filter="";
        page=n;Draw();
    }
    void LoadSubject(string sub){
        subject=sub;
        current=data.Current(sub).FirstOrDefault(x=>x.Summary==null)??new Lesson{Subject=sub,Grade=data.Grade,Mode=mode};
        mode=current.Mode;error=draft="";
    }
    void OpenSubject(string sub){
        if(pending!=null)return;
        if(current==null||current.Subject!=sub||current.Summary!=null||current.Grade!=data.Grade)LoadSubject(sub);
        Go(1);
    }
    // Fit the navigation before measuring the scroll extent. Keep scrolling for large text.
    sealed class NavigationScroll : ScrollViewer {
        public NavigationScroll(StackPanel items) {
            Content=items;
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            PanningMode=PanningMode.VerticalOnly;
        }
        protected override Size MeasureOverride(Size available) {
            var items=(StackPanel)Content;
            if(items.Children.Count>0) {
                double height=Math.Floor(available.Height/items.Children.Count);
                double gap=height<46?2:4;
                double padding=Math.Max(2,Math.Min(8,Math.Floor((height-gap-2-Math.Ceiling(15*1.55*FontFactor))/2)));
                foreach(Button item in items.Children) {
                    item.Padding=new Thickness(14,padding,14,padding);
                    item.Margin=new Thickness(0,0,0,gap);
                }
            }
            return base.MeasureOverride(available);
        }
    }
    void Draw(){
        SetAppearance();
        Title=Lang.Get(Lab.Current==null?"deepseek伴学 · 测试版":"deepseek伴学 · 开发者模式 · 临时数据");
        apiInput=null;loginInput=null;
        root.Children.Clear();
        var nav=Col();
        Button Nav(int i){
            bool on=page==i||i==5&&page==8;string color=on?blue:"4B597F";
            var b=Btn(Row(Icon(i<6?i:i==6?14:i==7?16:i==8?15:i==13?9:2,color),M(T(Lang.Get(labels[i]),Lang.Index==2?14:15,color,on),13)),()=>Go(i),on?"DCE6FF":"Transparent",14,8,null,true);
            b.IsEnabled=pending==null;return M(b,0,0,0,4);
        }
        if(initial&&data.Owner!="")nav.Children.Add(Nav(9));
        else if(!initial&&data.Owner!="")foreach(int i in new[]{0,1,6,12,13,2,3,4,7})nav.Children.Add(Nav(i));
        var now=today();
        var calendar=Row(M(Card(T(now.Day.ToString("00"),22,blue,true),white,7,12,edge),0,0,10),
            Col(T(now.ToString("dddd",Lang.Culture),16,ink,true),T(now.ToString(Lang.Index==2?"MMM yyyy":"yyyy年M月",Lang.Culture),12,muted)));
        var user=Btn(Col(Short(data.Owner==""?Lang.Get("新用户登入"):data.Owner,15,ink,true,123),T(Lang.Get("数据切换 · 本地"),12,blue)),()=>Go(10),white,12,9,edge,true);
        user.IsEnabled=pending==null;
        var bottom=Col(M(Card(null,"DAE3F8",0,0,null),6,0,6,13),M(user,0,0,0,6));
        if(data.Owner!="")bottom.Children.Add(Nav(5));
        if(Lab.Current!=null){
            var dev=Btn(Row(Icon(5,blue,18),M(T(Lang.Get("开发者模式"),14,blue,true),8)),()=>Go(14),light,9,9,edge,true);
            dev.IsEnabled=pending==null;bottom.Children.Add(dev);
        }
        ((Border)bottom.Children[0]).Height=1;
        var rail=Card(Between(M(calendar,10,23,0,27),new NavigationScroll(nav),bottom),"EFF3FF",0,0,null);
        rail.Padding=new Thickness(14,0,14,16);root.Children.Add(rail);
        var api=data.Api();
        bool ok=api!=null&&verified==api;
        string model=api==null?Lang.Get("未连接 API"):ok?reported:api.Model;
        var dot=Card(null,ok?"26B588":"E6A243",0,5,null);dot.Width=dot.Height=8;
        var status=Btn(Row(dot,M(Short((api==null?"":Lang.Get("模型")+"  ")+model,13,ink,false,190),8),M(Icon(6,muted,14),7)),()=>Go(5),white,11,7,edge);
        status.ToolTip=api==null?Lang.Get("点击检测连接"):api.Name+"  "+Lang.Get("·  配置模型")+" "+api.Model+(ok?"  "+Lang.Get("·  最近使用")+" "+reported:"  "+Lang.Get("·  尚未确认连接"));
        var grade=Btn(Row(Short(data.BaseGrade==0?Lang.Get("未选年级"):Lang.Get(Learning.NameOf(data.Grade)),13,blue,true,148),M(Icon(8,blue,14),6)),EditDirection,light,10,7);
        grade.ToolTip=Lang.Get("切换年级、考试项目或目标等级");
        var tools=Row(status);
        if(page!=11&&!(page==9&&data.BaseGrade==0))tools.Children.Add(M(grade,10));
        tools.IsEnabled=pending==null;
        if(data.Owner=="")tools.Visibility=Visibility.Collapsed;
        var heading=Row(T(Lang.Get(labels[page]),Lang.Index==2?20:23,ink,true));
        if(page==8)heading.Children.Add(M(ActionBtn(Lang.Get("返回设置"),()=>Go(5),false),14));
        if(Lab.Current==null&&data.DebugBook?.Active==true)
            heading.Children.Add(M(Btn(T(Lang.Get("调试记录中"),12,warn,true),()=>Go(5),white,7,4,edge),10));
        if(page==0)heading.Children.Add(M(Btn(T(Lang.Get("换插图"),12,muted),Gallery,"Transparent",9,4,edge),14,2));
        body=new Grid();
        var main=Between(M(Pair(FitRow(heading),tools),32,23,32,20),body);
        Grid.SetColumn(main,1);root.Children.Add(main);
        if(page==10){Accounts();return;}
        if(page==11){Direction();return;}
        if(page==14){DeveloperPanel();return;}
        if(page==12){ReviewHome();return;}if(page==13){ToolHome();return;}
        switch(page){case 0:Home();break;case 1:Classroom();break;case 2:case 3:case 4:Archive();break;case 5:Settings();break;case 6:Tests();break;case 7:Classroom();break;case 8:Personal();break;case 9:Setup();break;}
    }
    void ShowList(StackPanel p){body.Children.Add(Scroll(M(p,32,2,32,30)));}
    static Grid SubjectsGrid(int grade,Action<string> open){
        var panel=new UniformGrid{Columns=4};
        foreach(var sub in Learning.Subjects(grade)){
            var tile=Pair(Row(Book(sub),M(T(Lang.Get(sub),Lang.Get(sub).Length>6?12:sub.Length>3?13:16,ink,true),sub.Length>3?6:11)),Icon(6,"899AC1",16));
            var fit=new Viewbox{Child=tile,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=H.Left};
            var button=Btn(fit,()=>open(sub),white,13,16,edge,true);
            button.Height=73;
            button.SizeChanged+=(sender,args)=>{
                var width=button.ActualWidth-28;
                tile.Width=Math.Max(Math.Max(sub.Length>3?132:108,Lang.Get(sub).Length*8+63),width);
            };
            panel.Children.Add(M(button,6,5,6,5));
        }
        var g=new Grid();g.Children.Add(panel);return M(g,-6,0,-6);
    }
    bool Alternate=>data.HeroPose>=10;
    void ChooseImage(int id){
        data.Wallpaper="";cachedWall=null;data.UsePortrait=id>0;if(id>0)data.HeroPose=id;Save();Draw();
    }
    void Gallery(){
        body.Children.Clear();
        var block=Col(Pair(T(Lang.Get("选择首页插图"),19,ink,true),ActionBtn(Lang.Get("返回"),()=>Draw(),false,12)));
        block.Children.Add(M(WallControls(),0,12));
        if(!HasArt){ShowList(block);return;}
        void Group(string title,int first,int last,int cols,int h){
            block.Children.Add(M(T(title,14,muted,true),0,12,0,6));
            var panel=new UniformGrid{Columns=cols};
            for(int i=first;i<=last;i++){
                int id=i;bool selected=data.UsePortrait&&data.HeroPose==i;
                var tile=new Grid{Height=h};
                tile.Children.Add(new Viewbox{Child=Pose(id,h),StretchDirection=StretchDirection.DownOnly});
                if(selected){
                    var mark=Card(Icon(10,white,15),blue,4,12,null);
                    mark.VerticalAlignment=V.Top;mark.HorizontalAlignment=H.Right;tile.Children.Add(mark);
                }
                var choose=Btn(tile,()=>ChooseImage(id),selected?light:white,5,5,selected?blue:edge,true);
                choose.ToolTip=Lang.Get("使用第")+" "+id+" "+Lang.Get("张");panel.Children.Add(M(choose,4,4,4,4));
            }
            block.Children.Add(M(panel,-4,0,-4));
        }
        Group(Lang.Get("平涂"),1,9,5,102);
        Group(Lang.Get("全身立绘"),10,13,4,155);
        block.Children.Add(M(T(Lang.Get("点选一张即可保存。回到首页后，点击人物可以轮换同组插图。"),13,muted),0,10));
        var credit=new Expander{Header=Lang.Get("图片来源"),Margin=new Thickness(0,14,0,0),Foreground=B(muted)};
        credit.Content=T(Lang.Get("前 9 张为家庭自备。后 4 张为上善无形原角色，ZipZipPipe 二次设计，Small-tailqwq / dsh-deep-whale 提供上游素材，JAdpp 整理或改编。WebP 转 PNG，按 CC BY-NC-SA 4.0 使用。\nhttps://github.com/JAdpp/dsh-whale-galgame/blob/main/NOTICE.md\nhttps://creativecommons.org/licenses/by-nc-sa/4.0/"),12,muted);
        block.Children.Add(credit);
        ShowList(block);
    }
    void Home(){
        var p=Col();bool ready=data.Api()!=null;
        p.MaxWidth=1100;
        var active=data.Current().FirstOrDefault(x=>x.Summary==null);
        var last=data.Plans().FirstOrDefault();
        var hero=new Grid{Height=224,ClipToBounds=true};
        if(!Night)hero.Children.Add(Sky());
        var order=Alternate?new[]{10,11,12,13}:new[]{2,8,6,7,5,9,4,3,1};
        if(!order.Contains(data.HeroPose))data.HeroPose=2;
        var poseContainer=new Grid{HorizontalAlignment=H.Right,VerticalAlignment=V.Stretch,Cursor=Cursors.Hand,ToolTip=Lang.Get("点击换一张")};
        void ChangePose(){
            poseContainer.Children.Clear();
            bool full=data.HeroPose==3||data.HeroPose==4;
            var picture=Pose(data.HeroPose,Alternate?390:full?234:318);
            picture.VerticalAlignment=V.Top;
            var canvas=new Canvas{Width=318,Height=224,ClipToBounds=true,Background=Brushes.Transparent};
            Canvas.SetLeft(picture,(318-picture.Width)/2);
            Canvas.SetTop(picture,Alternate?4:full?-13:-20);
            canvas.Children.Add(picture);
            poseContainer.Children.Add(canvas);
        }
        ChangePose();
        poseContainer.IsHitTestVisible=HasArt;
        poseContainer.MouseLeftButtonUp+=(s,e)=>{data.HeroPose=order[(Array.IndexOf(order,data.HeroPose)+1)%order.Length];ChangePose();Save();};
        hero.Children.Add(poseContainer);
        string title=active!=null?Lang.Get("接着学")+Lang.Get(active.Subject):last!=null?Lang.Get("下一段 ·")+" "+Lang.Get(last.Subject):Lang.Get("今天先学哪一科？");
        string detail=active?.Closing==true?Lang.Get("这段对话已保存，还差一次整理。"):
            active!=null?Lang.Get("上次已作答")+" "+Lang.Get(active.Progress())+" "+Lang.Get("题"):last!=null?last.Summary.next.topic:
            ready?Lang.Get("选一科，或者直接把题目发过来。"):Lang.Get("第一次用，请先输入 API 密钥。");
        bool reviewFirst=!ready&&last!=null;
        if(reviewFirst){title=Lang.Get("继续学习");detail=Lang.Get(Learning.NameOf(data.Grade))+"  ·  "+data.Owner;}
        var lead=Col(
            T(title,Lang.Index==2?23:27,ink,true),
            M(Short(detail,15,"445986",false,264),0,5,0,20),
            ActionBtn(reviewFirst?Lang.Get("查看学习计划"):!ready?Lang.Get("设置密钥"):active!=null?Lang.Get("继续学习"):last!=null?Lang.Get("按计划开始"):Lang.Get("去提问"),()=>{
                if(reviewFirst)Go(2);
                else if(!ready)Go(5);
                else if(active!=null)OpenSubject(active.Subject);
                else if(last!=null)StartPlan(last);
                else OpenSubject(subject);
            },true,7));
        lead.MaxWidth=340;lead.VerticalAlignment=V.Center;lead.HorizontalAlignment=H.Left;hero.Children.Add(M(lead,30));
        if(!data.UsePortrait)ShowBoard(hero,lead);
        var banner=Card(hero,"EAF1FF",0,20,null);
        hero.SizeChanged+=(s,e)=>{hero.Clip=new RectangleGeometry(new Rect(hero.RenderSize),19,19);poseContainer.Margin=new Thickness(0,0,Math.Max(-24,hero.ActualWidth*.235-159),0);};
        p.Children.Add(banner);
        var projects=Learning.SelectedProjects(data);
        if(data.Grade>12&&projects.Count>1){
            p.Children.Add(M(Pair(T(Lang.Get("我的专精"),17,ink,true),Btn(T(Lang.Get("管理项目"),14,blue,true),EditDirection)),0,14,0,4));
            p.Children.Add(ProjectTabs(projects,data.Grade,id=>SaveDirection(id)));
        }
        p.Children.Add(M(T(data.Grade>12?Lang.Get("专项练习"):Lang.Get("科目"),18,ink,true),0,22,0,7));
        p.Children.Add(SubjectsGrid(data.Grade,OpenSubject));
        var left=Col(Row(Icon(2,blue),M(T(Lang.Get("学习计划"),17,ink,true),9)));
        left.Children.Add(M(Short(last?.Summary.next.topic??Lang.Get("还没有计划"),17,ink,true),0,18,0,5));
        left.Children.Add(T(last?.Summary.next.goal??Lang.Get("完成第一段练习后，这里会写下次要学的内容和原因。"),14,muted));
        left.Children.Add(M(ActionBtn(last==null?Lang.Get("查看计划"):Lang.Get("查看安排"),()=>Go(2),false,7),0,14));
        var right=Col(Row(Icon(3,blue),M(T(Lang.Get("学习进度"),17,ink,true),9)));
        var stats=new UniformGrid{Columns=2};
        int count=Learning.Subjects(data.Grade).Sum(x=>Learning.Notes(data,x).Count());
        void Stat(int number,string title){stats.Children.Add(Col(T(number.ToString(),27,blue,true),T(title,13,muted)));}
        Stat(data.Current().Count(c=>c.Summary!=null&&!c.FromPaper&&!c.Merged),Lang.Get("已完成段数"));Stat(count,Lang.Get("知识点"));
        right.Children.Add(M(stats,0,20,0,19));
        right.Children.Add(ActionBtn(Lang.Get("查看笔记"),()=>Go(3),false,7));
        var cards=new Grid();cards.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.5,GridUnitType.Star)});cards.ColumnDefinitions.Add(new ColumnDefinition());
        cards.Children.Add(Card(left));var rc=M(Card(right),16);Grid.SetColumn(rc,1);cards.Children.Add(rc);
        p.Children.Add(M(cards,0,21));ShowList(p);
    }
    static TextBox Field(string value,int limit=500){
        return new TextBox{Text=value??"",Padding=new Thickness(11,9,11,9),MaxLength=limit,FontSize=14,Background=B(white),Foreground=B(ink),BorderThickness=new Thickness(1),BorderBrush=B("C9D5ED"),VerticalContentAlignment=V.Center};
    }
    string serviceUrl=Environment.GetEnvironmentVariable("STUDY_API_URL");
    string serviceModel=Environment.GetEnvironmentVariable("STUDY_API_MODEL");
    string recentTest="";
    PasswordBox apiInput;
    void Settings(){
        if(Lab.Current?.Simulating==true){
            var demo=Col(VersionPanel(),M(Card(Pair(T(Lang.Get("教学请求正在使用模拟接口"),15,ink,true),ActionBtn(Lang.Get("开发者模式"),()=>Go(14),false))),0,14));
            AddSettingsPanels(demo);return;
        }
        Profile target;
        try{target=Ai.Target(data.Api(),serviceUrl,serviceModel);}
        catch(ArgumentException e){AddSettingsPanels(Col(VersionPanel(),Card(T(e.Message,14,warn))));return;}
        bool saved=target==data.Api();
        var box=new PasswordBox{MaxLength=2048,FontSize=16,Padding=new Thickness(12,11,12,11),
            BorderThickness=new Thickness(1),BorderBrush=B("C9D5ED"),Background=B(white),Foreground=B(ink)};
        apiInput=box;
        var holder=new Grid();
        var hint=M(T(Ai.Local(target.Url)?Lang.Get("本地服务可留空"):saved?Lang.Get("已保存密钥，输入新密钥可替换"):Lang.Get("粘贴 API 密钥"),14,"7886A7"),14);
        hint.IsHitTestVisible=false;
        holder.Children.Add(box);holder.Children.Add(hint);
        var result=T(saved&&verified==target?(recentTest==""?Lang.Get("最近一次连接成功"):recentTest):Lang.Get("等待检测"),14,muted);
        var detail=Short(Ai.Address(target).Host+"   ·   "+(verified==target?reported:target.Model),13,muted);
        Button run=null,cancel=null;
        run=ActionBtn(Lang.Get("检测连接"),()=>Connect(),true,10);
        cancel=ActionBtn(Lang.Get("取消"),()=>pending?.Cancel(),false);
        cancel.Visibility=Visibility.Collapsed;
        box.PasswordChanged+=(s,e)=>{
            hint.Visibility=box.Password.Length==0?Visibility.Visible:Visibility.Hidden;
            result.Text=Lang.Get("等待检测");result.Foreground=B(muted);
        };
        box.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Connect();}};
        async void Connect(){
            if(pending!=null)return;
            string value=box.Password.Trim();
            if(value==""&&!saved&&!Ai.Local(target.Url)){
                result.Text=Lang.Get("请先输入密钥。");result.Foreground=B(warn);box.Focus();return;
            }
            var next=new Profile{Name=target.Name,Url=target.Url,Model=target.Model,Key=value==""?target.Key:value};
            bool success=false;
            try{
                pending=new CancellationTokenSource();
                box.IsEnabled=run.IsEnabled=false;cancel.Visibility=Visibility.Visible;
                result.Foreground=B(blue);result.Text=Lang.Get("正在检测…");
                var reply=await ToolsAI.Use(data,"连接检测",new List<Turn>{new Turn("user",PromptBook.Text(data,"检测 · 连接"))},pending.Token,test:next);
                pending.Token.ThrowIfCancellationRequested();
                CommitEndpoint(next,reply.Model);
                recentTest=Lang.Get("连接成功，密钥已保存。");success=true;
            }catch(Exception ex){
                bool cancelled=pending?.IsCancellationRequested==true;
                if(!cancelled&&saved&&value=="")verified=null;
                result.Foreground=B(warn);
                result.Text=cancelled?Lang.Get("已取消检测。"):Ai.Explain(ex)+(saved&&value!=""?" "+Lang.Get("原密钥未更改。"):"");
            }finally{
                pending?.Dispose();pending=null;
                run.IsEnabled=box.IsEnabled=true;cancel.Visibility=Visibility.Collapsed;
                if(success)Draw();
            }
        }
        if(saved&&verified==target)result.Foreground=B("137557");
        var input=Col(Pair(T(Lang.Get("API 密钥"),17,ink,true),ActionBtn(Lang.Get("切换模型"),()=>{if(pending==null)ModelSettings(target,box.Password.Trim());},false)),M(holder,0,10,0,7),
            T(Ai.Local(target.Url)?Lang.Get("当前连接本地模型服务。"):Lang.Get("建议使用 DeepSeek API，兼容性更好。检测成功后自动加密保存。"),13,muted));
        var check=Col(Pair(T(Lang.Get("连接检测"),17,ink,true),Row(run,M(cancel,8))),M(detail,0,6,0,12),result);
        var panel=Col(VersionPanel());
        var divider=Card(null,edge,0,0,null);divider.Height=1;
        panel.Children.Add(M(Card(Col(input,M(divider,0,13,0,12),check)),0,14));
        var strengths=new[]{"低","高","最高","跟随接口"};
        var values=new[]{"low","high","max","auto"};
        int pos=Math.Max(0,Array.IndexOf(values,data.Effort));
        Button effort=null;effort=Choose(strengths[pos],strengths,x=>{
            if(pending!=null)return;
            data.Effort=values[Array.IndexOf(strengths,x)];Save();
            ((TextBlock)((StackPanel)effort.Content).Children[0]).Text=Lang.Get(x);
        });
        panel.Children.Add(M(Card(Pair(Col(T(Lang.Get("思考强度"),17,ink,true),M(T(Lang.Get("默认低。兼容接口不支持该参数时可选「跟随接口」。"),13,muted),0,7)),effort)),0,16));
        if(initial){
            var back=ActionBtn(data.BaseGrade==0?Lang.Get("选择初始年级"):Lang.Get("返回基础测评"),()=>Go(9),true,7);
            panel.Children.Add(M(back,0,15));
        }
        AddSettingsPanels(panel);
    }
    void AddSettingsPanels(StackPanel panel){
        panel.Children.Insert(1,M(LibraryPanel(),0,14));
        panel.Children.Insert(0,M(LanguagePanel(),0,0,0,14));
        if(initial&&Lab.Current==null&&data.BaseGrade!=0){
            panel.Children.Insert(0,WelcomeSteps(data.Api()==null?3:4));
            var back=panel.Children.OfType<Button>().LastOrDefault();
            if(back!=null&&data.Api()!=null){panel.Children.Remove(back);panel.Children.Insert(1,M(back,0,0,0,12));}
        }
        if(data.DebugBook?.Active==true&&Lab.Current==null)
            panel.Children.Add(M(Card(Pair(T(Lang.Get("此档案正在记录模型请求，仅本次运行有效。"),14,warn,true),
                ActionBtn(Lang.Get("停止并清空"),()=>{data.DebugBook=null;Draw();},false))),0,16));
        panel.Children.Add(M(PreferencePanel(),0,16));
        panel.Children.Add(M(ExtraSettings(),0,16));
        panel.Children.Add(M(VoicePanel(),0,16));
        if(Lab.Current==null)panel.Children.Add(M(StoragePanel(),0,16));
        panel.MaxWidth=760;
        ShowList(panel);
    }
}
