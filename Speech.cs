using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using static Art;
using FilePath=System.IO.Path;

public class VoiceConfig {
    public string Tts="",Detector="",Voice="af_heart",Mode="本地检测",Url="",Model="",Key="";
    public static readonly string[] Voices={"af_heart","am_michael","bf_emma"};
    public static readonly string[] Names={"美音 · Heart","美音 · Michael","英音 · Emma"};
    public string VoiceName()=>Names[Math.Max(0,Array.IndexOf(Voices,Voice))];
    public bool Remote()=>Mode!="本地检测";
    public string Info()=>Lang.Get(VoiceName())+"   ·   "+(Remote()?Lang.Get(Mode):Detector==""?Lang.Get("本地 pronunciation-en"):FilePath.GetFileName(Detector));
}

sealed class Microphone:IDisposable {
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct Format {public ushort tag,channels;public uint rate,bytes;public ushort align,bits,ext;}
    [StructLayout(LayoutKind.Sequential)]
    struct Header {public IntPtr data;public uint length,recorded;public UIntPtr user;public uint flags,loops;public IntPtr next,reserved;}
    [DllImport("winmm.dll")]static extern uint waveInOpen(out IntPtr h,uint device,ref Format format,IntPtr callback,IntPtr instance,uint flags);
    [DllImport("winmm.dll")]static extern uint waveInPrepareHeader(IntPtr h,IntPtr p,int n);
    [DllImport("winmm.dll")]static extern uint waveInAddBuffer(IntPtr h,IntPtr p,int n);
    [DllImport("winmm.dll")]static extern uint waveInStart(IntPtr h);
    [DllImport("winmm.dll")]static extern uint waveInReset(IntPtr h);
    [DllImport("winmm.dll")]static extern uint waveInClose(IntPtr h);
    [DllImport("winmm.dll")]static extern uint waveInUnprepareHeader(IntPtr h,IntPtr p,int n);
    const int Max=32000*30;
    readonly int size=Marshal.SizeOf(typeof(Header));
    IntPtr handle,pcm,header;
    static void Check(uint status){if(status!=0)throw new InvalidOperationException(Lang.Get("无法使用麦克风，请检查 Windows 麦克风权限和默认输入设备。"));}
    public Microphone(){
        var fmt=new Format{tag=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};
        try{
            Check(waveInOpen(out handle,uint.MaxValue,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
            pcm=Marshal.AllocHGlobal(Max);header=Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(new Header{data=pcm,length=Max},header,false);
            Check(waveInPrepareHeader(handle,header,size));Check(waveInAddBuffer(handle,header,size));Check(waveInStart(handle));
        }catch{Dispose();throw;}
    }
    public byte[] Finish(){
        Check(waveInReset(handle));
        var n=(int)Marshal.PtrToStructure<Header>(header).recorded;
        if(n<9600||n>Max)throw new InvalidOperationException(Lang.Get("录音太短，请重新跟读。"));
        var raw=new byte[n];Marshal.Copy(pcm,raw,0,n);
        using(var ms=new MemoryStream())
        using(var w=new BinaryWriter(ms)){
            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(16000);w.Write(32000);w.Write((short)2);w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));w.Write(n);w.Write(raw);return ms.ToArray();
        }
    }
    public void Dispose(){
        if(handle!=IntPtr.Zero){
            waveInReset(handle);if(header!=IntPtr.Zero)waveInUnprepareHeader(handle,header,size);
            waveInClose(handle);handle=IntPtr.Zero;
        }
        if(pcm!=IntPtr.Zero)Marshal.FreeHGlobal(pcm);
        if(header!=IntPtr.Zero)Marshal.FreeHGlobal(header);
        pcm=header=IntPtr.Zero;
    }
}

static class SpeechEngine {
    public class Word {
        public string word{get;set;}
        public string ipa{get;set;}
        public string issue{get;set;}
    }
    public class Result {
        public string audio{get;set;}
        public string result{get;set;}
        public string error{get;set;}
        public string ipa{get;set;}
        public int score{get;set;}
        public Word[] words{get;set;}
    }
    static JavaScriptSerializer Json()=>new JavaScriptSerializer{MaxJsonLength=12582912};
    public static async Task<Result> Local(VoiceConfig cfg,string text,byte[] samples,CancellationToken stop,bool guide=false,double speed=1,bool probe=false,bool japanese=false){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string py=FilePath.Combine(root,@"Speech\Runtime\python.exe");
        SpeechPackages.Require(root,cfg,guide||japanese,!guide&&!japanese&&samples==null,samples!=null||(probe&&!cfg.Remote()));
        string model=samples==null?cfg.Tts:cfg.Detector;
        var input=Json().Serialize(new{action=japanese?"japanese":probe?"probe":guide?"guide":samples==null?"speak":"assess",text,model,voice=cfg.Voice,speed,audio=samples==null?"":Convert.ToBase64String(samples),detector=probe?cfg.Detector:null,remote=cfg.Remote()});
        using(var p=new Process{StartInfo=new ProcessStartInfo(py,"-B -X utf8 voice.py"){
            WorkingDirectory=root,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,
            RedirectStandardError=true,CreateNoWindow=true,StandardOutputEncoding=Encoding.UTF8
        }})
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop)){
            timeout.CancelAfter(TimeSpan.FromSeconds(90));p.Start();
            using(timeout.Token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}})){
                var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
                var raw=Encoding.UTF8.GetBytes(input);
                await p.StandardInput.BaseStream.WriteAsync(raw,0,raw.Length,timeout.Token);
                p.StandardInput.Close();
                var output=await stdout;await stderr;timeout.Token.ThrowIfCancellationRequested();
                var r=Json().Deserialize<Result>(output);
                if(r==null||string.IsNullOrWhiteSpace(r.audio??r.result??r.ipa??r.error))throw new InvalidOperationException(Lang.Get("语音引擎未返回结果，请检查运行库和模型。"));
                if(!string.IsNullOrEmpty(r.error)){
                    if(r.error.StartsWith("本地语音文件不完整"))throw new InvalidOperationException(Lang.Get("语音文件无法加载。请在「组件管理」中修复，并检查自定义模型路径。"));
                    throw new InvalidOperationException(r.error);
                }
                if(guide)LearnerIpa.Apply(r,text,cfg);
                return r;
            }
        }
    }
    public static Uri TranscriptionUrl(string address){
        var url=address.Trim().TrimEnd('/');
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||Ai.Local(url))
            throw new InvalidOperationException(Lang.Get("请填写语音服务的 HTTPS 基础地址。"));
        return new Uri(url.EndsWith("/audio/transcriptions")?url:url+"/audio/transcriptions");
    }
    public class Transcript {public string text{get;set;}}
    public static async Task<string> Transcribe(VoiceConfig cfg,byte[] wav,CancellationToken ct){
        using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}))
        using(var body=new MultipartFormDataContent()){
            client.Timeout=TimeSpan.FromSeconds(55);client.MaxResponseContentBufferSize=1048576;
            client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",cfg.Key);
            var clip=new ByteArrayContent(wav);clip.Headers.ContentType=new MediaTypeHeaderValue("audio/wav");
            body.Add(clip,"file","english.wav");body.Add(new StringContent(cfg.Model),"model");body.Add(new StringContent("en"),"language");
            using(var res=await client.PostAsync(TranscriptionUrl(cfg.Url),body,ct)){
                var raw=await res.Content.ReadAsStringAsync();
                if(!res.IsSuccessStatusCode)throw Ai.Failure((int)res.StatusCode,raw);
                var text=Json().Deserialize<Transcript>(raw)?.text;
                if(string.IsNullOrWhiteSpace(text))throw new InvalidOperationException(Lang.Get("云端未识别到文本。"));
                return text;
            }
        }
    }
}

partial class Study {
    Microphone mic;
    DispatcherTimer recordTimer;
    SoundPlayer player;
    MemoryStream playStream;
    void StopSound(){player?.Stop();player?.Dispose();player=null;playStream?.Dispose();playStream=null;}
    void StopVoice(){
        recordTimer?.Stop();recordTimer=null;mic?.Dispose();mic=null;StopSound();
    }
    void PlayAudio(byte[] bytes){
        StopSound();playStream=new MemoryStream(bytes);player=new SoundPlayer(playStream);player.Load();player.Play();
    }
    Border VoicePanel(){
        return Card(Pair(Col(T(Lang.Get("英语语音"),17,ink,true),M(Short(data.Voice.Info(),13,muted,false,320),0,7)),
            Wrap(ActionBtn(Lang.Get("组件管理"),()=>Components(),false),ActionBtn(Lang.Get("语音模型"),VoiceSettings,false))));
    }
    void VoiceSettings(){
        if(pending!=null||mic!=null)return;
        var old=data.Voice;
        string tts=old.Tts,detector=old.Detector,voice=old.Voice;
        var dialog=OptionDialog(Lang.Get("英语语音 · 朗读与检测"),735);
        var select=new ComboBox{ItemsSource=VoiceConfig.Names.Select(Lang.Get).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(VoiceConfig.Voices,voice)),Padding=new Thickness(8),FontSize=14};
        var source=new ComboBox{ItemsSource=(data.LocalOnly?new[]{"本地检测"}:new[]{"本地检测","云端识音"}).Select(Lang.Get).ToArray(),SelectedIndex=!data.LocalOnly&&old.Remote()?1:0,Padding=new Thickness(8),FontSize=14};
        var url=Field(old.Url);var key=SecretField();var model=Field(old.Model,180);var note=T("",13,warn);
        url.TextChanged+=(s,e)=>{key.Clear();model.Clear();};
        var remote=Col(T(Lang.Get("语音 API 基础地址（兼容 /audio/transcriptions）")),M(url,0,4,0,9),
            T(Lang.Get("识音模型 ID")),M(model,0,4,0,9),T(Lang.Get("语音专用密钥，地址未变时留空沿用")),M(key,0,4,0,9),
            T(Lang.Get("仅在你确认发送时上传录音。云端提供转写，音素检测仍在本机完成。"),13,warn));
        void Toggle(){remote.Visibility=source.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;}
        source.SelectionChanged+=(s,e)=>Toggle();Toggle();
        FrameworkElement FileRow(bool read){
            string Label(){string path=read?tts:detector;return path!=""?FilePath.GetFileName(path):read?"Kokoro-82M":"pronunciation-en";}
            var value=Short(Label(),13,blue,true,250);
            var browse=ActionBtn(Lang.Get("选模型"),()=>{
                var pick=new OpenFileDialog{Filter=Lang.Get("ONNX 模型|*.onnx"),Title=read?Lang.Get("选择兼容 Kokoro-82M 的权重"):Lang.Get("选择兼容 pronunciation-en 的权重")};
                if(pick.ShowDialog(dialog)!=true)return;
                if(!System.Text.RegularExpressions.Regex.IsMatch(pick.FileName,@"^[a-zA-Z]:\\")){note.Text=Lang.Get("请选择本机模型。");return;}
                if(read)tts=pick.FileName;else detector=pick.FileName;
                value.Text=Label();value.ToolTip=pick.FileName;
            },false);
            var reset=ActionBtn(Lang.Get("内置"),()=>{if(read)tts="";else detector="";value.Text=Label();value.ToolTip=null;},false);
            return Pair(Col(T(read?Lang.Get("朗读模型"):Lang.Get("发音检测模型"),14,ink,true),value),Row(browse,M(reset,8)));
        }
        var save=ActionBtn(Lang.Get("保存"),()=>{
            try{
                bool online=source.SelectedIndex==1;
                string endpoint=url.Text.Trim(),secret=key.Password.Trim();
                if(endpoint==old.Url&&secret=="")secret=old.Key;
                if(online){
                    SpeechEngine.TranscriptionUrl(endpoint);
                    if(model.Text.Trim()==""||secret=="")throw new InvalidOperationException(Lang.Get("请填写识音模型和语音密钥。"));
                }
                data.Voice=new VoiceConfig{Tts=tts,Detector=detector,Voice=VoiceConfig.Voices[select.SelectedIndex],Mode=online?"云端识音":"本地检测",
                    Url=endpoint,Model=model.Text.Trim(),Key=secret};
                Store.Write(data);dialog.Close();
            }catch(Exception ex){data.Voice=old;note.Text=ex is InvalidOperationException?ex.Message:Lang.Get("无法保存语音配置。");}
        });
        var form=Col(T(Lang.Get("本地语音模型"),19,ink,true),M(T(Lang.Get("替换文件需要与内置模型的输入、输出和词表一致。只使用可信的 ONNX 文件。"),13,muted),0,6,0,14),
            FileRow(true),M(FileRow(false),0,12),M(T(Lang.Get("示范音色"),14,ink,true),0,15,0,6),select,
            M(T(Lang.Get("跟读识别方式"),14,ink,true),0,15,0,6),source,M(remote,0,12),note,M(Row(save,M(ActionBtn(Lang.Get("取消"),dialog.Close,false),10)),0,14));
        dialog.Content=Scroll(M(form,26,24,26,24));dialog.ShowDialog();
        if(old!=data.Voice)Draw();
    }
}
