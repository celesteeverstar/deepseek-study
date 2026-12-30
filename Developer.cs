using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Threading;
using System.Threading.Tasks;
using static Art;
using H=System.Windows.HorizontalAlignment;

partial class Study {
    int versionPresses;
    static string VersionLabel=>Lang.Get("版本")+" "+typeof(Study).Assembly.GetName().Version.ToString(3);
    Action restoreSession;
    const string DeveloperName="天缘不死星";

    Border VersionPanel(){
        var hint=T("",12,muted);
        Button badge=null;
        badge=Btn(T(VersionLabel,14,blue,true),()=>{
            if(page!=5||pending!=null)return;
            if(Lab.Current!=null){Go(14);return;}
            ++versionPresses;
            if(versionPresses>=6){
                versionPresses=0;hint.Text="";
                WarnBeforeLab(badge);return;
            }
            if(versionPresses>=3)hint.Text=Lang.Get("再点")+" "+(6-versionPresses)+" "+Lang.Get("次查看调试说明");
        },white,14,7,edge);
        badge.ToolTip=Lang.Get("deepseek伴学 · 测试版");
        var identity=Row(Icon(3,blue,23),M(Col(T(Lang.Get("deepseek伴学 · 测试版"),16,ink,true),T(Lang.Get("开发者")+"  "+DeveloperName,13,muted)),12));
        const string repository="https://github.com/celesteeverstar/deepseek-study";
        const string feedback="3123074100@qq.com";
        var link=Btn(T(repository,13,blue,true),()=>{
            try{ System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(repository){UseShellExecute=true}); }
            catch{ MessageBox.Show(this,Lang.Get("无法打开浏览器，请在地址栏输入")+" "+repository); }
        },"Transparent",0,2);
        link.ToolTip=Lang.Get("在浏览器中打开项目主页");
        var mail=Btn(T(Lang.Get("反馈邮箱")+"  "+feedback,13,blue),()=>{
            try{ Clipboard.SetText(feedback);hint.Text=Lang.Get("邮箱已复制"); }
            catch{ MessageBox.Show(this,Lang.Get("复制失败，请手动记录")+" "+feedback); }
        },"Transparent",0,2);
        mail.ToolTip=Lang.Get("点击复制反馈邮箱");
        var contact=new WrapPanel();
        contact.Children.Add(M(link,0,0,18));contact.Children.Add(mail);
        return Card(Col(Pair(identity,Row(hint,M(badge,10))),M(contact,0,8),M(UpdatesRow(),0,9)),light,15,14,null);
    }
    void WarnBeforeLab(Button badge){
        var shade=new Grid{Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(145,9,18,40))};
        Grid.SetColumnSpan(shade,root.ColumnDefinitions.Count);
        var behind=root.Children.Cast<UIElement>().Where(x=>x.IsEnabled).ToArray();
        foreach(var element in behind)element.IsEnabled=false;
        void Dismiss(bool proceed){
            if(!root.Children.Contains(shade))return;
            root.Children.Remove(shade);
            foreach(var element in behind)element.IsEnabled=true;
            if(proceed)EnterLab();else badge.Focus();
        }
        var cancel=ActionBtn(Lang.Get("取消"),()=>Dismiss(false),false);
        var proceedButton=ActionBtn(Lang.Get("确认进入"),()=>Dismiss(true));
        var controls=Row(cancel,M(proceedButton,10));controls.HorizontalAlignment=H.Right;
        var notes=Col(
            M(T(Lang.Get("此模式仅供测试，模拟题目、评分和学习建议不能作为真实学习结果。"),15,warn,true),0,12),
            M(T(Lang.Get("程序会切换到独立的临时档案。原有学习记录和个人记忆不会被改动。退出调试或关闭程序后，临时数据将被清除。"),14,ink),0,12),
            M(T(Lang.Get("默认在本机模拟教学请求。切换到真实接口后，测试内容会发送到所选服务，可能产生费用。请勿输入真实个人信息。"),14,ink),0,10));
        var panel=Card(Between(T(Lang.Get("进入开发者模式？"),21,ink,true),Scroll(notes),M(controls,0,20)),white,24,18,edge);
        panel.MaxWidth=522;panel.MaxHeight=440;panel.Margin=new Thickness(20);
        panel.HorizontalAlignment=H.Stretch;panel.VerticalAlignment=VerticalAlignment.Center;
        shade.Children.Add(panel);
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(shade,System.Windows.Input.KeyboardNavigationMode.Cycle);
        shade.PreviewKeyDown+=(s,e)=>{
            if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;Dismiss(false);}
        };
        root.Children.Add(shade);cancel.Focus();
    }
    void ClearLabState(){
        StopVoice();LeaveReading();
        current=null;paper=null;cachedWall=null;verified=null;filter=draft=error=reported=paperError=working=recentTest="";
        mode=Ai.Modes[0];subject=examSubject=Learning.Subjects(data.Grade)[0];
        projectDraft.Clear();examLength=choice=reviewSection=activeMinutes=0;
        confirming=special=instant=false;reviewFilter="";live=null;liveScroll=null;liveState=null;
        serviceUrl=serviceModel=null;
    }
    void EnterLab(){
        if(Lab.Current!=null||pending!=null||page!=5)return;
        FlushAnswers();versionPresses=0;
        var original=data;debugOwner=original;var lesson=current;var exam=paper;var originalToday=today;
        string lastSubject=subject,lastMode=mode,lastExam=examSubject,lastDraft=draft,lastError=error,lastReported=reported,
            lastService=serviceUrl,lastServiceModel=serviceModel,lastTest=recentTest,lastPaperError=paperError;
        var lastVerified=verified;int minutes=activeMinutes;
        restoreSession=()=>{
            data=original;today=originalToday;ClearLabState();
            subject=lastSubject;mode=lastMode;examSubject=lastExam;draft=lastDraft;error=lastError;paperError=lastPaperError;
            verified=lastVerified;reported=lastReported;recentTest=lastTest;current=lesson;paper=exam;
            serviceUrl=lastService;serviceModel=lastServiceModel;breakOwner=data.Owner;activeMinutes=minutes;
        };
        var example=Lab.NewUser(data.Pref.Dark,data.Grade>0&&Learning.Custom(data.Grade)==null?data.Grade:5);
        Store.BeginLab(example);data=example;today=()=>Learning.BeijingNow().Date;
        Title=Lang.Get("deepseek伴学 · 开发者模式 · 临时数据");
        ClearLabState();Lab.Current.Log(Lang.Get("临时档案已创建，模拟接口已开启"));Go(14);
    }
    void ExitLab(){
        if(Lab.Current==null||pending!=null)return;
        FlushAnswers();Store.EndLab();
        restoreSession();restoreSession=null;debugOwner=null;Title=Lang.Get("deepseek伴学 · 测试版");versionPresses=0;Go(5);
    }
    void AdvanceLab(int days){
        if(Lab.Current==null)return;
        Lab.Current.Days=Math.Max(-3650,Math.Min(3650,Lab.Current.Days+days));
        data.CleanMemory();
        Lab.Current.Log(Lang.Get("测试日期调整为")+" "+today().ToString("yyyy-MM-dd"));Go(14);
    }
    void LabSamples(){
        if(Lab.Current==null)return;
        var sub=Learning.Subjects(data.Grade)[0];
        data.Cards.RemoveAll(x=>x.Id=="lab-review"||x.Id=="lab-word");
        data.Cards.Add(new StudyCard{Id="lab-review",Subject=sub,Grade=data.Grade,Question="1 + 1 等于多少？",Response="3",Solution="2",Topic="调试错题",Reason="模拟错因 · 多数了一次",Time=Store.Now()});
        data.Cards.Add(new StudyCard{Id="lab-word",Subject=data.Grade<=12?"英语":sub,Grade=data.Grade,Word=true,Question="book",Meaning="书",IPA="/bʊk/",Sample="This is my book.",Topic="英语词汇",Time=Store.Now()});
        data.Chats.RemoveAll(c=>c.Mode=="调试样例");
        data.Update(new Lesson{Grade=data.Grade,Subject=sub,Mode="调试样例",Model="演示",ReportModel="演示",Summary=new Report{
            topic="认识加法",summary="已完成一个模拟学习段。",next=Lab.Plan(),points=new[]{new PointNote{name="加法",status="需巩固",note="通过减法验算。",evidence="演示数据"}}}});
        if(!data.Memories.Any(m=>m.Text=="我喜欢画画"))data.Memories.Add(new Memo{Kind="兴趣",Text="我喜欢画画",Time=Store.Now()});
        data.ShortMemory.RemoveAll(m=>m.Text=="今天我想学英语");
        data.ShortMemory.Add(new Memo{Kind="偏好",Text="今天我想学英语",Temporary=true,Time=Store.Now()});
        data.Readings.Insert(0,new SpeechPoint{Grade=data.Grade,Time=Store.Now(),Text="I like reading books.",Issues="reading",Voice="模拟",Score=78});
        if(data.Readings.Count>300)data.Readings.RemoveAt(300);
        data.Diagnosed=true;Save();Lab.Current.Log(Lang.Get("已填入课堂、复习、记忆和跟读样例"));Go(14);
    }
    void DevProbe(){
        Modal(Lang.Get("接口调试"),s=>{
            var field=Area("请用一句话说明什么是加法。",2500,92);
            var result=Area("",48000,195);result.IsReadOnly=true;
            bool mock=Lab.Current.Simulating;
            s.Add(T(mock?Lang.Get("只在本机模拟，测试当前的响应和延迟设置。"):Lang.Get("会提交下面的内容给测试档案连接的模型，可能计费。不会附加学习记录、人格和个人记忆。"),14,muted),field,
                ActionBtn(mock?Lang.Get("试运行"):Lang.Get("发送测试请求"),()=>s.Run(async ct=>{
                    if(field.Text.Trim()=="")throw new InvalidOperationException(Lang.Get("请输入测试消息。"));
                    result.Clear();
                    var turns=new List<Turn>();
                    var system=PromptBook.Text(data,"调试 · 测试系统消息");
                    if(system!="")turns.Add(new Turn("system",system));
                    turns.Add(new Turn("user",field.Text.Trim()));
                    var reply=await ToolsAI.Use(data,"调试",turns,ct);
                    ct.ThrowIfCancellationRequested();result.Text=reply.Text;
                    s.Note.Text=Lang.Get("返回模型")+"  "+reply.Model;
                })),T(Lang.Get("回复内容"),15,ink,true),result);
        });
    }
    void DevScenario(){
        var lab=Lab.Current;
        Modal(Lang.Get("模拟响应设置"),s=>{
            ComboBox Select(IEnumerable<int> items,int value)=>new ComboBox{ItemsSource=items,SelectedItem=value,Padding=new Thickness(8)};
            var delay=Select(new[]{0,250,500,1000,3000,10000,30000},lab.Delay);
            var ms=Select(new[]{1,10,15,23,50,100,250},lab.LetterMs);
            var size=Select(Enumerable.Range(5,26),lab.Questions);
            var goal=Select(Enumerable.Range(1,12),lab.Goal);
            var raw=Area(lab.Custom,12000,110);
            s.Add(T(Lang.Get("请求延迟（毫秒）")),delay,T(Lang.Get("逐字显示间隔（毫秒）")),ms,T(Lang.Get("自动命题数量（初测最多 16 题）")),size,T(Lang.Get("模拟课堂每段题量")),goal,
                T(Lang.Get("自定义回复 · 可粘贴纯文本或原始 JSON")),raw,T(Lang.Get("只在选中「自定义回复」时使用。可测试异常 JSON、空字段和特殊字符。"),13,muted),
                ActionBtn(Lang.Get("应用"),()=>{
                    lab.Delay=(int)delay.SelectedItem;lab.LetterMs=(int)ms.SelectedItem;lab.Questions=(int)size.SelectedItem;lab.Goal=(int)goal.SelectedItem;lab.Custom=raw.Text;
                    s.Close();lab.Log(Lang.Get("响应参数已更新"));Go(14);
                }));
        },750);
    }
    void DeveloperPanel(){
        var lab=Lab.Current;
        var p=Col();
        void Section(string title,FrameworkElement controls,string note){
            p.Children.Add(M(Card(Col(T(title,17,ink,true),M(T(note,13,muted),0,4,0,12),controls),white,17),0,0,0,13));
        }
        var exit=ActionBtn(Lang.Get("退出调试"),ExitLab,false);
        var title=Col(Row(Tag(Lang.Get("临时档案"),white),M(Short(data.Owner,16,ink,true,155),12),M(T(today().ToString("yyyy-MM-dd"),13,muted),12)),
            M(T(Lang.Get("退出或关闭程序后丢弃测试数据，原档案保持不变。"),13,muted),0,8));
        var facts=new UniformGrid{Columns=4};
        void Fact(string name,int count){
            facts.Children.Add(Col(T(count.ToString(),21,blue,true),T(name,12,muted)));
        }
        Fact(Lang.Get("课堂记录"),data.Chats.Count);Fact(Lang.Get("试卷"),data.Papers.Count);Fact(Lang.Get("复习卡"),data.Cards.Count);Fact(Lang.Get("个人记忆"),data.ShortMemory.Count+data.Memories.Count);
        p.Children.Add(M(Card(Col(Pair(title,exit),M(facts,0,11)),light,18,16,null),0,0,0,13));
        var types=Choose(lab.Scenario,Lab.Scenarios,t=>{lab.Scenario=t;lab.Log(Lang.Get("模拟接口 ·")+" "+t);Draw();});
        var connection=ActionBtn(lab.Simulating?Lang.Get("切换到真实接口"):Lang.Get("返回模拟接口"),()=>{
            lab.Simulating=!lab.Simulating;verified=null;reported=recentTest="";
            lab.Log(lab.Simulating?Lang.Get("已切回本机模拟"):Lang.Get("真实请求模式 · 独立配置"));
            Go(lab.Simulating?14:5);
        },false);
        var requests=Wrap();
        if(lab.Simulating){
            requests.Children.Add(M(types,0,0,8,6));
            requests.Children.Add(M(ActionBtn(Lang.Get("响应参数"),DevScenario,false),0,0,8,6));
        }
        requests.Children.Add(M(ActionBtn(Lang.Get("接口调试"),DevProbe),0,0,8,6));requests.Children.Add(connection);
        Section(lab.Simulating?Lang.Get("模拟接口"):Lang.Get("真实接口"),requests,lab.Simulating?Lang.Get("使用固定样例，不调用教学 API。切换到真实接口需单独设置密钥。"):Lang.Get("当前测试档案的请求可能计费。退出调试后，测试用密钥随档案清除。"));
        var book=PromptBook.Enabled(data);
        Section(Lang.Get("提示词与请求"),Wrap(ActionBtn(Lang.Get("编辑提示词"),()=>EditPrompts(book,data.Owner)),
            ActionBtn(Lang.Get("请求明细")+"  "+book.Traces.Count,()=>TraceView(book,data.Owner),false),
            ActionBtn(debugOwner?.DebugBook?.Active==true?Lang.Get("原档案调试 · 已开启"):Lang.Get("原档案调试"),LiveDebug,false)),
            Lang.Get("编辑与明细默认只针对当前测试用户。要检查日常学习中的请求，请单独开启原档案调试。"));
        void Stage(bool initialTest){
            if(data.BaseGrade==0){data.BaseGrade=data.Grade=5;data.BaseYear=Learning.Year(today());}
            data.Diagnosed=!initialTest;
            if(initialTest)data.Papers.RemoveAll(x=>x.Initial&&x.Grade==data.Grade);
            ClearLabState();Save();lab.Log(initialTest?Lang.Get("重新进入初测"):Lang.Get("已跳过初测"));Go(initialTest?9:0);
        }
        Section(Lang.Get("学习流程"),Wrap(ActionBtn(Lang.Get("填入测试样例"),LabSamples),ActionBtn(Lang.Get("重选年级"),EditDirection,false),
            ActionBtn(Lang.Get("重跑初测"),()=>Stage(true),false),ActionBtn(Lang.Get("跳过初测"),()=>Stage(false),false),
            ActionBtn(Lang.Get("新建测试用户"),()=>Go(10),false)),data.Diagnosed?Lang.Get("初测已完成。各学科、考试和跟读可直接从侧栏进入。"):Lang.Get("等待初测。可以重跑、跳过，也可以切换测试用户。"));
        Section(Lang.Get("模拟日期与复习"),Wrap(ActionBtn(Lang.Get("前进 1 天"),()=>AdvanceLab(1),false),ActionBtn(Lang.Get("前进 7 天"),()=>AdvanceLab(7),false),
            ActionBtn(Lang.Get("前进 30 天"),()=>AdvanceLab(30),false),ActionBtn(Lang.Get("下个学年"),()=>AdvanceLab((new DateTime(Learning.Year(today())+1,9,1)-today()).Days),false),
            ActionBtn(Lang.Get("恢复今天"),()=>AdvanceLab(-lab.Days),false)), Lang.Get("只影响调试时钟。可验证到期复习、短期记忆清理和 9 月升年级。恢复日期不会找回已过期的测试记忆。"));
        Section(Lang.Get("显示与数据"),Wrap(ActionBtn(data.Pref.Dark?Lang.Get("切换浅色"):Lang.Get("切换深色"),()=>{data.Pref.Dark=!data.Pref.Dark;Draw();},false),
            ActionBtn(Lang.Get("测试休息提醒"),()=>MessageBox.Show(this,Lang.Get("休息提醒测试。当前进度会保留。"),Lang.Get("休息提醒")),false),
            ActionBtn(Lang.Get("重置用量"),()=>{data.Pref.Usage.Clear();data.Pref.Totals.Clear();lab.Log(Lang.Get("临时用量已清零"));Draw();},false),
            ActionBtn(Lang.Get("重置调试环境"),()=>{
                if(MessageBox.Show(this,Lang.Get("清空全部临时用户和调试参数？原档案不受影响。"),Lang.Get("重置调试环境"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                Lab.Current=new Lab();data=Lab.NewUser(data.Pref.Dark,5);Store.ResetLab(data);ClearLabState();Go(14);
            },false)), Lang.Get("备份、迁移和学习包操作仅在原档案中可用。"));
        var rows=Col();
        foreach(string e in lab.Events.Take(20))rows.Children.Add(M(T(e,13,muted),0,5));
        p.Children.Add(Card(Col(Pair(T(Lang.Get("最近调试记录"),17,ink,true),ActionBtn(Lang.Get("清空记录"),()=>{lab.Events.Clear();book.Traces.Clear();Draw();},false)),rows)));
        ShowList(p);
    }
}
