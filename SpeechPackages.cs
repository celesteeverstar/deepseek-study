using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// The installed and portable builds use the same pinned assets as Inno Setup.
static class SpeechPackages {
    internal static string Root=>AppDomain.CurrentDomain.BaseDirectory;
    static readonly string[] Runtime={@"Speech\Runtime\python.exe",@"Speech\Runtime\python312.dll",@"Speech\Runtime\python312.zip",@"Speech\Runtime\python312._pth"};
    static bool Present(string path)=>File.Exists(path)&&new FileInfo(path).Length>0;
    static bool PythonReady(string root){
        if(!Runtime.All(f=>Present(Path.Combine(root,f))))return false;
        try{return File.ReadLines(Path.Combine(root,Runtime[3])).Any(x=>x.Trim()=="packages");}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static string[] Missing(string root,VoiceConfig cfg,bool guide=false,bool speak=true,bool assess=true){
        var missing=new List<string>();
        bool Has(string file)=>Present(Path.Combine(root,file));
        bool Package(string name)=>Has(@"Speech\Runtime\packages\"+name);
        if(!Has("voice.py"))missing.Add("voice.py");
        if(!PythonReady(root))missing.Add("Python 3.12");
        if(!Package(@"numpy\__init__.py")||!Package(@"numpy\_core\_multiarray_umath.cp312-win_amd64.pyd"))missing.Add("NumPy");
        if(!Package(@"onnxruntime\__init__.py")||!Package(@"onnxruntime\capi\onnxruntime_pybind11_state.pyd"))missing.Add("ONNX Runtime");
        if(guide||speak){
            if(!Package(@"espeakng_loader\espeak-ng.dll")||!Package(@"espeakng_loader\espeak-ng-data\phondata"))missing.Add("eSpeak NG");
        }
        if(speak){
            if((string.IsNullOrEmpty(cfg.Tts)&&!Has(@"Speech\Kokoro\model_quantized.onnx"))||!Has(@"Speech\Kokoro\tokens.json")||!Has(@"Speech\Kokoro\"+cfg.Voice+".bin"))
                missing.Add(Lang.Get("朗读模型或音色"));
        }
        if(assess&&((string.IsNullOrEmpty(cfg.Detector)&&!Has(@"Speech\Pronunciation\model.int8.onnx"))||!Has(@"Speech\Pronunciation\cmudict.dict")||!Has(@"Speech\Pronunciation\vocab.json")))
            missing.Add(Lang.Get("发音评测模型或词典"));
        return missing.ToArray();
    }
    internal static string Message(string[] missing)=>Lang.Format("缺少 {0}。请打开「组件管理」补齐本地英语语音。",string.Join(", ",missing));
    internal static void Require(string root,VoiceConfig cfg,bool guide,bool speak,bool assess){
        var missing=Missing(root,cfg,guide,speak,assess);
        if(missing.Length>0)throw new InvalidOperationException(Message(missing));
        foreach(var f in new[]{speak?cfg.Tts:null,assess?cfg.Detector:null})
            if(!string.IsNullOrEmpty(f)&&!Present(f))throw new InvalidOperationException(Lang.Get("找不到自定义模型。请在「语音模型」中重新选择文件或恢复默认。"));
    }

    internal sealed class Asset {
        internal string Url,Hash,Target;
        internal Asset(string url,string hash,string target){Url=url;Hash=hash;Target=target;}
    }
    static Stream Resource(string name)=>typeof(SpeechPackages).Assembly.GetManifestResourceStream(name)??throw new InvalidDataException(name);
    internal static List<Asset> Assets(){
        var list=new List<Asset>();
        using(var reader=new StreamReader(Resource("speech-files.iss"))){
            foreach(Match m in Regex.Matches(reader.ReadToEnd(),@"FetchAsset\('(https://[^']+)', '[^']+', '([a-fA-F0-9]{64})', '([^']*)'"))
                list.Add(new Asset(m.Groups[1].Value,m.Groups[2].Value,m.Groups[3].Value));
        }
        if(list.Count!=18||list.Count(x=>x.Target=="")!=5)throw new InvalidDataException("speech-files.iss");
        list.Add(new Asset("https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip",
            "4ACBED6DD1C744B0376E3B1CF57CE906F9DC9E95E68824584C8099A63025A3C3","Runtime"));
        return list;
    }
    static bool Matches(string path,string hash){
        if(!Present(path))return false;
        using(var stream=File.OpenRead(path))
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").Equals(hash,StringComparison.OrdinalIgnoreCase);
    }
    static async Task Fetch(HttpClient client,string url,string path,CancellationToken ct,Action<long> report){
        var uri=new Uri(url);
        for(int hop=0;hop<7;hop++){
            if(uri.Scheme!="https"||uri.UserInfo.Length!=0)throw new HttpRequestException();
            using(var res=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct)){
                if((int)res.StatusCode>=300&&(int)res.StatusCode<400&&res.Headers.Location!=null){
                    uri=new Uri(uri,res.Headers.Location);continue;
                }
                res.EnsureSuccessStatusCode();
                using(var input=await res.Content.ReadAsStreamAsync())
                using(var reg=ct.Register(()=>input.Dispose()))
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var buf=new byte[131072];long total=0,last=0;
                    int n;
                    while((n=await input.ReadAsync(buf,0,buf.Length,ct))>0){
                        total+=n;if(total>512L*1024*1024)throw new InvalidDataException();
                        await output.WriteAsync(buf,0,n,ct);
                        if(total-last>=1048576){report(total);last=total;}
                    }
                }
                return;
            }
        }
        throw new HttpRequestException();
    }
    static void Extract(string zip,string folder,CancellationToken ct){
        // Normalize wheel separators before using Windows extended-length paths.
        using(var archive=ZipFile.OpenRead(zip)){
            foreach(var entry in archive.Entries){
                ct.ThrowIfCancellationRequested();
                string name=entry.FullName.Replace('/','\\');
                if(Path.IsPathRooted(name)||name.Contains(":")||name.Split('\\').Any(x=>x==".."||x=="."))throw new InvalidDataException();
                if(name.EndsWith("\\"))continue;
                string file=Path.Combine(folder,name);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                entry.ExtractToFile(file);
            }
        }
    }
    static void CheckLinks(string root,string file){
        for(var path=Path.GetFullPath(file);!string.Equals(path,root,StringComparison.OrdinalIgnoreCase);path=Path.GetDirectoryName(path)){
            if(path==null)throw new IOException();
            if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        }
    }
    // Commit only after all downloads pass SHA-256. Roll back replaced files on write errors.
    static void Commit(string root,string payload,string backup){
        var changes=new Stack<Tuple<string,string>>();
        try{
            foreach(string file in Directory.GetFiles(payload,"*",SearchOption.AllDirectories)){
                string rel=file.Substring(payload.Length+1),dest=Path.Combine(root,rel),old=Path.Combine(backup,rel);
                CheckLinks(root,dest);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                if(File.Exists(dest)){
                    Directory.CreateDirectory(Path.GetDirectoryName(old));
                    File.Replace(file,dest,old);
                }else{File.Move(file,dest);old=null;}
                changes.Push(Tuple.Create(dest,old));
            }
        }catch{
            foreach(var change in changes){
                if(change.Item2==null)File.Delete(change.Item1);
                else File.Replace(change.Item2,change.Item1,null);
            }
            throw;
        }
    }
    static int busy;
    internal static async Task Install(string folder,IProgress<string> progress,CancellationToken ct,
        Func<Asset,string,CancellationToken,Action<long>,Task> fetch=null){
        var root=Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
        // ONNX wheels contain deep package paths even on a normal Windows desktop.
        if(root.Length>=3&&root[1]==':')root=@"\\?\"+root;
        string tmp=Path.Combine(root,".speech-"+Guid.NewGuid().ToString("N").Substring(0,16));
        string payload=Path.Combine(tmp,"new"),speech=Path.Combine(payload,"Speech"),backup=Path.Combine(tmp,"backup");
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException(Lang.Get("正在安装语音组件…"));
        bool committed=false;
        try{
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(speech);
            using(var stream=Resource("voice.py"))
            using(var worker=File.Create(Path.Combine(payload,"voice.py")))stream.CopyTo(worker);
            var assets=Assets();
            using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
                client.DefaultRequestHeaders.UserAgent.ParseAdd("deepseek-study/1.0");
                client.Timeout=TimeSpan.FromMinutes(2);
                int i=0;
                foreach(var a in assets){
                    ct.ThrowIfCancellationRequested();i++;
                    var label=i+" / "+assets.Count+"   "+Path.GetFileName(new Uri(a.Url).AbsolutePath);
                    progress.Report(label);
                    var target=Path.Combine(root,"Speech",a.Target);
                    if(a.Target=="Runtime"&&PythonReady(root))continue;
                    if(a.Target!=""&&Matches(target,a.Hash))continue;
                    string path=Path.Combine(tmp,i+".zip");
                    Action<long> report=n=>progress.Report(label+"   "+n/1048576+" MB");
                    if(fetch==null){
                        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                            timeout.CancelAfter(TimeSpan.FromMinutes(20));
                            await Fetch(client,a.Url,path,timeout.Token,report);
                        }
                    }else await fetch(a,path,ct,report);
                    ct.ThrowIfCancellationRequested();
                    if(!Matches(path,a.Hash))throw new InvalidDataException(Lang.Get("文件校验失败，未应用更改。"));
                    if(a.Target==""||a.Target=="Runtime"){
                        var dest=Path.Combine(speech,a.Target==""?@"Runtime\packages":"Runtime");
                        Extract(path,dest,ct);
                        File.Delete(path);
                        if(a.Target=="Runtime")File.AppendAllText(Path.Combine(dest,"python312._pth"),"\r\npackages\r\n");
                    }else{
                        var dest=Path.Combine(speech,a.Target);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        File.Move(path,dest);
                    }
                }
            }
            ct.ThrowIfCancellationRequested();
            progress.Report(Lang.Get("正在应用已校验的文件…"));
            Commit(root,payload,backup);
            committed=true;
        }finally{
            try{
                if(Directory.Exists(tmp)&&(committed||!Directory.Exists(backup)||!Directory.EnumerateFiles(backup,"*",SearchOption.AllDirectories).Any()))
                    Directory.Delete(tmp,true);
            }catch(IOException){}catch(UnauthorizedAccessException){}
            Interlocked.Exchange(ref busy,0);
        }
    }
}
