using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Fixtures are reachable only while Store is serving a separate, temporary user list.
sealed class Lab {
    public static Lab Current {get;internal set;}
    public static readonly string[] Scenarios={"正常响应","额度用尽","密钥错误","请求限流","服务异常","连接超时","格式异常","自定义回复"};
    public readonly Profile Dummy=new Profile{Name="调试",Url="https://simulation.invalid",Model="本地模拟"};
    public bool Simulating=true;
    public string Scenario=Scenarios[0],Custom="这是一条测试回复。";
    public int Days,Delay=250,LetterMs=15,Questions=6,Goal=3;
    public readonly List<string> Events=new List<string>();
    public void Log(string text){
        Events.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"    "+text);
        if(Events.Count>60)Events.RemoveAt(60);
    }
    public static Data NewUser(bool dark,int grade){
        return new Data{Owner="测试用户",Diagnosed=true,BaseYear=Learning.Year(Learning.BeijingNow()),BaseGrade=grade,Grade=grade,
            Pref=new Options{Dark=dark,AutoBackup=false,Rest=0}};
    }
    public static NextLesson Plan()=>new NextLesson{topic="核对计算过程",goal="先估算，再验算",why="模拟课堂反馈",question="两个篮子各有三个苹果，一共有几个？"};
    public static QuizItem Question(int i,string subject){
        int n=i+1;
        var item=new QuizItem{subject=subject,topic="加法演示",q=$"【测试 {n}】{n} + 2 等于多少？",answer="A",why=$"从 {n} 往后数两步，得到 {n+2}。"};
        switch(i%4){
            case 0:item.options=new[]{(n+2).ToString(),n.ToString(),(n+1).ToString(),(n+3).ToString()};break;
            case 1:item.type="判断";item.q=$"【测试 {n}】{n} + 2 = {n+2}。";item.options=new[]{"正确","错误"};break;
            case 2:item.type="填空";item.answer=(n+2).ToString();break;
            case 3:item.type="多选";item.q=$"【测试 {n}】哪些结果等于 {n+2}？";item.options=new[]{n+" + 2",n+" + 1",(n+1)+" + 1",n+" + 4"};item.answer="AC";break;
        }
        return item;
    }
    string Exam(string prompt,string input){
        var json=new JavaScriptSerializer();
        int pos=input.IndexOf('{');
        var payload=json.Deserialize<Dictionary<string,object>>(input.Substring(pos));
        var areas=json.ConvertToType<string[]>(payload["subjects"]);
        if(prompt.Contains("分析测评")){
            var answers=json.ConvertToType<Dictionary<string,object>[]>(payload["answers"]);
            var marks=answers.Where(x=>x["correct"]==null).Select(x=>new{no=x["no"],correct=x.Get("reply")==x.Get("answer"),feedback="按模拟标准答案进行比对。"}).ToArray();
            return json.Serialize(new{summary="这是模拟试卷的批改结果。",plans=areas.Select(x=>Plan()).ToArray(),marks});
        }
        bool initial=prompt.Contains("基础摸底");
        var size=System.Text.RegularExpressions.Regex.Match(input,@"整卷 total 为 (\d+)，");
        int total=size.Success?int.Parse(size.Groups[1].Value):Math.Min(initial?16:30,Math.Max(areas.Length,Questions));
        int start=json.ConvertToType<string[]>(payload["used"]).Length;
        var items=Enumerable.Range(start,Math.Min(initial?16:10,total-start)).Select(i=>Question(i,areas[i%areas.Length])).ToArray();
        return json.Serialize(new{total,items});
    }
    string Fixture(string task,List<Turn> messages){
        var input=messages.Last().content;var system=messages.First().content;
        var json=new JavaScriptSerializer();
        switch(task){
            case "考试":return Exam(system,input);
            case "分段整理":return json.Serialize(new Report{topic="加法演示",summary="测试段落已完成。",questions=new[]{"怎样验算？"},
                points=new[]{new PointNote{name="加法",status="需巩固",note="用减法验算。",evidence="模拟数据"}},next=Plan()});
            case "课堂":{
                string q="2 + 3 等于多少？";
                bool right=input.Trim()=="5";
                var meta=new{attempt=input,correct=right,task=q,target=Goal,topic="加法演示",reason="模拟判定以 5 为正确答案。",solution="5"};
                return "【模拟课堂】"+q+"\n"+Conversation.Code+json.Serialize(meta);
            }
            case "闲聊":{
                bool match=input.Contains("我喜欢画画");
                var memory=match?new[]{new Memo{Kind="兴趣",Text="我喜欢画画"}}:Array.Empty<Memo>();
                return (match?"【模拟闲聊】收到你喜欢画画的消息。":"【模拟闲聊】发送「我喜欢画画」可以测试记忆提取。")+"\n"+Conversation.Code+json.Serialize(new{memory});
            }
            case "跟读翻译":return json.Serialize(new{lang="zh",en="I like reading books.",zh="我喜欢读书。（模拟翻译）"});
            case "词典":return json.Serialize(new{meaning="示例释义",example="I like reading books. 我喜欢读书。"});
            case "口语":case "听力":return json.Serialize(new{en="I have two books. How many do you have?",zh="我有两本书。你有几本？",question="说话人有几本书？",answer="2",feedback="测试模式下使用固定例句。"});
            case "整理讲题":return "【模拟讲题】先读题干，再逐步列式，最后代入检查。";
            case "听力评分":case "复习批改":return json.Serialize(new{verdict=input.EndsWith("2")?"正确":"错误",feedback="模拟评分，答案为 2 时通过。"});
            case "薄弱点总结":return "【模拟总结】先说清概念，再看例子。用自己的话解释每一步，最后换一个例子自检。";
            case "复习追问":return "【模拟追问】先核对题目条件，再检查你提到的这一步。你问的是："+input;
            case "变式练习":return json.Serialize(new{cause="模拟错因",question="1 + 1 等于多少？"});
            case "调试":return "【本地模拟】收到测试消息。\n"+input;
            default:return "OK";
        }
    }
    public async Task<Reply> Respond(Data d,string task,List<Turn> messages,CancellationToken ct,Action<string> stream){
        await Task.Delay(Delay,ct);ct.ThrowIfCancellationRequested();
        switch(Scenario){
            case "额度用尽":throw Ai.Failure(402,"");
            case "密钥错误":throw Ai.Failure(401,"");
            case "请求限流":throw Ai.Failure(429,"");
            case "服务异常":throw Ai.Failure(503,"");
            case "连接超时":throw new OperationCanceledException();
            case "格式异常":throw new InvalidOperationException("模拟接口返回的内容格式异常。");
        }
        string text=Scenario=="自定义回复"?Custom:Fixture(task,messages);
        if(stream!=null)stream(text);
        return new Reply{Text=text,Model=Dummy.Model};
    }
}
static partial class Store {
    static List<Data> originalAccounts;
    public static void BeginLab(Data example){
        if(Lab.Current!=null)throw new InvalidOperationException("调试已开启。");
        originalAccounts=users;users=new List<Data>{example};Lab.Current=new Lab();
    }
    public static void EndLab(){
        if(Lab.Current==null)return;
        users=originalAccounts;originalAccounts=null;Lab.Current=null;
    }
    public static void ResetLab(Data example){
        if(Lab.Current==null)throw new InvalidOperationException();
        users=new List<Data>{example};
    }
}
