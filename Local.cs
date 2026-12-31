using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static partial class Store {
    static List<Data> users=new List<Data>();
    public static bool SameName(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    public static IEnumerable<string> Names()=>users.Select(x=>x.Owner).Where(x=>!string.IsNullOrEmpty(x));
    public static Data Login(Data current,string name,bool create){
        name=name.Trim().Normalize(NormalizationForm.FormKC);
        if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^[\p{L}\p{N}][\p{L}\p{N} _·-]{0,15}$"))
            throw new InvalidOperationException(Lang.Get("请输入 1 至 16 个字符，用汉字、字母或数字开头。"));
        var found=users.FirstOrDefault(x=>SameName(x.Owner,name));
        if(create&&found!=null)throw new InvalidOperationException(Lang.Get("这个名称已经使用，请从本地列表切换。"));
        if(current.Owner==""){
            if(!create)throw new InvalidOperationException(Lang.Get("请先为当前档案设置名称。"));
            var claimed=Json().Deserialize<Data>(Json().Serialize(current));
            claimed.Owner=name;
            if(File.Exists(FilePath))SaveData(claimed,Backup(Folder,"before-login"));else Write(claimed);
            return claimed;
        }
        if(!create&&found==null)throw new InvalidOperationException(Lang.Get("此用户不存在。"));
        Write(current);
        var next=found??new Data{Owner=name};
        if(create&&current.Api()!=null&&Lab.Current?.Simulating!=true){
            next.Profiles.Add(Json().Deserialize<Profile>(Json().Serialize(current.Api())));
            next.Active=0;
        }
        Write(next);
        return next;
    }
}

partial class Study {
    static readonly BitmapImage Board=LoadBoard();
    static BitmapImage LoadBoard(){
        using(var stream=typeof(Study).Assembly.GetManifestResourceStream("board.png")){
            if(stream==null)return null;
            var image=new BitmapImage();
            image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;
            image.EndInit();image.Freeze();return image;
        }
    }
    void ShowBoard(Grid hero,StackPanel lead){
        var custom=WallpaperImage();
        if(custom==null&&Board==null)return;
        hero.Children.Clear();
        hero.Height=284;
        hero.Background=new LinearGradientBrush(Color.FromRgb(8,29,78),Color.FromRgb(15,80,181),10);
        if(custom!=null)hero.Children.Add(new Border{Background=new ImageBrush(custom){Stretch=Stretch.UniformToFill}});
        else{
            var image=new ImageBrush(Board){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,Viewbox=new Rect(0,.055,1,.91)};
            var layer=new Border{Background=image,Margin=new Thickness(0,0,-12,0),IsHitTestVisible=false,
                HorizontalAlignment=HorizontalAlignment.Right,Width=hero.Height*Board.PixelWidth/(Board.PixelHeight*.91),
                OpacityMask=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(Colors.Transparent,0),new GradientStop(Colors.Black,.29)},0)};
            hero.Children.Add(layer);
        }
        hero.Children.Add(new Border{Background=new LinearGradientBrush(new GradientStopCollection{
            new GradientStop(Color.FromArgb(248,6,27,77),0),
            new GradientStop(Color.FromArgb(200,8,40,104),0.27),
            new GradientStop(Color.FromArgb(0,12,63,140),0.53)},0)});
        foreach(var text in lead.Children.OfType<TextBlock>())text.Foreground=Brushes.White;
        lead.MaxWidth=277;
        hero.Children.Add(M(lead,30));
    }
    void SwitchTo(string name,bool create){
        if(pending!=null)return;
        data=Store.Login(data,name,create);cachedWall=null;bankId=bankFilter="";settingsPage=resourcePage=0;
        current=null;paper=null;verified=null;reported=filter=draft=error=working=paperError=recentTest="";
        live=null;liveScroll=null;liveState=null;instant=false;
        mode=Ai.Modes[0];subject=examSubject=Learning.Subjects(data.Grade)[0];
        projectDraft.Clear();choice=0;confirming=false;special=false;examLength=0;
        Go(0);
    }
    TextBox loginInput;
    void Accounts(){
        bool claim=data.Owner==""&&(data.Api()!=null||data.BaseGrade!=0||data.Chats.Count>0||data.Papers.Count>0||data.Memories.Count>0||data.Talk!=null);
        var panel=Col();
        if(data.Owner==""&&!claim)panel.Children.Add(WelcomeSteps(1));
        if(data.Owner!=""){
            panel.Children.Add(M(T(Lang.Get("选择本地用户"),19,ink,true),0,0,0,12));
            foreach(string name in Store.Names()){
                bool mine=Store.SameName(data.Owner,name);
                panel.Children.Add(M(Card(Pair(Row(T(name,16,ink,true),M<FrameworkElement>(mine?Tag(Lang.Get("当前用户")):T(""),10)),
                    ActionBtn(mine?Lang.Get("返回学习"):Lang.Get("切换"),()=>{try{SwitchTo(name,false);}catch(Exception e){MessageBox.Show(this,e.Message,Lang.Get("切换失败"));}},!mine)),white,14),0,0,0,9));
            }
        }
        var entry=Field("",16);
        panel.Children.Insert(0,M(LanguagePanel(),0,0,0,12));
        loginInput=entry;
        var alert=T("",13,warn);
        void Login(){
            try{SwitchTo(entry.Text,true);}
            catch(Exception ex){alert.Text=ex.Message;}
        }
        entry.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&!e.ImeProcessedKey.Equals(Key.Enter)){e.Handled=true;Login();}};
        var form=Col(T(claim?Lang.Get("给原有档案设置名称"):Lang.Get("新用户登入"),21,ink,true),
            M(T(claim?Lang.Get("本机发现了旧档案。请输入原学习者的名称，保留已有的年级、试卷和记忆。"):Lang.Get("输入本地用户名称，无需密码。名称会随对话发送给模型，建议使用昵称。聊天时可以换称呼。"),14,muted),0,9,0,16),
            Pair(entry,M(ActionBtn(claim?Lang.Get("保留档案并登入"):Lang.Get("创建并登入"),Login),10)),alert,
            M(T(Lang.Get("本地档案分别保存学习进度和记忆。同一 Windows 账户可以切换并查看所有用户。")+(data.Api()!=null&&!claim?Lang.Get("新用户会沿用当前 API 配置，使用同一份额度。"):""),13,muted),0,11));
        panel.Children.Add(M(Card(form,white,24),0,10));
        panel.MaxWidth=740;ShowList(panel);
    }
}
