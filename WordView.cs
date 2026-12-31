using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static Art;
using static Lang;

partial class Study {
    readonly Random wordRandom=new Random();
    WordRound openRound;
    string wordDraft="";
    WordStep draftStep;
    void ResetVocabulary(){openRound=null;wordDraft="";draftStep=null;}
    static Button WB(string label,Action click,bool primary=false)=>ActionBtn(Get(label),click,primary);
    static TextBlock CenterWord(string text,double size,string color=ink,bool bold=false){
        var t=T(text,size,color,bold);t.TextAlignment=TextAlignment.Center;return t;
    }
    static ProgressBar WordBar(int current,int total)=>new ProgressBar{Minimum=0,Maximum=Math.Max(total,1),Value=current,
        Height=6,BorderThickness=new Thickness(0),Background=B(edge),Foreground=B(blue),IsHitTestVisible=false};
    void Vocabulary(){
        if(data.WordGrade!=data.Grade){
            data.JapaneseWords=WordPlan.Japanese(data.Grade,"");
            data.WordGrade=data.Grade;
        }
        var p=WordPlan.Get(data,data.JapaneseWords);
        if(openRound!=null&&openRound==p.Round){
            if(openRound.End)WordReport(p);else WordPractice(p);
            return;
        }
        openRound=null;
        var book=p.Active(data);var words=book.Items;
        var seen=words.Count(w=>p.State(w).First!=""||p.State(w).Mastered);
        var fresh=p.NewWords(book);var review=words.Count(p.Ready);
        var all=p.Pool(data);
        var set=p.Today(book);
        var mastered=all.Where(w=>p.State(w).Mastered).ToList();
        var stars=all.Where(w=>p.State(w).Star).ToList();
        var misses=all.Where(w=>p.State(w).Weak&&!p.State(w).Mastered).OrderByDescending(w=>p.State(w).Misses).ToList();
        void Switch(bool ja){if(data.JapaneseWords==ja)return;data.JapaneseWords=ja;Save();Draw();}
        var header=Pair(FitRow(Row(WB("英语",()=>Switch(false),!p.Ja),M(WB("日语",()=>Switch(true),p.Ja),7))),
            FitRow(Row(WB("词库管理",()=>WordLibrary(p)),M(WB("练习设置",()=>WordSettings(p)),8))));
        var col=Col(header,M(WB("资源中心",()=>{resourcePage=p.Ja?2:1;Go(13);}),0,10));
        var select=Choose(book.Name,p.Available(data).Select(b=>b.Name),name=>{if(name!=p.Book){p.Book=name;p.Start=0;Save();Draw();}});
        select.HorizontalAlignment=HorizontalAlignment.Left;
        select.MaxWidth=300;
        var total=words.Count;
        var metrics=new UniformGrid{Columns=3};
        void Metric(string key,int n,string color){
            metrics.Children.Add(Col(T(n.ToString(),26,color,true),T(Get(key),13,muted)));
        }
        Metric("今日新词",set.Count(x=>p.State(x).First==""),blue);
        Metric("到期复习",review,"147B6D");
        Metric("尚未学习",fresh.Count,ink);
        var overview=Col(Pair(select,T(seen+" / "+total,15,blue,true)),M(WordBar(seen,total),0,14,0,9),metrics);
        var hero=Pair(overview,M(Pose(p.Ja?6:2,134),14,0,3,0));
        var start=WB("开始学习",()=>StartWords(p,set,"今日学习"),true);start.IsEnabled=set.Count>0;
        var resume=WB("继续练习",()=>{openRound=p.Round;Draw();},true);
        var actions=Wrap(start,WB("浏览词表",()=>BrowseWords(p,book.Name,words)));
        if(p.Round!=null){
            if(!p.Round.End)actions.Children.Insert(0,M(resume,0,0,8,6));
            else actions.Children.Add(WB("上次报告",()=>{openRound=p.Round;Draw();}));
        }
        var help=T(total==0?Get("先在课堂收词或选择其他词库。"):
            Format("每天 {0} 个新词，最多复习 {1} 个。预计还需 {2} 天。",p.Daily,p.Daily*p.Ratio,(int)Math.Ceiling(fresh.Count/(double)p.Daily)),13,muted);
        col.Children.Add(M(Card(Col(hero,M(help,0,8,0,13),actions),"F2F6FF",18),0,14,0,14));
        FrameworkElement Practice(string name,Func<IEnumerable<Lexeme>> group=null){
            var btn=WB(name,()=>StartWords(p,(group==null?words.OrderBy(_=>wordRandom.Next()).AsEnumerable():group()).Take(p.Daily),name));
            btn.IsEnabled=words.Count!=0;return btn;
        }
        var options=Wrap(Practice("自由练习"),Practice("跟写"),Practice("听写"),Practice("默写"),Practice("选义"),Practice("卡片"),
            Practice("随机复习",()=>words.Where(x=>p.State(x).First!="").OrderBy(_=>wordRandom.Next())));
        if(p.Ja){
            options.Children.Add(M(Practice("选词"),0,0,8,6));
            if(words.Any(x=>x.Form!=""))options.Children.Add(M(Practice("活用",()=>words.Where(x=>x.Form!="").OrderBy(_=>wordRandom.Next())),0,0,8,6));
        }
        col.Children.Add(Card(Col(T(Get("专项练习"),17,ink,true),M(options,0,12),T(Get("输入时不判分。确认后显示差异，按空格继续。"),13,muted)),white,16));
        Button ListButton(string text,List<Lexeme> list)=>ActionBtn(Get(text)+"  "+list.Count,()=>BrowseWords(p,text,list),false);
        var saved=Wrap(ListButton("错词",misses),ListButton("收藏",stars),ListButton("已掌握",mastered));
        saved.Children.Add(ListButton("课堂生词",p.Available(data).First(b=>b.Name=="课堂生词").Items));
        var history=p.History.Values;
        var todayKey=DailyGoal.Today;
        int tries=history.Sum(m=>m.Tries),hits=history.Sum(m=>m.Hits);
        col.Children.Add(M(Card(Col(Pair(T(Get("我的词汇"),17,ink,true),T(Format("今天已练 {0} 词",history.Count(x=>x.Practised==todayKey))+"    ·    "+Format("独立答对 {0} / {1}",hits,tries),13,muted)),M(saved,0,12)),white,16),0,14));
        ShowList(col);
    }
    void StartWords(WordPlan p,IEnumerable<Lexeme> source,string mode){
        var list=source.ToList();
        if(mode=="随机复习")mode="默写";
        bool need=mode=="听写"||(mode=="今日学习"||mode=="自由练习")&&p.Listen>0;
        bool audio=!need||WordAudioAvailable(p);
        if(!audio&&mode=="听写"){MessageBox.Show(this,Get("缺少语音。请在组件管理安装本地语音，或添加对应的系统语音。"));return;}
        if(!audio&&MessageBox.Show(this,Get("语音不可用。本轮跳过听写，改用文字练习吗？"),Get("听写"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        var r=WordRound.Start(p,list,mode,audio);
        if(r.Steps.Count==0){MessageBox.Show(this,Get("当前没有符合条件的词。"));return;}
        if((mode=="选义"||mode=="选词")&&p.Pool(data).Select(w=>mode=="选词"?w.Text:w.Meaning).Distinct().Count()<2){MessageBox.Show(this,Get("当前没有符合条件的词。"));return;}
        if(p.Round!=null&&!p.Round.End&&MessageBox.Show(this,Get("开始新一组会结束未完成的练习。已提交的记录将保留。"),Get("开始学习"),MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
        p.ReleaseUnfinished();ResetVocabulary();openRound=p.Round=r;Save();Draw();
    }
    void WordSettings(WordPlan p){
        Modal(Get("练习设置"),s=>{
            var daily=Field(p.Daily.ToString(),2);var ratio=Field(p.Ratio.ToString(),1);var start=Field((p.Start+1).ToString(),6);
            var copy=Field(p.Copy.ToString(),1);var listen=Field(p.Listen.ToString(),1);var recall=Field(p.Recall.ToString(),1);
            CheckBox Box(string key,bool value)=>new CheckBox{Content=T(Get(key)),IsChecked=value,VerticalContentAlignment=VerticalAlignment.Center};
            var auto=Box("自动朗读跟写和听写",p.Auto);var space=Box("空格也可确认单个英文单词",p.Space);
            var roman=Box("显示罗马音辅助",p.Roman);var strict=Box("区分英文大小写",p.Strict);
            s.Add(T(Get("新词数 / 复习倍数 / 起始序号"),16,blue,true),Row(daily,M(ratio,12),M(start,12)),
                T(Get("每日 1–60 词，复习倍数 1–3，起始序号仅影响新词。"),13,muted),
                T(Get("跟写 / 听写 / 默写次数"),16,blue,true),Row(copy,M(listen,12),M(recall,12)),
                T(Get("各 0–3 次，0 表示跳过。下一组生效。"),13,muted),auto);
            foreach(var f in new[]{daily,ratio,start,copy,listen,recall})f.Width=108;
            if(p.Ja)s.Add(roman);else s.Add(space,strict);
            s.Add(T(Get("回车或按钮确认，Ctrl+P 重播，Esc 提示，Tab 跳过。"),13,muted),WB("保存",()=>{
                if(!int.TryParse(daily.Text,out int n)||n<1||n>60||!int.TryParse(ratio.Text,out int r)||r<1||r>3||
                   !int.TryParse(start.Text,out int a)||a<1||a>Math.Max(1,p.Active(data).Items.Count)||
                   !int.TryParse(copy.Text,out int c)||!int.TryParse(listen.Text,out int l)||!int.TryParse(recall.Text,out int m)||
                   new[]{c,l,m}.Any(v=>v<0||v>3)||c+l+m==0){s.Note.Text=Get("请检查数量和范围。");return;}
                p.Daily=n;p.Ratio=r;p.Start=a-1;p.Copy=c;p.Listen=l;p.Recall=m;
                p.Auto=auto.IsChecked==true;p.Space=space.IsChecked==true;p.Roman=roman.IsChecked==true;p.Strict=strict.IsChecked==true;
                Save();s.Close();
            },true));
        },640,610);Draw();
    }
    void BrowseWords(WordPlan p,string title,List<Lexeme> words){
        List<Lexeme> selected=null;
        Modal(Get(title),s=>{
            var search=Field("",100);var panel=Col();var count=T("");int offset=0;
            Button prev=null,next=null,learn=null;
            var items=words;
            prev=WB("上一页",()=>{offset=Math.Max(0,offset-20);Render();});
            next=WB("下一页",()=>{offset+=20;Render();});
            learn=WB("练习本页",()=>{selected=items.Skip(offset).Take(20).ToList();s.Close();},true);
            void Render(){
                panel.Children.Clear();items=words.Where(w=>(w.Text+" "+w.Reading+" "+w.Meaning).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToList();
                prev.IsEnabled=offset>0;next.IsEnabled=offset+20<items.Count;learn.IsEnabled=items.Count>0;
                count.Text=items.Count==0?Get("当前没有符合条件的词。"):(offset+1)+"–"+Math.Min(offset+20,items.Count)+" / "+items.Count;
                foreach(var x in items.Skip(offset).Take(20)){
                    var m=p.State(x);
                    var left=Col(T(x.Text+"  "+(p.Ja?x.Reading:x.Ipa),17,ink,true),T(x.Meaning,14,muted),
                        T(Format("听写 {0}/{1} · 拼写 {2}/{3}",m.Heard,m.Listen,m.Spelled,m.Spelling)+(m.Due==""?"":"  ·  "+m.Due),12,blue));
                    var buttons=Row(WB(m.Star?"★":"☆",()=>{p.State(x,true).Star=!m.Star;Save();Render();}),
                        M(WB(m.Mastered?"恢复学习":"已掌握",()=>{var state=p.State(x,true);state.Mastered=!m.Mastered;if(!state.Mastered&&state.First!="")state.Due=Store.Now();Save();Render();}),5));
                    panel.Children.Add(M(Card(Pair(left,buttons),white,12),0,0,0,7));
                }
            }
            search.TextChanged+=(a,e)=>{offset=0;Render();};Render();
            var scroll=Scroll(panel);scroll.MaxHeight=410;
            s.Add(T(Get("搜索单词、假名或释义")),search,Pair(count,Wrap(prev,next,learn)),scroll);
        },710,770);
        if(selected!=null)StartWords(p,selected,"自由练习");else Draw();
    }
}
