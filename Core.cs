using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;

[assembly:System.Reflection.AssemblyTitle("deepseek伴学")]
[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.0.0.5")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.0.0")]
[assembly:System.Reflection.AssemblyCompany("天缘不死星")]
[assembly:System.Reflection.AssemblyProduct("deepseek伴学")]

class Program {
    [STAThread] public static void Main() {
        Lang.Load();
        using(var mutex=new Mutex(true,@"Local\SproutStudy_98aa6b14",out bool first)) {
            if(!first){MessageBox.Show(Lang.Get("程序已打开，请从任务栏切换到正在运行的窗口。"),"deepseek伴学");return;}
            try {
                var app=new Application();
                Store.LoadLocation();
                app.Run(new Study(Store.Read()));
            } catch(Exception e) {
                MessageBox.Show(Lang.Get("暂时无法继续运行。请检查本地数据和磁盘空间。\n")+e.Message,"deepseek伴学");
            }
        }
    }
}
public class Profile {
    public string Name="",Url="",Model="",Key="";
    public override string ToString()=>Name;
}
public class Turn {
    public string role,content;
    [ScriptIgnore] internal string Retrieval="",Reference="";
    public Turn(){}
    public Turn(string r,string c){role=r;content=c;}
}
public class Lesson {
    public int Target=3;
    public string Progress()=>Turns.Count==0?"AI 定题量":Answers()+" / "+Target;
    public string Id=Guid.NewGuid().ToString("N");
    public bool Merged;
    public int Grade;
    public string Subject,Mode,Time,Model,ReportModel;
    public List<string> Models=new List<string>();
    public List<Turn> Turns=new List<Turn>();
    public Report Summary;
    public bool Closing,FromPaper;
    public int Attempts;
    public int TaskTurn=-1,ConfirmedTurn=-1;
    public bool Unscored;
    public string TaskText="";
    public bool Social()=>Subject=="随便聊聊";
    public string Title()=>Summary?.topic??Turns.FirstOrDefault()?.content??"新课堂";
    public int Answers()=>Attempts;
}
public partial class Data {
    public string Owner="";
    public string Wallpaper="";
    public Persona Persona=new Persona();
    public VoiceConfig Voice=new VoiceConfig();
    public Profile OtherEndpoint;
    public bool UsePortrait;
    public int Grade=0,Active=-1,HeroPose=2,BaseGrade,BaseYear;
    public List<int> Projects=new List<int>();
    public bool Diagnosed,NoMemory;
    public string Effort="low";
    public List<Paper> Papers=new List<Paper>();
    public List<Memo> Memories=new List<Memo>();
    public Lesson Talk;
    public List<Profile> Profiles=new List<Profile>();
    public List<Lesson> Chats=new List<Lesson>();
    public Profile Api()=>Lab.Current?.Simulating==true?Lab.Current.Dummy:Active>=0&&Active<Profiles.Count?Profiles[Active]:null;
    public IEnumerable<Lesson> Current(string subject=null)=>Chats.Where(c=>c.Grade==Grade&&(subject==null||c.Subject==subject));
    public IEnumerable<Lesson> Plans()=>Current().Where(c=>c.Summary!=null).GroupBy(c=>c.Subject).Select(g=>g.First());
    public void Update(Lesson c){
        Chats.Remove(c); Chats.Insert(0,c); c.Time=Store.Now();
    }
}
public class Reply { public string Text,Model;public int Input,Output; }
static partial class Store {
    public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SproutStudy");
    public static string FilePath=Path.Combine(Root,"study.dat");
    public static string Now()=>Learning.BeijingNow().ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture);
    static JavaScriptSerializer Json()=>new JavaScriptSerializer{MaxJsonLength=128000000};
    public static Data Read(){
        if(Lab.Current!=null)return users.FirstOrDefault()??new Data();
        if(!File.Exists(FilePath)){users.Clear();return new Data();}
        try{
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(FilePath),null,DataProtectionScope.CurrentUser);
            var raw=Encoding.UTF8.GetString(bytes);
            users=raw.TrimStart().StartsWith("[")?Json().Deserialize<List<Data>>(raw):new List<Data>{Json().Deserialize<Data>(raw)};
            return users.First();
        }catch{throw new IOException(Lang.Get("无法读取当前 Windows 账户的学习数据。已保留原文件，可先备份再移走它。\n")+FilePath);}
    }
    public static void Write(Data d)=>SaveData(d,null);
}
static partial class Ai {
    public static InvalidOperationException Failure(int code,string details){
        string info=(details??"").ToLowerInvariant();
        bool empty=code==402||new[]{"insufficient_quota","quota_exceeded","insufficient_balance","insufficient balance","insufficient credits","exceeded your current quota","billing_hard_limit_reached","credit balance is too low","余额不足","额度不足","额度已用尽","配额用尽"}.Any(info.Contains);
        return new InvalidOperationException((code>0?"HTTP "+code+" · ":"")+(empty?Lang.Get("API 额度已用尽或余额不足。请充值或在设置中更换密钥后重试。"):
            code==401||code==403?Lang.Get("请核对密钥和模型权限。"):code==429?Lang.Get("请求过于频繁，请稍后再试。"):code>=500?Lang.Get("服务暂时不可用。"):code==400?Lang.Get("请求参数不被支持。自定义接口可把思考强度改为「跟随接口」。"):Lang.Get("请检查接口地址和模型。")));
    }
    public static Profile Target(Profile active,string endpoint,string model){
        if(string.IsNullOrWhiteSpace(endpoint)||string.IsNullOrWhiteSpace(model))
            return active??new Profile{Name="DeepSeek",Url="https://api.deepseek.com",Model="deepseek-flash"};
        var specified=new Profile{Name="自定义",Url=endpoint.Trim(),Model=model.Trim()};
        var uri=Address(specified);
        if(active!=null&&Address(active)==uri&&active.Model==specified.Model)return active;
        specified.Name=uri.Host;
        return specified;
    }
    public static readonly string[] Modes={"启发引导","知识讲解","随堂小测"};
    public static Uri Address(Profile p){
        if(!Uri.TryCreate(p.Url,UriKind.Absolute,out Uri uri)||string.IsNullOrWhiteSpace(uri.Host)||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||p.Url.Contains("\\")||
           (uri.Scheme!="https"&&!(uri.Scheme=="http"&&(uri.Host=="localhost"||uri.Host=="127.0.0.1"||uri.Host=="[::1]"))))
            throw new ArgumentException(Lang.Get("请填写 HTTPS 地址，不含账号、查询参数或片段。本机 localhost、127.0.0.1 可用 HTTP。"));
        if(p.Model.Length==0||p.Name.Length==0)throw new ArgumentException(Lang.Get("请填写配置名称和模型 ID。"));
        if(p.Key.Any(c=>c<'!'||c>'~'))throw new ArgumentException(Lang.Get("密钥中含有空格或无效字符。"));
        var url=uri.AbsoluteUri.TrimEnd('/');
        if(!url.EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase))url+="/chat/completions";
        return new Uri(url);
    }
    public static async Task<Reply> Ask(Profile p,List<Turn> msgs,CancellationToken ct,string effort="low",Action<string> chunk=null,int? cap=null){
        var uri=Address(p);
        var json=new JavaScriptSerializer();
        bool stream=chunk!=null;
        var request=new Dictionary<string,object>{{"model",p.Model},{"messages",msgs},{"stream",stream}};
        if(cap.HasValue)request["max_tokens"]=cap.Value;
        int inputTokens=0,outputTokens=0;
        if(effort!="auto"&&p.Name!="本地")request["reasoning_effort"]=effort??"low";
        using(var timer=CancellationTokenSource.CreateLinkedTokenSource(ct))
        using(var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseProxy=!uri.IsLoopback,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate})){
            timer.CancelAfter(TimeSpan.FromSeconds(msgs.Count==1?40:210));
            http.Timeout=Timeout.InfiniteTimeSpan;
            http.MaxResponseContentBufferSize=2097152;
            if(p.Key!="")http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",p.Key);
            using(var req=new HttpRequestMessage(HttpMethod.Post,uri){Content=new StringContent(json.Serialize(request),Encoding.UTF8,"application/json")})
            using(var resp=await http.SendAsync(req,stream?HttpCompletionOption.ResponseHeadersRead:HttpCompletionOption.ResponseContentRead,timer.Token)){
                int code=(int)resp.StatusCode;
                if(!resp.IsSuccessStatusCode){
                    string reason="";
                    if(code!=402)using(timer.Token.Register(()=>resp.Dispose())){
                        using(var reader=new StreamReader(await resp.Content.ReadAsStreamAsync())){
                            var buf=new char[4096];int n=await reader.ReadBlockAsync(buf,0,buf.Length);reason=new string(buf,0,n);
                        }
                    }
                    throw Failure(code,reason);
                }
                var text=new StringBuilder();
                string model=p.Model;
                bool complete=false;
                void ParsePart(string part,bool eventStream){
                    var obj=(Dictionary<string,object>)json.DeserializeObject(part);
                    if(obj.ContainsKey("error"))throw Failure(0,part);
                    if(obj.TryGetValue("model",out var m)&&!string.IsNullOrWhiteSpace(m as string))model=(string)m;
                    if(obj.TryGetValue("usage",out var usage)&&usage is Dictionary<string,object> u){
                        if(u.TryGetValue("prompt_tokens",out var i))int.TryParse(i?.ToString(),out inputTokens);
                        if(u.TryGetValue("completion_tokens",out var o))int.TryParse(o?.ToString(),out outputTokens);
                        if(!obj.ContainsKey("choices"))return;
                    }
                    var choices=(object[])obj["choices"];
                    if(choices.Length==0)return;
                    var first=(Dictionary<string,object>)choices[0];
                    if(first.TryGetValue("finish_reason",out var reason)&&reason!=null){
                        if((string)reason!="stop")throw new FormatException();
                        complete=true;
                    }
                    if(!first.TryGetValue(eventStream?"delta":"message",out var msg)||msg==null)return;
                    var data=(Dictionary<string,object>)msg;
                    if(!data.TryGetValue("content",out var value)||!(value is string s)||s=="")return;
                    text.Append(s);
                    if(text.Length>48000)throw new FormatException();
                    chunk?.Invoke(s);
                }
                try{
                    using(timer.Token.Register(()=>resp.Dispose())){
                        if(stream&&resp.Content.Headers.ContentType?.MediaType=="text/event-stream"){
                            using(var reader=new StreamReader(await resp.Content.ReadAsStreamAsync(),Encoding.UTF8)){
                                int total=0;
                                while(true){
                                    string line=await reader.ReadLineAsync();
                                    timer.Token.ThrowIfCancellationRequested();
                                    if(line==null)break;
                                    if((total+=line.Length)>8388608)throw new FormatException();
                                    if(!line.StartsWith("data:"))continue;
                                    string payload=line.Substring(5).Trim();
                                    if(payload=="[DONE]"){complete=true;break;}
                                    if(payload!="")ParsePart(payload,true);
                                }
                                if(!complete)throw new FormatException();
                            }
                        }else ParsePart(await resp.Content.ReadAsStringAsync(),false);
                        timer.Token.ThrowIfCancellationRequested();
                        if(string.IsNullOrWhiteSpace(text.ToString()))throw new FormatException();
                        return new Reply{Text=text.ToString().Trim(),Model=model,Input=inputTokens,Output=outputTokens};
                    }
                }catch(InvalidOperationException ex) when(ex.Message.Contains("额度已用尽")){throw;}
                catch{
                    timer.Token.ThrowIfCancellationRequested();
                    throw new InvalidOperationException(Lang.Get("没有收到完整的模型回复，请检查接口或重新发送。"));
                }
            }
        }
    }
    public static string Explain(Exception e)=>e is OperationCanceledException?Lang.Get("等待超时，请稍后重试。"):e is InvalidOperationException||e is ArgumentException?e.Message:Lang.Get("连接失败，请检查网络、地址和服务是否启动。");
}
