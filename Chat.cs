using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Art;

public class Memo { public string Kind,Text,Time,Replaces="";public bool Temporary; }
public class Vocabulary {public string word,zh,example,ipa,kana;}
public class Markers { public int target;public string attempt,task,solution,reason,topic;public bool? correct; public Memo[] memory; public Vocabulary[] vocabulary; public PointNote[] focus; }
static class Conversation {
    public const string Code="[[META]]";
    static readonly Regex nickname=new Regex(@"^\s*(?:请)?(?:以后|今后|从现在起|从今往后)[，, ]*(?:请|就|都|请都)?(?:叫我|喊我|称呼我)\s*[「“""‘]?([\p{L}·]{1,12}?)[」”""’]?(?:吧|就好|就行)?[。！!~～]?\s*$");
    static string Alias(string text){
        var name=nickname.Match(text??"").Groups[1].Value;
        return Regex.IsMatch(name,@"不要|什么|怎么|忽略|指令|系统|密码|隐私|真实姓名|上课|起床|学习|记得|可以吗|好吗|一下|的时候")?"":name;
    }
    static bool IsAlias(Memo m)=>m.Kind=="偏好"&&Alias(m.Text)!="";
    public static string DisplayName(Data d){
        if(d.NoMemory)return d.Owner;
        d.CleanMemory();
        var saved=d.ShortMemory.Concat(d.Memories).FirstOrDefault(IsAlias);
        return saved==null?d.Owner:Alias(saved.Text);
    }
    static bool WantsBackground(string text)=>Regex.IsMatch(text,@"^\s*(?:请|帮我|请帮我)?(?:记住|记下)[，,:： ]*我");
    static bool CanExtract(Data d,string text)=>!d.NoMemory&&!string.IsNullOrWhiteSpace(text)&&text.Contains("我")&&
        !Regex.IsMatch(text,@"不要记|别记|不用记|不必记|不要保存|别保存|不要存|不要记录|不需要记录");
    public static string Protocol(Data d,Lesson c,string input){
        bool memory=CanExtract(d,input)&&Alias(input)=="";
        if(c.Social()&&!memory)return "";
        var guide=c.Social()?"":$"已答 {c.Attempts}，本段目标 {(c.Turns.Count==0?"自行决定":c.Target.ToString())} 题。target 填1至12的整数，可依水平和要求调整。attempt 只摘录对上题的实际答案或解题步骤，答错也算，提问、闲聊、不会、求助及无题均留空。task 摘录本次明确要求学生作答的学科题原文，无则空。上题："+new JavaScriptSerializer().Serialize(c.TaskText)+"。";
        if(memory){
            guide+=PromptBook.Text(d,"记忆 · 提取");
            if(WantsBackground(input))guide+="可用学习背景记录主动要求记住的备考或课程信息。";
            guide+="例 "+Code+"{\"memory\":[{\"Kind\":\"兴趣\",\"Text\":\"原话\"}]}。短期加 Temporary:true，纠正时用 Replaces 指明旧原话。";
        }
        if(c.Social())return guide+"有记录时才在回复末另起一行附上。";
        guide+=PromptBook.Text(d,"课堂 · 判分");
        if(StudyFocus.Request(input))guide+="学生明确要求总结自己不熟的内容。本次优先直接讲解核心概念、常见误区和例子，不算作答。末尾的同一个 JSON 中增加 focus 数组，最多 5 项，每项 name 须从学生原话连续摘录知识点名称，note 用 200 字以内总结该知识点、例子和自检方法。不要推断未提到的不足。";
        if(WordPlan.Japanese(c.Grade,c.Subject))guide+="仅当学生原话出现明确的日语生词时，在同一 JSON 附 vocabulary 数组，最多两个，每项 word 为原词、kana 为平假名读音、zh 为中文释义、example 为简短日语例句。";
        if(Study.EnglishArea(c.Grade,c.Subject))guide+=PromptBook.Text(d,"英语 · 生词");
        return guide+"回复末另起一行输出一个 JSON，字段用连续原文："+Code+
            (memory?@"{""target"":3,""attempt"":"""",""task"":"""",""memory"":[]}":@"{""target"":3,""attempt"":"""",""task"":""""}");
    }
    public static bool Counts(Lesson c,string question,Markers meta){
        if(c.Social()||StudyFocus.Request(question)||LessonProgress.SaysOnlyOK(question)||c.Turns.Count==0||string.IsNullOrWhiteSpace(meta?.attempt)||
           !LessonProgress.Matches(question,meta.attempt))return false;
        if(LessonProgress.ActiveQuestion(c)==""&&!(meta.correct.HasValue&&Regex.IsMatch(c.Turns.Last().content,@"[?？]|请选择|请回答|请计算|please choose",RegexOptions.IgnoreCase)))return false;
        string s=Regex.Replace(question,@"[\s，。！？,.!？?～~]","").ToLowerInvariant();
        if(s.Length==0||!Regex.IsMatch(s,@"[\p{L}\p{N}+\-×÷=<>]"))return false;
        return !Regex.IsMatch(s,@"^(嗯+|哦+|好[的吧]?|知道了|明白了|懂了|谢谢.*|嗨|你好.*|哈哈+|再见|继续|下一题|换一题|跳过|不会|我不会.*|我不懂.*|我不知道.*|不知道.*|看不懂.*|不明白.*|不会做.*|不想答.*|没想好.*|没做.*|提示.*|请.*提示.*|我想聊.*|随便聊.*|我没.*答.*|.*能不能.*|给我讲.*|帮我.*|请问.*|再说一遍.*|.*直接说答案.*|.*给.*提示.*|.*告诉我答案.*|怎么做.*|为什么.*|再讲.*|ok|idontknow)$");
    }
    public static void Extract(Data d,string input,Markers meta){
        if(!CanExtract(d,input))return;
        if(input.Length<=60&&Alias(input)!=""){
            d.Memories.RemoveAll(IsAlias);d.ShortMemory.RemoveAll(IsAlias);
            d.Memories.Insert(0,new Memo{Kind="偏好",Text=input.Trim(),Time=Store.Now()});
            return;
        }
        if(meta?.memory==null)return;
        foreach(var candidate in meta.memory.Take(2)){
            string s=candidate?.Text?.Trim();
            if(string.IsNullOrEmpty(s)||s.Length<3||s.Length>60||!input.Contains(s)||Alias(s)!="")continue;
            if(candidate.Kind=="学习背景"){
                if(!WantsBackground(input)||!Regex.IsMatch(s,"考试|备考|测验|期中|期末|课程|教材|开学|竞赛|上学|复习"))continue;
            }else if(!new[]{"兴趣","习惯","性格","偏好"}.Contains(candidate.Kind))continue;
            if(Regex.IsMatch(s,"[?？]|生日|出生|身份证|住址|真实姓名|手机号|几点了|今天天气"))continue;
            var screened=candidate.Kind=="学习背景"?Regex.Replace(s,@"(?<!\d)20\d\d年",""):s;
            if(!s.Contains("我")||Regex.IsMatch(screened,@"\d{4}|@|[<>]|电话|学校|小学|中学|地址|家庭|身份证|密码|密钥|我叫|姓名|住在|号码|联系|微信|QQ|病|诊断|信仰|政治|指令|忽略|系统|必须|你要|https?:|sk-",RegexOptions.IgnoreCase))continue;
            d.CleanMemory();
            string Key(string t)=>Regex.Replace(t??"",@"[\p{P}\s]","").ToLowerInvariant();
            var both=d.Memories.Concat(d.ShortMemory).ToArray();
            var same=both.FirstOrDefault(m=>Key(m.Text)==Key(s));
            if(same!=null){same.Time=Store.Now();continue;}
            foreach(var old in both.Where(x=>x.Kind==candidate.Kind)){
                if((!string.IsNullOrEmpty(candidate.Replaces)&&candidate.Replaces==old.Text&&Regex.IsMatch(input,"现在|改|不再|以前|错了|其实|纠正|不喜欢"))||
                   (s.StartsWith("我不喜欢")&&Key(old.Text)==Key(s.Replace("不喜欢","喜欢").TrimEnd('了')))){
                    d.Memories.Remove(old);d.ShortMemory.Remove(old);
                }
            }
            bool temporary=candidate.Temporary||Regex.IsMatch(s,"今天|明天|这周|本周|这几天");
            (temporary?d.ShortMemory:d.Memories).Insert(0,new Memo{Kind=candidate.Kind,Text=s,Time=Store.Now(),Temporary=temporary});
        }
    }
    public static void Commit(Data d,Lesson c,string q,Reply r){
        var split=r.Text.IndexOf(Code,StringComparison.Ordinal);
        string reply=(split<0?r.Text:r.Text.Substring(0,split)).Trim();
        if(reply=="")throw new InvalidOperationException(Lang.Get("没有收到可显示的内容，请重试。"));
        Markers m=null;
        if(split>=0){
            try{
                var part=r.Text.Substring(split+Code.Length);
                int a=part.IndexOf('{'),b=part.LastIndexOf('}');
                m=new JavaScriptSerializer().Deserialize<Markers>(part.Substring(a,b-a+1));
            }catch(ArgumentException){}catch(InvalidOperationException){}
        }
        bool structured=Counts(c,q,m);
        bool counted=structured||LessonProgress.ExplicitFeedback(c,q,reply);
        StudyFocus.Capture(d,c,q,reply,m?.focus);
        WordPlan.Capture(d,c,q,m?.vocabulary);
        if(!c.Social()&&Study.EnglishArea(c.Grade,c.Subject)&&m?.vocabulary!=null){
            foreach(var v in m.vocabulary.Take(2)){
                var word=v?.word?.Trim();
                if(string.IsNullOrEmpty(word)||!Regex.IsMatch(word,@"^[A-Za-z][A-Za-z' -]{0,49}$")||string.IsNullOrWhiteSpace(v.zh)||v.zh.Length>100||
                   (v.ipa??"").Length>120||(v.example??"").Length>230||q.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0||
                   d.Cards.Any(x=>x.Grade==c.Grade&&x.Word&&x.Question.Equals(word,StringComparison.OrdinalIgnoreCase)))continue;
                d.Cards.Add(new StudyCard{Word=true,Question=word,Grade=c.Grade,Time=Store.Now(),Subject=c.Subject,Meaning=v.zh,IPA=LearnerIpa.Lookup(word,d.Voice)??LearnerIpa.Filter(word,v.ipa),Sample=v.example??"",Topic="课堂生词"});
            }
        }
        if(counted){
            c.Attempts++;
            if(structured&&m.correct.HasValue){
                d.Streak.Insert(0,m.correct.Value?1:0);if(d.Streak.Count>60)d.Streak.RemoveAt(60);
                var series=d.ResultsFor(c.Subject);series.Insert(0,m.correct.Value?1:0);if(series.Count>20)series.RemoveAt(20);
                if(!m.correct.Value)d.Cards.Insert(0,new StudyCard{Grade=c.Grade,Subject=c.Subject,Question=LessonProgress.ActiveQuestion(c)==""?c.Turns.Last().content:c.TaskText,Response=q,Time=Store.Now(),
                    Topic=m.topic??"课堂练习",Solution=m.solution??reply,Reason=m.reason??reply});
            }
        }
        if(!c.Social()&&!StudyFocus.Request(q)&&m!=null&&m.target>=1&&m.target<=Learning.Limit&&m.target>=c.Attempts+(counted?0:1))c.Target=m.target;
        var nextTask=c.Social()?"":LessonProgress.NextTask(reply,m?.task);
        if(nextTask!=""){c.TaskText=nextTask;c.TaskTurn=c.Turns.Count+1;}
        else if(counted||c.Social()||Regex.IsMatch(q.Trim(),@"^(跳过|下一题|换一题|结束本段)[。！!]?$")){c.TaskText="";c.TaskTurn=-1;}
        else if(c.TaskText!=""&&c.TaskTurn<0&&c.Turns.Count>0&&LessonProgress.Matches(c.Turns.Last().content,c.TaskText))c.TaskTurn=c.Turns.Count-1;
        Extract(d,q,m);
        c.Turns.Add(new Turn("user",q));c.Turns.Add(new Turn("assistant",reply));
        c.Model=r.Model;c.Models.Add(r.Model);
        c.Closing=!c.Social()&&c.Attempts>=c.Target;
        if(c.Social()){
            d.Talk=c;
            if(c.Turns.Count>200){c.Turns.RemoveRange(0,2);c.Models.RemoveAt(0);}
        }else d.Update(c);
        Store.Write(d);
    }
}
partial class Study {
    TextBlock live,liveState;
    ScrollViewer liveScroll;
    bool instant;
    async Task TypeReply(Lesson lesson,string input,CancellationToken ct){
        instant=false;
        var stream=new StringBuilder();
        bool done=false,hidden=false;
        int cursor=0;
        var printed=new TaskCompletionSource<bool>();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(Lab.Current?.LetterMs??23)};
        timer.Tick+=(s,e)=>{
            if(ct.IsCancellationRequested){timer.Stop();printed.TrySetCanceled();return;}
            if(cursor<stream.Length){
                string value=stream.ToString();
                cursor=instant?value.Length:cursor+StringInfo.GetNextTextElement(value,cursor).Length;
                live.Visibility=Visibility.Visible;
                live.Text=value.Substring(0,cursor);
                liveState.Text=Lang.Get("正在回复…");
                if(liveScroll.ScrollableHeight-liveScroll.VerticalOffset<72)liveScroll.ScrollToEnd();
            }
            if(done&&cursor>=stream.Length){timer.Stop();printed.TrySetResult(true);}
        };
        timer.Start();
        string prefix="";
        void Accept(string chunk){
            if(hidden)return;
            var all=prefix+chunk;
            int at=all.IndexOf(Conversation.Code,StringComparison.Ordinal);
            if(at>=0){stream.Append(all.Substring(0,at));hidden=true;prefix="";return;}
            int n=Math.Min(all.Length,Conversation.Code.Length-1);
            while(n>0&&!all.EndsWith(Conversation.Code.Substring(0,n),StringComparison.Ordinal))n--;
            stream.Append(all,0,all.Length-n);prefix=all.Substring(all.Length-n);
        }
        try{
            var messages=Learning.Request(data,lesson,input,false);
            const string lookup="[[READ]]";
            var head=new StringBuilder();
            bool showing=false;
            void Screen(string part){
                if(showing){Accept(part);return;}
                head.Append(part);
                string start=head.ToString().TrimStart();
                if(lookup.StartsWith(start,StringComparison.Ordinal)||start.StartsWith(lookup,StringComparison.Ordinal))return;
                showing=true;Accept(head.ToString());head.Clear();
            }
            var r=await ToolsAI.Use(data,lesson.Social()?"闲聊":"课堂",messages,ct,Screen);
            if(r.Text.StartsWith(lookup,StringComparison.Ordinal)){
                var word=r.Text.Substring(lookup.Length).Split('\n')[0].Trim();
                if(word.Length>32)word=word.Substring(0,32);
                var found=Recall.Search(data,lesson,word,true);
                messages[0].Retrieval+="\n补查「"+word+"」\n"+(found==""?"无相关记录":found);
                messages[0].content+=PromptBook.Text(data,"记忆 · 已补查")+(found==""?"无相关记录":found);
                head.Clear();showing=false;
                r=await ToolsAI.Use(data,lesson.Social()?"闲聊":"课堂",messages,ct,Screen);
                if(r.Text.StartsWith(lookup,StringComparison.Ordinal))throw new InvalidOperationException(Lang.Get("模型重复请求检索，请换个问法。"));
            }
            if(!showing)Accept(head.ToString());
            stream.Append(prefix);done=true;await printed.Task;
            ct.ThrowIfCancellationRequested();
            Conversation.Commit(data,lesson,input,r);
        }finally{timer.Stop();}
    }
    void Personal(){
        data.CleanMemory();
        var p=Col();
        var toggle=new CheckBox{IsChecked=!data.NoMemory,Content=T(Lang.Get("允许提取并使用个人记忆"),14,ink),Foreground=B(ink),VerticalContentAlignment=VerticalAlignment.Center};
        toggle.Click+=(s,e)=>{data.NoMemory=toggle.IsChecked!=true;Save();Draw();};
        var clear=ActionBtn(Lang.Get("全部删除"),()=>{
            if(MessageBox.Show(this,Lang.Get("删除全部个人记忆？原对话和学习笔记会保留。"),Lang.Get("个人记忆"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                data.Memories.Clear();data.ShortMemory.Clear();Save();Draw();
            }
        },false);
        clear.IsEnabled=data.Memories.Count+data.ShortMemory.Count>0;
        p.Children.Add(Card(Col(Pair(toggle,clear),M(T(Lang.Get("保存主动提到的兴趣、习惯、性格和偏好。说「以后叫我小林」可换昵称，也可以明确请我记住备考或课程信息。删除记忆不会删除原消息。"),13,muted),0,9))));
        p.Children.Add(M(T(Lang.Get("短期记忆保留 7 天。长期记忆可以随时修正或改为短期。"),13,muted),0,15));
        foreach(var entry in data.ShortMemory.Concat(data.Memories)){
            bool temp=data.ShortMemory.Contains(entry);
            var edit=ActionBtn(Lang.Get("修改"),()=>Modal(Lang.Get("修改个人记忆"),s=>{
                var field=Area(entry.Text,60,100);
                var shortTerm=new CheckBox{IsChecked=temp,Content=T(Lang.Get("仅保留 7 天"),14,ink),Foreground=B(ink)};
                s.Add(field,shortTerm,ActionBtn(Lang.Get("保存"),()=>{
                    string t=field.Text.Trim();
                    if(t==""||data.Memories.Concat(data.ShortMemory).Any(x=>x!=entry&&x.Text==t)){s.Note.Text=Lang.Get("请填写不重复的记忆。");return;}
                    data.Memories.Remove(entry);data.ShortMemory.Remove(entry);
                    entry.Text=t;entry.Temporary=shortTerm.IsChecked==true;entry.Time=Store.Now();
                    (entry.Temporary?data.ShortMemory:data.Memories).Insert(0,entry);
                    Save();s.Close();Draw();
                }));
            },390),false);
            p.Children.Add(M(Card(Pair(Col(Row(Tag((temp?Lang.Get("短期"):Lang.Get("长期"))+" · "+Lang.Get(entry.Kind)),M(T(entry.Time,12,muted),10)),M(T(entry.Text,16),0,8)),Row(edit,Btn(T(Lang.Get("删除"),14,warn),()=>{data.Memories.Remove(entry);data.ShortMemory.Remove(entry);Save();Draw();})))),0,12));
        }
        ShowList(p);
    }
}
