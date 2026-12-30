using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using static Art;

public class UseItem {
    public string Time,Task,Model;
    public int Input,Output;
    public bool Estimate;
    public decimal Fee;
}
public class Options {
    public int Rest=40,Zoom=100,Font=100;
    public string Repo="",Easy="",Hard="",Backup="",Endpoint="";
    public bool Dark,AutoBackup=true;
    public decimal InRate,OutRate,Day,Month;
    public List<UseItem> Usage=new List<UseItem>();
    public Dictionary<string,decimal> Totals=new Dictionary<string,decimal>();
    public decimal Spent(string key)=>Totals.TryGetValue(key,out var amt)?amt:0;
    public decimal Cost(int input,int output)=>(input*InRate+output*OutRate)/1000000m;
    public decimal Left(){
        string day=Store.Now().Substring(0,10);
        return Math.Min(Day==0?decimal.MaxValue:Day-Spent(day),Month==0?decimal.MaxValue:Month-Spent(day.Substring(0,7)));
    }
    public void Bill(UseItem item){
        Usage.Insert(0,item);if(Usage.Count>1500)Usage.RemoveRange(1500,Usage.Count-1500);
        foreach(int n in new[]{7,10}){
            string key=item.Time.Substring(0,n); Totals[key]=Spent(key)+item.Fee;
        }
    }
}
public partial class Data {
    public Options Pref=new Options();
    public List<StudyCard> Cards=new List<StudyCard>();
    public List<TextBook> Books=new List<TextBook>();
    public List<SpeechPoint> Readings=new List<SpeechPoint>();
    public List<int> Streak=new List<int>();
    public Dictionary<string,List<int>> Performance=new Dictionary<string,List<int>>();
    public List<int> ResultsFor(string subject){
        string key=Grade+"/"+subject;
        if(!Performance.ContainsKey(key))Performance[key]=new List<int>();
        return Performance[key];
    }
    public List<Memo> ShortMemory=new List<Memo>();
    public void CleanMemory(){
        ShortMemory.RemoveAll(m=>String.CompareOrdinal(m.Time,Learning.BeijingNow().AddDays(-7).ToString("yyyy-MM-dd HH:mm"))<0);
    }
}
static class ToolsAI {
    public static string Get(this Dictionary<string,object> d,string key)=>d!=null&&d.TryGetValue(key,out var v)&&v is string s?s.Trim():"";
    public static async Task<Dictionary<string,object>> JsonCall(Data d,string task,string guide,string input,CancellationToken ct){
        var r=await Ask(d,task,guide+PromptBook.Text(d,"工具 · 输出格式"),input,ct);
        try{
            int a=r.IndexOf('{'),b=r.LastIndexOf('}');
            var result=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(r.Substring(a,b-a+1));
            if(result==null)throw new FormatException();return result;
        }catch{throw new InvalidOperationException(Lang.Get("模型没有返回有效格式，请重试或更换模型。"));}
    }
    public static async Task<string> Ask(Data d,string task,string prompt,string input,CancellationToken ct){
        var reply=await Use(d,task,new List<Turn>{new Turn("system",prompt),new Turn("user",input)},ct);
        ct.ThrowIfCancellationRequested();return reply.Text;
    }
    public static int Rough(string text){
        int ascii=text.Count(c=>c<128);return Math.Max(1,text.Length-ascii+(ascii+2)/3);
    }
    public static async Task<Reply> Use(Data d,string task,List<Turn> messages,CancellationToken ct,Action<string> stream=null,Profile test=null){
        var session=Lab.Current;
        if(session==null)return await Call(d,task,messages,ct,stream,test,null);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var outcome="失败";
        try{
            var reply=await Call(d,task,messages,ct,stream,test,session);
            outcome="成功 · "+reply.Text.Length+" 字";
            return reply;
        }catch(OperationCanceledException){outcome=ct.IsCancellationRequested?"已取消":"超时";throw;}
        finally{session.Log(task+"   ·   "+(session.Simulating?session.Scenario:"真实接口")+"   ·   "+outcome+"   ·   "+watch.ElapsedMilliseconds+" ms");}
    }
    static async Task<Reply> Call(Data d,string task,List<Turn> messages,CancellationToken ct,Action<string> stream,Profile test,Lab session){
        var p=test??d.Api();
        if(p==null)throw new InvalidOperationException("请先在设置中连接教学模型。");
        var o=d.Pref;
        bool routed=test==null&&o.Endpoint==Ai.Base(p.Url);
        string route=routed?(Regex.IsMatch(task,"闲聊|翻译|词典|短句")?o.Easy:o.Hard):"";
        int estimate=messages.Sum(m=>Rough(m.content)+6);
        bool charged=!Ai.Local(p.Url);
        int? cap=null;
        if(charged&&o.Left()!=decimal.MaxValue){
            decimal remaining=o.Left()-o.Cost(estimate,0);
            if(remaining<=0||o.OutRate<=0||o.InRate<=0)throw new InvalidOperationException(Lang.Get("已达到本地预算上限，或未填写计价。请在「模型与用量」中查看。"));
            if(remaining<o.Cost(0,32768)){
                cap=(int)(remaining*1000000/o.OutRate);
                if(cap<64)throw new InvalidOperationException(Lang.Get("剩余预算不足，请在「模型与用量」中查看。"));
            }
        }
        bool shown=false;
        async Task<Reply> Once(string id){
            var q=string.IsNullOrWhiteSpace(id)?p:new Profile{Name=p.Name,Key=p.Key,Url=p.Url,Model=id};
            var trace=PromptBook.Enabled(d)?.Start(d,q,task,messages,session?.Simulating==true);
            Reply ret;
            try{
                ret=session?.Simulating==true?await session.Respond(d,task,messages,ct,stream):
                    await Ai.Ask(q,messages,ct,d.Effort,stream==null?null:(Action<string>)(s=>{shown=true;stream(s);}),cap);
                if(trace!=null)trace.State="成功 · "+ret.Model;
            }catch(OperationCanceledException){if(trace!=null)trace.State=ct.IsCancellationRequested?"取消":"超时";throw;}
            catch{if(trace!=null)trace.State="失败";throw;}
            var row=new UseItem{Time=Store.Now(),Task=task,Model=ret.Model,Input=ret.Input>0?ret.Input:estimate,
                Output=ret.Output>0?ret.Output:Rough(ret.Text),Estimate=ret.Input==0||ret.Output==0};
            row.Fee=charged?o.Cost(row.Input,row.Output):0;
            o.Bill(row);
            if(test==null&&task!="数据合并"&&Store.ActiveData(d))Store.Write(d);
            return ret;
        }
        try{return await Once(route);}
        catch(Exception ex) when(session?.Simulating!=true&&!shown&&routed&&!ct.IsCancellationRequested&&o.Backup!=""&&o.Backup!=(route==""?p.Model:route)&&
            (ex is System.Net.Http.HttpRequestException||ex is OperationCanceledException||Regex.IsMatch(ex.Message,"HTTP (5..|429|404)"))){
            if(MessageBox.Show(Lang.Get("当前模型暂时不可用。用同一服务的备用模型")+" "+o.Backup+" "+Lang.Get("重试本次请求吗？可能另行计费。"),Lang.Get("切换备用模型"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)throw;
            return await Once(o.Backup);
        }
    }
}
static partial class Store {
    public static bool ActiveData(Data d)=>users.Count>0&&ReferenceEquals(users[0],d);
    public static string Snapshot()=>System.IO.Path.Combine(Folder,"study-auto-"+Store.Now().Substring(0,10)+".dat");
    public static Data Restore(string path){
        byte[] bytes=File.ReadAllBytes(path);
        var plain=System.Security.Cryptography.ProtectedData.Unprotect(bytes,null,System.Security.Cryptography.DataProtectionScope.CurrentUser);
        string raw=System.Text.Encoding.UTF8.GetString(plain);
        var all=raw.TrimStart().StartsWith("[")?Json().Deserialize<List<Data>>(raw):new List<Data>{Json().Deserialize<Data>(raw)};
        if(all==null||all.Count==0||all.Any(d=>d==null||d.Grade<0||(d.Grade>Learning.Grades.Length&&!d.CustomExams.Any(x=>CustomExam.Valid(x)&&x.Id==d.Grade))||d.Chats==null||d.Papers==null))throw new InvalidDataException(Lang.Get("备份内容不完整。"));
        Atomic(FilePath,bytes,Backup(Folder,"before-restore"));return Read();
    }
}
partial class Study {
    static Visibility VisibleIf(bool b)=>b?Visibility.Visible:Visibility.Collapsed;
    static WrapPanel Wrap(params FrameworkElement[] items){
        var w=new WrapPanel();foreach(var e in items)w.Children.Add(M(e,0,0,8,6));return w;
    }
    static string CutText(string x,int n)=>x==null?"":x.Length<=n?x:x.Substring(0,n);
    static TextBox Area(string value,int limit,int height){
        var field=Field(value,limit);field.TextWrapping=TextWrapping.Wrap;field.AcceptsReturn=true;
        field.Height=height;field.VerticalContentAlignment=VerticalAlignment.Top;field.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        return field;
    }
    // Modal forms keep their own cancellation source. A closed window cannot commit a late response.
    sealed class Sheet {
        public Window Window;
        public StackPanel Content=Col();
        public TextBlock Note=T("",13,warn);
        public CancellationTokenSource Job;
        public Button Cancel;
        public void Close()=>Window.Close();
        public async void Run(Func<CancellationToken,Task> work){
            if(Job!=null)return;
            Job=new CancellationTokenSource();Content.IsEnabled=false;Cancel.Visibility=Visibility.Visible;
            Note.Text=Lang.Get("正在处理…");Note.Foreground=B(blue);
            try{await work(Job.Token);if(Note.Text==Lang.Get("正在处理…"))Note.Text="";}
            catch(Exception e){Note.Text=Job.IsCancellationRequested?Lang.Get("已取消。"):e is IOException||e is InvalidDataException?e.Message:Ai.Explain(e);Note.Foreground=B(warn);}
            finally{Content.IsEnabled=true;Cancel.Visibility=Visibility.Collapsed;Job.Dispose();Job=null;}
        }
        public void Add(params FrameworkElement[] items){foreach(var x in items)Content.Children.Add(M(x,0,0,0,11));}
    }
    void Modal(string title,Action<Sheet> fill,int height=625,int width=676){
        var w=OptionDialog(title,height);w.Width=Math.Min(width,SystemParameters.WorkArea.Width);
        var sheet=new Sheet{Window=w};w.Closing+=(s,e)=>sheet.Job?.Cancel();
        sheet.Cancel=ActionBtn(Lang.Get("停止"),()=>sheet.Job?.Cancel(),false);sheet.Cancel.Visibility=Visibility.Collapsed;
        var panel=Between(M(T(title,21,ink,true),22,18,22,10),Scroll(M(sheet.Content,22,4,22,12)),
            M(Pair(sheet.Note,sheet.Cancel),22,3,22,13));
        w.Content=panel;fill(sheet);w.ShowDialog();
    }
}
