using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using static Art;

static partial class Ai {
    public static bool Local(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&
        (u.Host=="127.0.0.1"||u.Host=="localhost"||u.Host=="[::1]");
    public static string Base(string raw){
        string s=Address(new Profile{Name="服务",Url=raw.Trim(),Model="id"}).AbsoluteUri;
        return s.Substring(0,s.Length-"/chat/completions".Length);
    }
    public class Listing {public Entry[] data{get;set;}}
    public class Entry {public string id{get;set;}}
    public static async Task<string[]> ListModels(string raw,string key,CancellationToken ct){
        string address=Base(raw)+"/models";
        using(var http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,UseProxy=!Local(address)})){
            http.Timeout=TimeSpan.FromSeconds(22);http.MaxResponseContentBufferSize=4194304;
            if(key!="")http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",key);
            using(var response=await http.GetAsync(address,ct)){
                var json=await response.Content.ReadAsStringAsync();
                if(!response.IsSuccessStatusCode)throw Failure((int)response.StatusCode,json);
                try{
                    var entries=new JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Listing>(json).data;
                    var names=entries.Where(x=>!string.IsNullOrWhiteSpace(x?.id)&&x.id.Length<=256&&!x.id.Any(char.IsControl)).Select(x=>x.id).Distinct().OrderBy(x=>x).ToArray();
                    if(names.Length==0)throw new FormatException();
                    return names;
                }catch{throw new InvalidOperationException(Lang.Get("服务没有提供可用的模型列表，请手动填写模型 ID。"));}
            }
        }
    }
}

partial class Study {
    Window OptionDialog(string title,int height)=>new StudyDialog{Owner=this,Title=title,WindowStartupLocation=WindowStartupLocation.CenterOwner,
        Width=Math.Min(590,SystemParameters.WorkArea.Width),Height=Math.Min(height,SystemParameters.WorkArea.Height),
        Background=B("F8FAFF"),FontFamily=this.FontFamily,ShowInTaskbar=false,MinHeight=365,MinWidth=430};
    static PasswordBox SecretField()=>new PasswordBox{MaxLength=2048,Padding=new Thickness(10,9,10,9),FontSize=15,BorderBrush=B(edge)};
    void CommitEndpoint(Profile profile,string model){
        var old=data.Api();int index=data.Active;var alt=data.OtherEndpoint;
        if(old!=null&&Ai.Local(old.Url)!=Ai.Local(profile.Url))data.OtherEndpoint=old;
        if(old==null){data.Profiles.Add(profile);data.Active=data.Profiles.Count-1;}
        else data.Profiles[index]=profile;
        try{Store.Write(data);}catch{
            if(old==null){data.Profiles.Remove(profile);data.Active=index;}else data.Profiles[index]=old;
            data.OtherEndpoint=alt;
            throw new InvalidOperationException(Lang.Get("无法保存配置，原有连接未更改。"));
        }
        verified=profile;reported=model;recentTest=Lang.Get("已切换，连接正常");
    }
    void ModelSettings(Profile target,string typed){
        var dialog=OptionDialog(Lang.Get("教学模型 · 切换连接"),605);
        using(var stop=new CancellationTokenSource()){
            dialog.Closed+=(s,e)=>stop.Cancel();
            void Page(bool local){
                Profile previous=new[]{target,data.Api(),data.OtherEndpoint}.FirstOrDefault(x=>x!=null&&Ai.Local(x.Url)==local);
                string start=previous?.Url??(local?"http://127.0.0.1:11434/v1":"https://api.deepseek.com");
                var url=Field(start);
                var secret=SecretField();
                if(previous==target)secret.Password=typed;
                var model=new ComboBox{IsEditable=true,Text=previous?.Model??(local?"":"deepseek-flash"),Padding=new Thickness(10,9,10,9),FontSize=15,MaxDropDownHeight=225};
                var result=T("",13,blue);var line=T("",13,muted);
                bool saved=previous!=null&&previous.Key!="";
                var form=Col(Row(ActionBtn(Lang.Get("云端 API"),()=>Page(false),!local),M(ActionBtn(Lang.Get("本地模型"),()=>Page(true),local),10)),
                    M(T(local?Lang.Get("启动本机 Ollama 或 LM Studio 后输入兼容地址。仅允许回环地址，不会附带云端密钥。"):Lang.Get("建议使用 DeepSeek API，兼容性更好。可使用其他兼容 Chat Completions 的 HTTPS 地址。"),14,muted),0,15,0,16),
                    T(Lang.Get("服务地址"),14,ink,true),M(url,0,6,0,12),
                    T(local?Lang.Get("本地密钥（可留空）"):Lang.Get("API 密钥"),14,ink,true),M(secret,0,6,0,3),line);
                void Hint(){line.Text=saved&&url.Text==start?Lang.Get("已绑定此地址，留空沿用原密钥。"):local?Lang.Get("本地服务无需密钥时留空即可。"):Lang.Get("新地址需输入对应密钥。");}
                Hint();
                url.TextChanged+=(s,e)=>{secret.Clear();Hint();model.ItemsSource=null;model.Text="";};
                secret.PasswordChanged+=(s,e)=>{var old=model.Text;model.ItemsSource=null;model.Text=old;};
                async void Run(bool listing){
                    try{
                        string root=Ai.Base(url.Text);
                        if(Ai.Local(root)!=local)throw new InvalidOperationException(Lang.Get("请先选对连接类型，再填写对应地址。"));
                        string key=secret.Password.Trim();
                        if(key==""&&url.Text==start&&saved)key=previous.Key;
                        if(key==""&&!local)throw new InvalidOperationException(Lang.Get("请填写 API 密钥。"));
                        string name=model.Text.Trim();
                        if(!listing&&name=="")throw new InvalidOperationException(Lang.Get("请选择模型或手动输入模型 ID。"));
                        form.IsEnabled=false;result.Foreground=B(blue);result.Text=listing?Lang.Get("正在读取模型列表…"):Lang.Get("正在检测新模型…");
                        if(listing){
                            var names=await Ai.ListModels(root,key,stop.Token);
                            stop.Token.ThrowIfCancellationRequested();
                            model.ItemsSource=names;model.SelectedItem=names.Contains(name)?name:names[0];
                            result.Text=Lang.Get("已列出")+" "+names.Length+" "+Lang.Get("个模型，实际权限以连接检测结果为准。");
                            form.IsEnabled=true;model.IsDropDownOpen=true;
                        }else{
                            var p=new Profile{Name=local?"本地":new Uri(root).Host,Url=root,Model=name,Key=key};
                            var r=await ToolsAI.Use(data,"模型检测",new List<Turn>{new Turn("user",PromptBook.Text(data,"检测 · 模型"))},stop.Token,test:p);
                            stop.Token.ThrowIfCancellationRequested();CommitEndpoint(p,r.Model);
                            serviceUrl=serviceModel=null;dialog.Close();
                        }
                    }catch(Exception ex){
                        result.Text=Ai.Explain(ex)+(listing?" "+Lang.Get("也可手动填写模型 ID。"):"");result.Foreground=B(warn);
                    }finally{form.IsEnabled=true;}
                }
                form.Children.Add(M(Pair(T(Lang.Get("模型 ID"),14,ink,true),ActionBtn(Lang.Get("读取模型列表"),()=>Run(true),false)),0,12,0,6));
                form.Children.Add(model);
                form.Children.Add(M(T(Lang.Get("使用此密钥查询 /models。切换后会将当前用户的相关学习内容发给新服务。"),13,muted),0,7));
                form.Children.Add(M(result,0,7));
                form.Children.Add(M(Row(ActionBtn(Lang.Get("检测并切换"),()=>Run(false)),M(ActionBtn(Lang.Get("返回"),dialog.Close,false),10)),0,16));
                dialog.Content=Scroll(M(form,26,24,26,24));
            }
            Page(Ai.Local(target.Url));dialog.ShowDialog();Draw();
        }
    }
}
