using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Windows.Media.Ocr;
using static Art;
using Disk=System.IO.File;

static partial class Store {
    // Read a detached copy. Store.Read would replace the active list of accounts.
    public static void ProbeStorage(string path) {
        byte[] raw=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        string json=Encoding.UTF8.GetString(raw);
        var records=json.TrimStart().StartsWith("[")?Json().Deserialize<List<Data>>(json):new List<Data>{Json().Deserialize<Data>(json)};
        if(records==null||records.Count==0||records.Any(x=>x==null))throw new InvalidDataException();
        string test=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),"probe-"+Guid.NewGuid().ToString("N")+".tmp");
        using(var fs=new FileStream(test,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,128,FileOptions.DeleteOnClose)){
            fs.WriteByte(42);fs.Flush(true);fs.Position=0;
            if(fs.ReadByte()!=42)throw new IOException();
        }
    }
}

partial class Study {
    Border WelcomeSteps(int step){
        string[] stages={Lang.Get("创建档案"),Lang.Get("选择方向"),Lang.Get("连接模型"),Lang.Get("基础测评")};
        var steps=Row();
        for(int i=0;i<stages.Length;i++){
            bool current=i+1==step;
            if(i!=0)steps.Children.Add(M(T("›",15,muted),10,0,10));
            steps.Children.Add(current? (FrameworkElement)Tag((i+1)+"  "+stages[i],blue,"FFFFFF"):
                T((i+1<step?"✓  ":(i+1)+"  ")+stages[i],13,i+1<step?blue:muted));
        }
        var tip=new[]{Lang.Get("先取个昵称。档案保存在本机，已有用户可从左下角切换。"),
            Lang.Get("按在读年级学习，或在「项目专精」选择一个或多个备考目标。"),
            Lang.Get("准备好自己的 API 密钥，填入后检测连接。云端可能收费，也可在「切换模型」中使用本机服务。"),
            Lang.Get("模型已配置。完成一次基础测评后，就能进入首页。作答进度会自动保存。")};
        return M(Card(Col(FitRow(steps),M(T(tip[step-1],13,muted),0,8)),light,15,14,null),0,0,0,12);
    }

    static bool RuntimeAvailable(){
        string system=Environment.GetFolderPath(Environment.SpecialFolder.System);
        return new[]{"msvcp140.dll","msvcp140_1.dll","vcruntime140.dll","vcruntime140_1.dll"}
            .All(f=>Disk.Exists(System.IO.Path.Combine(system,f)));
    }
    static string OcrStatus(){
        var tags=OcrEngine.AvailableRecognizerLanguages.Where(l=>OcrEngine.TryCreateFromLanguage(l)!=null).Select(l=>l.LanguageTag).ToList();
        return tags.Count==0?Lang.Get("未检测到 OCR。请在语言选项中安装简体中文或英语的光学字符识别组件。"):
            Lang.Get("可用语言")+"  "+string.Join("、",tags)+(tags.Any(t=>t.StartsWith("zh"))?"":Lang.Get("。中文识题需添加中文 OCR。"));
    }
    async Task<string> CheckApiOnly(CancellationToken ct){
        var p=data.Api();
        if(p==null)throw new InvalidOperationException(Lang.Get("请先在设置中连接教学模型。"));
        var reply=await ToolsAI.Use(data,"连接检测",new List<Turn>{new Turn("user","Reply OK.")},ct,test:p);
        ct.ThrowIfCancellationRequested();
        if(data.Api()!=p)throw new OperationCanceledException();
        verified=p;reported=reply.Model;recentTest=Lang.Get("连接正常");
        return Lang.Get("连接成功")+"  "+reply.Model;
    }

    void DiagnosticsPanel(){
        if(pending!=null||Lab.Current!=null)return;
        Modal(Lang.Get("环境诊断与修复"),s=>{
            void Open(string uri){
                try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}
                catch{s.Note.Text=Lang.Get("无法打开，请手动访问")+" "+uri;}
            }
            TextBlock Item(string title,string first,string name,Action action){
                var value=T(first,13,muted);
                s.Add(Card(Pair(Col(T(title,16,ink,true),M(value,0,5,10)),ActionBtn(name,action,false)),white,15,13));
                return value;
            }
            void Status(TextBlock text,string message,bool ok){
                text.Text=message;text.Foreground=B(ok?"137557":warn);
            }
            s.Add(T(Lang.Get("本机检查不联网、不录音。只有点击「检测 API」才向当前模型发送一条简短测试，可能产生少量费用。"),13,muted));
            var db=Item(Lang.Get("学习数据库"),Lang.Get("待检查"),Lang.Get("备份与恢复"),()=>{s.Close();BackupPanel();});
            var ocr=Item(Lang.Get("截图识题 · OCR"),Lang.Get("待检查"),Lang.Get("语言设置"),()=>Open("ms-settings:regionlanguage"));
            var vc=Item("Visual C++ x64",Lang.Get("待检查"),Lang.Get("微软下载"),()=>Open("https://aka.ms/vc14/vc_redist.x64.exe"));
            var voice=Item(Lang.Get("英语朗读与评测"),Lang.Get("待检查"),Lang.Get("语音设置"),()=>{s.Close();VoiceSettings();});
            TextBlock api=null;
            api=Item(Lang.Get("教学 API"),data.Api()==null?Lang.Get("尚未配置。返回设置输入密钥。"):Lang.Get("已配置")+" "+data.Api().Model+Lang.Get("，尚未发起本次检测。"),data.Api()==null?Lang.Get("配置连接"):Lang.Get("检测 API"),()=>{
                if(data.Api()==null){s.Close();Go(5);return;}
                s.Run(async ct=>{
                    try{Status(api,await CheckApiOnly(ct),true);}
                    catch(Exception e){if(!ct.IsCancellationRequested)verified=null;Status(api,ct.IsCancellationRequested?Lang.Get("已取消检测。"):Ai.Explain(e),false);}
                });
            });
            void Refresh(){
                s.Run(async ct=>{
                    var path=Store.FilePath;
                    try{await Task.Run(()=>Store.ProbeStorage(path),ct);Status(db,Lang.Get("数据可解密，目录可读写。"),true);}
                    catch(OperationCanceledException){throw;}
                    catch{Status(db,Lang.Get("未通过。请检查磁盘、目录权限及备份，保留原文件。"),false);}
                    ct.ThrowIfCancellationRequested();
                    try{var detail=OcrStatus();Status(ocr,detail,detail.StartsWith(Lang.Get("可用语言"))&&!detail.Contains(Lang.Get("需添加")));}
                    catch{Status(ocr,Lang.Get("无法启动识别引擎，请检查 Windows 语言组件。"),false);}
                    bool hasVc=RuntimeAvailable();
                    Status(vc,hasVc?Lang.Get("已找到语音所需的运行库文件。"):Lang.Get("缺少运行库。请安装微软 x64 运行库后复查。"),hasVc);
                    var rootDir=AppDomain.CurrentDomain.BaseDirectory;
                    if(!Disk.Exists(System.IO.Path.Combine(rootDir,"voice.py"))||!Disk.Exists(System.IO.Path.Combine(rootDir,@"Speech\Runtime\python.exe"))){
                        Status(voice,Lang.Get("未安装可选语音。重新运行安装器并勾选英语朗读与跟读评测。"),false);return;
                    }
                    voice.Text=Lang.Get("正在加载模型并测试合成…");
                    try{var r=await SpeechEngine.Local(data.Voice,"Hello",null,ct,probe:true);Status(voice,r.result,true);}
                    catch(Exception){ct.ThrowIfCancellationRequested();Status(voice,Lang.Get("未通过。检查运行库、自定义模型路径，或重跑安装器补装语音。"),false);}
                });
            }
            s.Add(Wrap(ActionBtn(Lang.Get("重新检查本机"),Refresh),ActionBtn(Lang.Get("获取安装器"),()=>Open("https://github.com/celesteeverstar/deepseek-study/releases"),false),
                ActionBtn(Lang.Get("返回设置"),()=>s.Close(),false)));
            s.Window.Loaded+=(sender,args)=>Refresh();
        },704,710);
    }
}

