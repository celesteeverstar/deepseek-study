using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Art;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Study {
    bool readingPane;
    int lineIndex;
    double readSpeed=1;
    readonly List<(string text,string translation,string source)> linesToRead=new List<(string,string,string)>();
    internal static bool EnglishArea(int grade,string area){
        if(grade<=12)return area=="英语";
        return Regex.IsMatch(Learning.NameOf(grade),"英语|雅思|托福|PETS|剑桥");
    }
    static string[] EnglishLines(string reply){
        return Regex.Matches(reply??"",@"[a-zA-Z]+(?:['’-][a-zA-Z]+)*(?:[ ,\t]+[a-zA-Z]+(?:['’-][a-zA-Z]+)*)*[.?!]?")
            .Cast<Match>().Select(m=>Regex.Replace(m.Value,@"\s+"," ")).Where(s=>s.Length>=2&&s.Length<=230&&!Regex.IsMatch(s,@"^[A-D][.]?$"))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToArray();
    }
    void LeaveReading(){
        if(!readingPane)return;
        StopVoice();readingPane=false;lineIndex=0;translations.Clear();linesToRead.Clear();readSpeed=1;
    }
    void BeginReading(string picked=null){
        if(page!=1||pending!=null||!EnglishArea(data.Grade,subject))return;
        LeaveReading();
        readingPane=true;
        void Add(string text,string translation,string source="日常表达"){
            if(!linesToRead.Any(x=>x.text.Equals(text,StringComparison.OrdinalIgnoreCase)))linesToRead.Add((text,translation,source));
        }
        if(picked!=null)Add(picked,"","课堂例句");
        foreach(var line in current.Turns.Where(t=>t.role=="assistant").Reverse().Take(10)
                .SelectMany(t=>EnglishLines(t.content)).OrderByDescending(s=>s.Contains(" ")).Take(12))
            Add(line,"","课堂例句");
        if(data.Grade<=3){
            Add("Good morning!","早上好！");
            Add("This is my cat.","这是我的猫。");
            Add("I like apples.","我喜欢苹果。");
        }else if(data.Grade<=6){
            Add("I like reading books.","我喜欢读书。","兴趣爱好");
            Add("What do you do after school?","放学后你做什么？","校园生活");
            Add("Can I have some water, please?","请问我可以喝点水吗？","礼貌请求");
        }else{
            Add("Could you say that again, please?","能请你再说一遍吗？","交流技巧");
            Add("The library is across from the park.","图书馆就在公园对面。","问路指路");
            Add("Reading helps me see the world differently.","阅读让我从不同的角度看世界。","表达观点");
        }
        Draw();
    }
    Button VoiceButton(string label,int icon,Action click,bool primary=false){
        var fg=primary?white:blue;
        var b=Btn(Row(Icon(icon,fg,18),M(T(label,14,fg,true),7)),click,primary?blue:white,13,9,primary?blue:edge);
        b.HorizontalAlignment=H.Left;b.VerticalAlignment=V.Center;return b;
    }
    StackPanel EnglishTabs(Button sub){
        Button Tab(string text,int icon,bool active,Action click){
            string color=active?blue:muted;
            return Btn(Row(Icon(icon,color,17),M(T(text,14,color,active),7)),click,active?white:"Transparent",8,6,active?edge:null);
        }
        var tabs=Row(Tab(Lang.Get("课堂问答"),1,!readingPane,()=>{if(pending==null&&readingPane){LeaveReading();Draw();}}),
            Tab(Lang.Get("英语跟读"),20,readingPane,()=>{if(!readingPane)BeginReading();}));
        var tools=Btn(Row(T(Lang.Get("听说"),13,blue,true),M(Icon(8,blue,14),4)),()=>{},white,8,8,edge);
        tools.Click+=(s,e)=>EnglishMenu(tools);
        return Row(sub,M(Card(tabs,"E9EEFC",3,13,null),10),M(tools,6));
    }
    static TextBlock Latin(string text,double size,string color=ink,bool bold=false){
        var block=T(text,size,color,bold);
        block.FontFamily=new FontFamily("Segoe UI, Lucida Sans Unicode, Microsoft YaHei UI");
        block.LineHeight=Math.Ceiling(size*1.38);return block;
    }

    static Brush ReadingSky(){
        var group=new DrawingGroup();
        using(var d=group.Open()){
            d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(235,242,255),Color.FromRgb(188,214,255),0),null,new Rect(0,0,850,200));
            d.DrawEllipse(B("68FFFFFF"),null,new Point(708,135),127,127);
            d.DrawEllipse(null,PenOf("A3FFFFFF",1.2),new Point(708,135),141,141);
            Art.Path(d,"M180 200 C460 201 480 145 650 164 Q788 180 850 105 V200Z","74FFFFFF");
            Art.Path(d,"M265 200 Q468 142 628 177 Q750 206 850 138 V200Z","537BA2FD");
            Art.Path(d,"M384 200 C572 147 650 241 850 162 V200Z","697696F5");
            Art.Path(d,"M562 24 Q564 34 572 35 Q564 37 562 46 Q561 37 552 35 Q561 34 562 24Z","FFBF55");
            Art.Path(d,"M804 42 Q805 51 813 52 Q805 53 804 62 Q803 53 795 52 Q803 51 804 42Z","FFFFFF");
            for(int k=0;k<15;k++){
                double x=470+6*k,h=new[]{2,5,9,5,14,20,8,4,9,15,11,5,8,3,2}[k];
                d.DrawLine(PenOf("9CFFFFFF",3),new Point(x,120-h),new Point(x,120+h));
            }
        }
        group.ClipGeometry=new RectangleGeometry(new Rect(0,0,850,200));group.Freeze();
        return new DrawingBrush(group){Stretch=Stretch.Fill};
    }
    readonly Dictionary<string,(string en,string zh)> translations=new Dictionary<string,(string,string)>();
    static string NormalizeLine(string s)=>Regex.Replace((s??"").Trim(),@"\s+"," ").Replace("’","'").Replace("‘","'").Replace('“','"').Replace('”','"').Replace("—"," - ");
    static bool Readable(string s)=>s.Length<=230&&Regex.IsMatch(s,@"[A-Za-z]")&&!Regex.IsMatch(s,@"[^A-Za-z,.!?;:'"" \-]");
    async Task<(string en,string zh)> TranslateLine(string source,CancellationToken token,bool fromLesson=false){
        string raw=NormalizeLine(source);
        if(raw.Length>230||!Regex.IsMatch(raw,@"[\p{L}\p{N}]"))throw new InvalidOperationException(Lang.Get("请输入 230 字以内的单词或短句。"));
        if(translations.TryGetValue(raw,out var known)&&(!fromLesson||known.en==raw))return known;
        var ready=linesToRead.FirstOrDefault(l=>l.text==raw&&l.translation!="");
        if(ready.translation!=null&&ready.translation!="")return (raw,ready.translation);
        var r=await ToolsAI.JsonCall(data,"跟读翻译",PromptBook.Text(data,"跟读 · 翻译"),raw,token);
        token.ThrowIfCancellationRequested();
        string en=(fromLesson||r.Get("lang").StartsWith("en",StringComparison.OrdinalIgnoreCase))&&Readable(raw)?raw:NormalizeLine(r.Get("en"));
        string zh=NormalizeLine(r.Get("zh"));
        if(!Readable(en)||zh.Length>450||!Regex.IsMatch(zh,@"[\u3400-\u9fff]"))throw new InvalidOperationException(Lang.Get("未获得有效的中英文译文，请缩短内容后重试。"));
        return translations[raw]=(en,zh);
    }
    internal FrameworkElement ReadingForm(Action close,Action<CancellationTokenSource> handle){
        var input=Field(linesToRead[lineIndex].text,230);
        input.AcceptsReturn=true;input.TextWrapping=TextWrapping.Wrap;input.Height=99;
        input.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;input.FontSize=18;
        input.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
        var errorText=T("",13,warn);
        var count=T("",12,muted);
        Button save=null,offline=null;
        CancellationTokenSource job=null;
        void Commit(string en,string zh){
            linesToRead.Insert(0,(en,zh,"自选内容"));lineIndex=0;close();Draw();
        }
        save=ActionBtn(Lang.Get("翻译并练习"),async ()=>{
            if(job!=null)return;
            job=new CancellationTokenSource();handle(job);
            save.IsEnabled=offline.IsEnabled=input.IsEnabled=false;
            errorText.Text=Lang.Get("正在生成英文和中文释义…");errorText.Foreground=B(blue);
            (string en,string zh) pair;
            try{pair=await TranslateLine(input.Text,job.Token);job.Token.ThrowIfCancellationRequested();}
            catch(Exception e){errorText.Foreground=B(warn);errorText.Text=job.IsCancellationRequested?Lang.Get("翻译已取消。"):Ai.Explain(e);return;}
            finally{job.Dispose();job=null;handle(null);save.IsEnabled=offline.IsEnabled=input.IsEnabled=true;}
            Commit(pair.en,pair.zh);
        });
        offline=ActionBtn(Lang.Get("只练英文原文"),()=>{
            var s=NormalizeLine(input.Text);
            if(!Readable(s)){errorText.Text=Lang.Get("多语言或数字请用「翻译并练习」。");return;}
            Commit(s,"");
        },false);
        void Count(){count.Text=input.Text.Length+" / 230";offline.Visibility=data.Api()==null?Visibility.Visible:Visibility.Collapsed;}
        input.TextChanged+=(s,e)=>Count();Count();
        return Col(Pair(T(Lang.Get("想练哪一句？"),20,ink,true),count),M(T(Lang.Get("可以输入中文、英语或其他语言。英文会保留原句，其他语言会译成英文，并附中文释义。"),14,muted),0,6,0,12),
            input,M(T(Lang.Get("翻译使用当前教学模型，仅发送这段文字。请勿输入个人隐私。"),12,muted),0,8),M(errorText,0,6),
            M(Row(save,M(offline,8),M(ActionBtn(Lang.Get("取消"),close,false),8)),0,12));
    }
    void EditReading(){
        var dialog=OptionDialog(Lang.Get("自选跟读内容"),426);
        CancellationTokenSource running=null;
        dialog.Closing+=(s,e)=>running?.Cancel();
        dialog.Content=Scroll(M(ReadingForm(dialog.Close,x=>running=x),25,23,25,20));
        dialog.ShowDialog();
    }
    static string SoundTip(string issue){
        if(issue.Contains("/θ/")||issue.Contains("/ð/"))return Lang.Get("舌尖轻放在上下牙之间，让气流从舌尖通过。");
        if(issue.Contains("/ŋ/"))return Lang.Get("舌后部抬起，气流走鼻腔，结尾别多加一个 /ɡ/。");
        if(issue.Contains("/ʊ/")||issue.Contains("/uː/"))return Lang.Get("对比 book 和 food，前者嘴唇放松，后者圆唇并拉长。");
        if(issue.Contains("/ɪ/")||issue.Contains("/iː/"))return Lang.Get("对比 sit 和 seat，先短而松，再把嘴角向两侧拉开。");
        if(issue.Contains("/v/")||issue.Contains("/f/"))return Lang.Get("上齿轻碰下唇，读 /v/ 时让声带振动。");
        if(issue.Contains("/æ/"))return Lang.Get("对照 cat 的元音，嘴巴张开，舌尖靠近下齿。");
        if(issue.Contains("/r/"))return Lang.Get("舌尖略向上，注意不要碰到上颚。");
        return Lang.Get("先慢速听单词，再把它放回句子里读。");
    }
    static StackPanel VoiceFeedback(SpeechEngine.Result result,Action<string> repeat){
        var missed=result.words.Where(w=>!string.IsNullOrEmpty(w.issue)).ToArray();
        var box=Col(Pair(T(missed.Length==0?Lang.Get("这次读得很清楚！"):Lang.Get("再听听这")+" "+missed.Length+" "+Lang.Get("个词"),17,ink,true),
            Tag(Lang.Get("音素匹配度")+"   "+result.score+"%","E6F7F2","147B6D")));
        foreach(var item in missed){
            var info=Col(Latin(item.word,18,ink,true),Latin(item.issue,15,warn),M(T(SoundTip(item.issue),13,muted),0,3));
            box.Children.Add(M(Pair(M(info,0,0,12),VoiceStatic(Lang.Get("再听一次"),()=>repeat(item.word))),0,12));
        }
        box.Children.Add(M(T(Lang.Get("按美式词典对照，连读、口音和录音环境都会影响结果，仅供练习参考。"),12,muted),0,9));
        return box;
    }
    static Button VoiceStatic(string title,Action speak){
        var b=Btn(Row(Icon(18,blue,16),M(T(title,13,blue,true),6)),speak,light,10,6);
        b.VerticalAlignment=V.Center;return b;
    }

    void ReadAlong(Button sub){
        StopVoice();
        var cfg=data.Voice;
        var entry=linesToRead[lineIndex];
        var tabs=EnglishTabs(sub);
        var settings=VoiceButton(Lang.Get("语音设置"),5,VoiceSettings);
        var change=VoiceButton(Lang.Get("自选内容"),22,EditReading);
        var header=Pair(FitRow(tabs),Row(change,M(settings,8)));
        var wordWrap=new WrapPanel();
        var wordTip=T(Lang.Get("点击单词，听它单独怎么读"),13,muted);
        var ipa=Latin(Lang.Get("正在标注音标…"),20,"314FA7");
        var message=T(Lang.Get("先听示范，再录下自己的声音。"),13,muted);
        var feedback=Col();var transcript=T("",14,blue);
        transcript.Visibility=Visibility.Collapsed;
        var bar=new ProgressBar{Height=4,Maximum=30,Foreground=B(blue),Background=B(edge),BorderThickness=new Thickness(0),Visibility=Visibility.Collapsed};
        byte[] capture=null;
        var cache=new Dictionary<string,byte[]>();
        Button listen=null,record=null,replay=null,analyse=null,speed=null;
        var cancel=Btn(T(Lang.Get("取消"),13,blue,true),()=>pending?.Cancel(),light,10,4);
        void Step(int by){
            if(pending!=null||mic!=null)return;
            lineIndex=(lineIndex+by+linesToRead.Count)%linesToRead.Count;Draw();
        }
        var prev=Btn(Icon(12,blue,16),()=>Step(-1),white,8,6,edge);prev.ToolTip=Lang.Get("上一句");
        var next=Btn(Row(T(Lang.Get("下一句"),13,blue,true),M(Icon(7,blue,16),6)),()=>Step(1),white,10,5,edge);
        var pager=Row(prev,M(T((lineIndex+1)+" / "+linesToRead.Count,13,muted,true),10,0,10),next);
        var tag=Row(Tag(Lang.Get(entry.source),"F8FBFF",blue),M(Icon(21,blue,16),13),M(T(Lang.Get(cfg.VoiceName()),13,"405EAC",true),6));
        var phrase=Latin(entry.text,entry.text.Length>60?23:29,ink,true);
        var sentence=Col(tag,M(phrase,0,10,0,2),ipa);
        var chinese=T(entry.translation,16,"354875");
        sentence.Children.Add(M(chinese,0,6));
        sentence.VerticalAlignment=V.Center;
        var pose=Pose(8,206);pose.VerticalAlignment=V.Bottom;
        var visual=Card(Pair(M(sentence,24,16,0,18),M(pose,0,-5,12,-15)),light,0,17,null);
        if(!Night)visual.Background=ReadingSky();visual.ClipToBounds=true;
        Button bookmark=null;
        bookmark=Btn(Row(Icon(9,blue,15),M(T(Lang.Get("收生词"),13,blue,true),4)),()=>{
            var words=Regex.Matches(entry.text,@"[A-Za-z]+(?:['’][A-Za-z]+)*").Cast<Match>().Select(m=>m.Value).Distinct(StringComparer.OrdinalIgnoreCase);
            Menu(bookmark,words,AddWord);
        },light,9,6);
        var wordsHeader=Pair(Row(T(Lang.Get("逐词听读"),17,ink,true),M(bookmark,12)),pager);
        var wordsCard=Card(Col(wordsHeader,M(wordWrap,0,11,0,0),wordTip),white,16);
        var wordButtons=new List<Button>();
        void Info(string value,bool bad=false){
            message.Text=value;message.Foreground=B(bad?warn:muted);
        }
        void Ready(){
            bool idle=pending==null&&mic==null;
            header.IsEnabled=speed.IsEnabled=listen.IsEnabled=wordsCard.IsEnabled=feedback.IsEnabled=idle;
            record.IsEnabled=pending==null;
            replay.IsEnabled=analyse.IsEnabled=idle&&capture!=null;
            cancel.Visibility=pending==null?Visibility.Collapsed:Visibility.Visible;
            bar.Visibility=mic==null?Visibility.Collapsed:Visibility.Visible;
            ((TextBlock)((StackPanel)record.Content).Children[1]).Text=mic!=null?Lang.Get("结束录音"):capture==null?Lang.Get("开始跟读"):Lang.Get("再读一次");
            record.Background=B(mic==null?blue:"C64153");record.BorderBrush=record.Background;
        }
        async Task Run(Func<CancellationToken,Task> action){
            if(pending!=null||mic!=null)return;
            StopSound();pending=new CancellationTokenSource();Ready();
            try{await action(pending.Token);}
            catch(Exception e){Info(pending.IsCancellationRequested?Lang.Get("已取消。"):Ai.Explain(e),true);}
            finally{pending.Dispose();pending=null;Ready();}
        }
        async void TranslateClass(){
            chinese.Text=Lang.Get("正在翻译中文…");
            await Run(async token=>{
                var pair=await TranslateLine(entry.text,token,true);
                token.ThrowIfCancellationRequested();
                chinese.Text=pair.zh;
                linesToRead[lineIndex]=(entry.text,pair.zh,entry.source);
            });
            if(chinese.Text==Lang.Get("正在翻译中文…")){
                chinese.Text=Lang.Get("中文翻译暂不可用");
                Button retry=null;retry=Btn(T(Lang.Get("重试翻译"),13,blue,true),()=>{if(pending!=null||mic!=null)return;sentence.Children.Remove(retry);TranslateClass();},white,8,4);
                retry.HorizontalAlignment=H.Left;sentence.Children.Add(retry);
            }
        }
        async void Hear(string text){
            await Run(async token=>{
                string key=text+"|"+readSpeed;
                if(!cache.TryGetValue(key,out var clip)){
                    Info(Lang.Get("正在本机生成示范发音…"));
                    var r=await SpeechEngine.Local(cfg,text,null,token,speed:readSpeed);
                    clip=Convert.FromBase64String(r.audio);
                    if(cache.Count>=20)cache.Clear();
                    cache[key]=clip;
                }
                token.ThrowIfCancellationRequested();PlayAudio(clip);
                Info(text==entry.text?Lang.Get("正在播放示范。听一遍，试着模仿重音和节奏。"):Lang.Get("正在播放单词")+"   "+text);
            });
        }
        async void ShowIPA(bool first=false){
            await Run(async token=>{
                var g=await SpeechEngine.Local(cfg,entry.text,null,token,guide:true);
                token.ThrowIfCancellationRequested();
                ipa.Text=g.ipa;Info(Lang.Get("先听示范，再录下自己的声音。"));
                foreach(var w in g.words){
                    var title=Row(Latin(w.word,17,ink,true),M(Icon(18,blue,14),8));
                    title.HorizontalAlignment=H.Center;
                    var ip=Latin(w.ipa,16,"3C5DAF");ip.HorizontalAlignment=H.Center;
                    var tile=Btn(Col(title,M(ip,0,3)),()=>Hear(w.word),"F2F6FF",13,8,"E4ECFC");
                    tile.MinWidth=81;tile.MaxWidth=260;tile.ToolTip=Lang.Get("听")+" "+w.word+" "+Lang.Get("的单词发音");
                    wordButtons.Add(tile);
                    wordWrap.Children.Add(M(tile,0,0,8,7));
                }
            });
            if(first&&entry.translation==""&&entry.source=="课堂例句"&&readingPane&&data.Api()!=null)TranslateClass();
            if(wordButtons.Count==0){
                ipa.Text=Lang.Get("音标暂时不可用");
                wordWrap.Children.Add(ActionBtn(Lang.Get("重试标注"),()=>{wordWrap.Children.Clear();Info(Lang.Get("正在读取本地音标…"));ShowIPA();},false));
            }
        }
        async void Assess(){
            if(capture==null)return;
            await Run(async token=>{
                Info(Lang.Get("正在本机逐词检测…"));feedback.Children.Clear();transcript.Visibility=Visibility.Collapsed;
                string warning="";
                try{
                    var r=await SpeechEngine.Local(cfg,entry.text,capture,token);
                    token.ThrowIfCancellationRequested();
                    data.Readings.Insert(0,new SpeechPoint{Text=entry.text,Time=Store.Now(),Grade=data.Grade,Voice=cfg.VoiceName(),Score=r.score,
                        Issues=string.Join("、",r.words.Where(w=>!string.IsNullOrEmpty(w.issue)).Select(w=>w.word).Distinct().Take(8))});
                    if(data.Readings.Count>300)data.Readings.RemoveRange(300,data.Readings.Count-300);
                    Save();
                    feedback.Children.Add(M(Card(VoiceFeedback(r,Hear),white,17),0,13));
                    if(wordButtons.Count==r.words.Length){
                        for(int i=0;i<wordButtons.Count;i++){
                            var w=r.words[i];var tile=wordButtons[i];
                            bool good=string.IsNullOrEmpty(w.issue);
                            tile.Background=B(good?"EAFAF4":"FFF4E2");tile.BorderBrush=B(good?"B9E7D9":"F5CA82");
                            tile.ToolTip=good?Lang.Get("已匹配"):w.issue;
                        }
                        wordTip.Text=Lang.Get("浅绿已匹配，橙色词可以再听一遍");
                    }
                    feedback.UpdateLayout();
                    feedback.BringIntoView(new Rect(0,0,feedback.ActualWidth,Math.Min(feedback.ActualHeight,250)));
                }catch(Exception e) when(cfg.Remote()&&!token.IsCancellationRequested){warning=Ai.Explain(e);}
                if(cfg.Remote()){
                    var address=SpeechEngine.TranscriptionUrl(cfg.Url);
                    if(MessageBox.Show(this,Lang.Get("将本次英语录音发送给")+" "+address.Host+"（"+cfg.Model+Lang.Get("）转写，可能产生费用。是否继续？"),Lang.Get("确认云端识音"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                        Info(Lang.Get("正在请求云端识音…"));
                        transcript.Text=Lang.Get("云端听到的内容")+"    "+await SpeechEngine.Transcribe(cfg,capture,token);
                        transcript.Visibility=Visibility.Visible;
                    }
                }
                Info(warning==""?Lang.Get("检测结束。可以对照示范，再读一次。"):warning,warning!="");
            });
        }
        void Finish(){
            recordTimer?.Stop();recordTimer=null;
            try{capture=mic.Finish();Info(Lang.Get("录音已完成。可以回放，或点「检测发音」查看逐词反馈。"));}
            catch(Exception ex){Info(ex.Message,true);}
            finally{mic?.Dispose();mic=null;Ready();}
        }
        void Toggle(){
            if(mic!=null){Finish();return;}
            if(pending!=null)return;
            try{if(!cfg.Remote())SpeechPackages.Require(SpeechPackages.Root,cfg,false,false,true);}
            catch(InvalidOperationException ex){Info(ex.Message,true);return;}
            StopSound();
            try{
                mic=new Microphone();capture=null;feedback.Children.Clear();transcript.Visibility=Visibility.Collapsed;
                wordTip.Text=Lang.Get("点击单词，听它单独怎么读");
                foreach(var tile in wordButtons){
                    tile.Background=B("F2F6FF");tile.BorderBrush=B("E4ECFC");tile.ToolTip=Lang.Get("点击听读");
                }
                bar.Value=0;
                var clock=Stopwatch.StartNew();Info(Lang.Get("录音中，请朗读上面的英文。"));
                recordTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
                recordTimer.Tick+=(s,e)=>{
                    if(mic==null)return;
                    bar.Value=clock.Elapsed.TotalSeconds;
                    Info(Lang.Get("正在录音")+"    "+(int)clock.Elapsed.TotalSeconds+" "+Lang.Get("/ 30 秒    ·    读完后点「结束录音」"));
                    if(clock.Elapsed.TotalSeconds>=30)Finish();
                };
                recordTimer.Start();Ready();
            }catch(Exception ex){StopVoice();Info(ex.Message,true);Ready();}
        }
        listen=VoiceButton(Lang.Get("听示范"),18,()=>Hear(entry.text));
        var speedText=T(readSpeed==1?Lang.Get("正常"):Lang.Get("慢速"),13,blue,true);
        speed=Btn(Row(speedText,M(Icon(8,blue,14),4)),()=>{
            Menu(speed,new[]{"正常  1.0×","慢速  0.75×"},s=>{StopSound();readSpeed=s.StartsWith("正常")?1:.75;speedText.Text=readSpeed==1?Lang.Get("正常"):Lang.Get("慢速");Info(Lang.Get("语速已调整，点击示范或单词试听。"));},true);
        },light,10,10);
        record=VoiceButton(Lang.Get("开始跟读"),19,Toggle,true);
        replay=VoiceButton(Lang.Get("回放"),20,()=>{try{PlayAudio(capture);Info(Lang.Get("正在回放你的录音。"));}catch{Info(Lang.Get("播放失败，请检查输出设备。"),true);}});
        analyse=VoiceButton(Lang.Get("检测发音"),21,Assess);
        var controls=new WrapPanel();
        foreach(var b in new[]{listen,speed,record,replay,analyse})controls.Children.Add(M(b,0,0,9,5));
        var manage=ActionBtn(Lang.Get("组件管理"),()=>{
            if(pending!=null||mic!=null)return;
            StopSound();
            if(Components()){
                Info(Lang.Get("音标、朗读和发音评测均已通过。"));
                if(wordButtons.Count==0){wordWrap.Children.Clear();ShowIPA();}
            }
        },false);
        controls.Children.Add(M(manage,0,0,9,5));
        var tools=Card(Col(controls,M(Pair(message,cancel),2,5),M(bar,0,5),transcript),white,15);
        var tips=Col(T(Lang.Get("ˈ 表示主重音，ˌ 表示次重音，. 表示音节分界，ː 表示长音。"),14,ink),
            M(T(Lang.Get("例如 reading /ˈriːdɪŋ/，重读前半部分。整句可能有弱读或连读，和单独读一个词时稍有不同。"),14,muted),0,5));
        var help=new Expander{Header=Lang.Get("音标怎么看？"),Content=M(tips,20,6,0,8),Foreground=B(blue)};
        var panel=Col(visual,M(tools,0,12),M(wordsCard,0,12),feedback,M(help,0,13),
            M(T(cfg.Remote()?Lang.Get("确认后才会上传录音转写。离开练习会清除录音。"):Lang.Get("录音仅在本机处理，换句或离开练习后清除。"),12,muted),3,8));
        body.Children.Add(Between(M(header,32,0,32,14),Scroll(M(panel,32,0,32,24))));
        Ready();ShowIPA(true);
    }
}
