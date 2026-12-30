using System;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using static Art;

static class StudyUpdates {
    internal const string Current="v1.0.0-beta.4";
    const string Releases="https://github.com/celesteeverstar/deepseek-study/releases/tag/";
    internal sealed class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
    }
    // Stable versions follow all beta builds of the same major/minor/patch.
    static Version Parse(string tag){
        var m=Regex.Match(tag??"",@"\Av([0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6})(?:-beta\.([0-9]{1,6}))?\z");
        return m.Success?new Version(m.Groups[1].Value+"."+(m.Groups[2].Success?m.Groups[2].Value:"1000000")):null;
    }
    internal static string Latest(string json){
        var releases=new JavaScriptSerializer().Deserialize<Release[]>(json);
        var best=releases.Where(r=>r!=null&&!r.draft&&Parse(r.tag_name)!=null).OrderByDescending(r=>Parse(r.tag_name)).FirstOrDefault();
        if(best==null)throw new InvalidDataException();
        return Parse(best.tag_name)>Parse(Current)?best.tag_name:null;
    }
    internal static string Link(string tag)=>Parse(tag)!=null?Releases+tag:throw new ArgumentException();
    internal static async Task<string> Check(CancellationToken ct){
        using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
            client.Timeout=TimeSpan.FromSeconds(18);
            client.MaxResponseContentBufferSize=2097152;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("deepseek-study/1.0");
            using(var response=await client.GetAsync("https://api.github.com/repos/celesteeverstar/deepseek-study/releases?per_page=30",ct)){
                response.EnsureSuccessStatusCode();
                return Latest(await response.Content.ReadAsStringAsync());
            }
        }
    }
}
static partial class Store {
    static string UpdatesPath=>System.IO.Path.Combine(Root,"update-check.txt");
    internal static string UpdateDay(){
        try{return File.ReadAllText(UpdatesPath).Trim();}catch(IOException){return "";}catch(UnauthorizedAccessException){return "";}
    }
    internal static void UpdateDay(string day){
        Directory.CreateDirectory(Root);
        Atomic(UpdatesPath,Encoding.UTF8.GetBytes(day));
    }
}

partial class Study {
    readonly CancellationTokenSource updateStop=new CancellationTokenSource();
    static string DayCode()=>DateTime.UtcNow.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
    async void StartupCheck(object sender,EventArgs args){
        ContentRendered-=StartupCheck;
        if(data.LocalOnly||Lab.Current!=null)return;
        try{
            var last=Store.UpdateDay();
            if(last==""||last==DayCode())return;
            Store.UpdateDay(DayCode());
            var tag=await StudyUpdates.Check(updateStop.Token);
            if(tag!=null&&!updateStop.IsCancellationRequested&&Store.UpdateDay()!=""&&!data.LocalOnly&&Lab.Current==null&&IsVisible){
                if(MessageBox.Show(this,Lang.Format("发现新版 {0}，是否打开 GitHub 发布页？",tag),Lang.Get("检查更新"),
                    MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)==MessageBoxResult.Yes)OpenRelease(tag);
            }
        }catch(Exception){/* An optional startup check must never interrupt a lesson on network failure. */}
    }
    void OpenRelease(string tag){
        var url=StudyUpdates.Link(tag);
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}
        catch{MessageBox.Show(this,Lang.Get("无法打开浏览器，请在地址栏输入")+" "+url);}
    }
    FrameworkElement UpdatesRow(){
        var note=T("",13,muted);
        var auto=new CheckBox{Content=T(Lang.Get("启动时检查 GitHub 更新（每天最多一次）"),13,muted),IsChecked=Store.UpdateDay()!="",VerticalAlignment=VerticalAlignment.Center};
        auto.Click+=(s,e)=>{
            try{Store.UpdateDay(auto.IsChecked==true?"enabled":"");note.Text="";}
            catch{auto.IsChecked=Store.UpdateDay()!="";note.Text=Lang.Get("未能写入本地文件，请检查磁盘空间与写入权限。");}
        };
        string newer=null;
        var open=ActionBtn(Lang.Get("查看新版"),()=>OpenRelease(newer),false);
        open.Visibility=Visibility.Collapsed;
        Button check=null;
        check=ActionBtn(Lang.Get("检查更新"),async ()=>{
            check.IsEnabled=false;open.Visibility=Visibility.Collapsed;
            note.Text=Lang.Get("正在检查 GitHub…");
            try{
                newer=await StudyUpdates.Check(updateStop.Token);
                note.Text=newer==null?Lang.Get("没有找到更高版本。"):Lang.Format("发现新版 {0}",newer);
                if(newer!=null)open.Visibility=Visibility.Visible;
            }catch{note.Text=Lang.Get("未能检查更新，请稍后重试或访问项目主页。");}
            finally{check.IsEnabled=true;}
        },false);
        if(data.LocalOnly||Lab.Current!=null){check.IsEnabled=auto.IsEnabled=false;note.Text=Lang.Get("当前模式不联网。");}
        return Col(Wrap(M(T(StudyUpdates.Current,13,blue,true),0,8),check,open,M(auto,0,8)),note);
    }

    bool Components(){
        if(pending!=null||mic!=null)return false;
        bool tested=false;
        Modal(Lang.Get("组件管理"),s=>{
            string root=SpeechPackages.Root;
            var defaults=new VoiceConfig();
            string[] Missing()=>SpeechPackages.Missing(root,defaults);
            var state=T("",14,ink,true);
            var info=T("",13,muted);
            Button install=null;
            void Refresh(){
                var missing=Missing();
                if(install!=null)install.Content=Row(T(Lang.Get(missing.Length==0?"修复组件":"一键安装"),14,white,true));
                state.Text=missing.Length==0?Lang.Get("基础文件已找到，可测试语音。"):Lang.Format("缺少 {0}",string.Join(", ",missing));
            }
            Refresh();
            async Task Test(CancellationToken ct){
                tested=false;
                info.Text=Lang.Get("正在加载模型并测试合成…");
                try{
                    await SpeechEngine.Local(defaults,"Sunday",null,ct,guide:true);
                    await SpeechEngine.Local(defaults,"Sunday",null,ct,probe:true);
                    ct.ThrowIfCancellationRequested();
                    info.Text=Lang.Get("音标、朗读和发音评测均已通过。");
                    tested=true;
                }catch{info.Text="";throw;}
            }
            install=ActionBtn(Lang.Get(Missing().Length==0?"修复组件":"一键安装"),()=>s.Run(async ct=>{
                if(!RuntimeAvailable()){s.Note.Text=Lang.Get("缺少运行库。请安装微软 x64 运行库后复查。");return;}
                tested=false;
                info.Text=Lang.Get("正在安装语音组件…");
                bool applying=true;
                var progress=new Progress<string>(x=>{if(applying&&!ct.IsCancellationRequested)info.Text=x;});
                try{
                    await Task.Run(()=>SpeechPackages.Install(root,progress,ct),ct);
                }catch(Exception ex){
                    info.Text="";
                    ct.ThrowIfCancellationRequested();
                    var message=ex is InvalidDataException?Lang.Get("文件校验失败，未应用更改。"):
                        ex is UnauthorizedAccessException||ex is IOException?Lang.Get("无法写入组件，请检查剩余空间、目录权限或文件占用。"):
                        Lang.Get("下载未完成，请检查网络后重试。");
                    throw new InvalidOperationException(message);
                }finally{applying=false;Refresh();}
                s.Note.Text="";
                await Test(ct);
            }));
            install.IsEnabled=!data.LocalOnly&&Lab.Current==null;
            var test=ActionBtn(Lang.Get("测试语音"),()=>s.Run(Test),false);
            s.Add(Card(Col(T(Lang.Get("英语朗读与评测"),18,ink,true),M(state,0,8),M(info,0,8)),light,16),
                T(Lang.Get("安装或修复会从 Python、PyPI、Hugging Face 和 GitHub 下载约 435 MB，校验后补齐默认文件。已有的合格模型会复用。"),13,muted),
                T(Lang.Get("测试使用内置例句和默认模型，不录音，不上传学习内容。"),13,muted),
                Wrap(install,test,ActionBtn(Lang.Get("关闭"),s.Close,false)));
            if(!install.IsEnabled)s.Add(T(Lang.Get("当前模式不联网。"),13,warn));
            if(!RuntimeAvailable())s.Add(ActionBtn(Lang.Get("微软下载"),()=>{
                try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://aka.ms/vc14/vc_redist.x64.exe"){UseShellExecute=true});}
                catch{s.Note.Text="https://aka.ms/vc14/vc_redist.x64.exe";}
            },false));
        },490,680);
        return tested;
    }
}
