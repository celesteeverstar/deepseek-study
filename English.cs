using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using System.Diagnostics;
using static Art;

public class SpeechPoint {
    public string Text,Time,Issues,Voice;
    public int Score,Grade;
}
partial class Study {
    async Task SpeakForStudy(string text,CancellationToken ct){
        var audio=await SpeechEngine.Local(data.Voice,text,null,ct);
        ct.ThrowIfCancellationRequested();PlayAudio(Convert.FromBase64String(audio.audio));
    }
    void ListenWord(string word){
        Modal("单词发音",s=>{
            s.Add(Latin(word,24,ink,true),VoiceButton("播放",18,()=>s.Run(ct=>SpeakForStudy(word,ct))));
        },380);StopSound();
    }
    void AddWord(string word){
        bool changed=false;
        Modal("收藏到单词本",s=>{
            var field=Field(word,60);
            var meaning=Area("",200,66);var example=Area("",230,76);var ipa=Field("",160);
            var fetch=ActionBtn("查释义和例句",()=>s.Run(async ct=>{
                string w=NormalizeLine(field.Text);
                if(!Readable(w))throw new InvalidOperationException("请先输入英语单词或短语。");
                var info=await ToolsAI.JsonCall(data,"词典",PromptBook.Text(data,"英语 · 词典"),w,ct);
                meaning.Text=CutText(info.Get("meaning"),200);example.Text=CutText(info.Get("example"),230);
                ipa.Text=(await SpeechEngine.Local(data.Voice,w,null,ct,true)).ipa;
            }),false);
            var save=ActionBtn("加入复习",()=>{
                string w=NormalizeLine(field.Text);
                if(!Readable(w)||meaning.Text.Trim()==""){s.Note.Text="请填写英文和中文释义。";return;}
                if(data.Cards.Any(c=>c.Word&&c.Grade==data.Grade&&string.Equals(c.Question,w,StringComparison.OrdinalIgnoreCase))){s.Note.Text="这个词已经在单词本里了。";return;}
                data.Cards.Add(new StudyCard{Question=w,Topic="英语词汇",Subject=data.Grade<=12?"英语":subject,Word=true,Grade=data.Grade,Time=Store.Now(),Meaning=meaning.Text.Trim(),Sample=example.Text.Trim(),IPA=ipa.Text.Trim()});
                Save();changed=true;s.Close();
            });
            s.Add(T("单词或短语"),field,Wrap(fetch,VoiceButton("听示范",18,()=>s.Run(ct=>SpeakForStudy(field.Text,ct)))),
                T("音标"),ipa,T("中文释义"),meaning,T("例句"),example,save);
        },690);
        StopSound();if(changed&&page==12)Draw();
    }
    void EnglishMenu(Button owner){
        var names=new[]{"情景口语","听力测验","音标训练","跟读历史","单词本"};
        Menu(owner,names,name=>{
            if(pending!=null||mic!=null)return;
            StopSound();
            switch(Array.IndexOf(names,name)){
                case 0:SpokenClass(false);break;
                case 1:SpokenClass(true);break;
                case 2:PhoneLab();break;
                case 3:ReadHistory();break;
                case 4:reviewFilter="";reviewSection=3;Go(12);break;
            }
        });
    }
    void ReadHistory(){
        Modal("跟读历史 · 同句对比",s=>{
            s.Add(T("按当前年级保存最近 300 次检测结果，仅保留文字与音素匹配度。",13,muted));
            var records=data.Readings.Where(r=>r.Grade==data.Grade);
            if(!records.Any())s.Add(T("检测发音后，可以在这里对比多次跟读。"));
            foreach(var g in records.GroupBy(r=>r.Text)){
                var all=g.ToArray();
                var first=all.Last();var last=all.First();
                var box=Col(Latin(g.Key,18,ink,true),T($"练习 {all.Length} 次    首次 {first.Score}%    最近 {last.Score}%    最高 {g.Max(x=>x.Score)}%",14,blue));
                foreach(var row in all.Take(5))box.Children.Add(M(T(row.Time+"    "+row.Voice+"    "+row.Score+"%   "+row.Issues,13,muted),0,5));
                if(EnglishArea(data.Grade,subject)&&page==1)box.Children.Add(M(ActionBtn("再练此句",()=>{s.Close();BeginReading(g.Key);},false),0,8));
                s.Add(Card(box));
            }
        });
    }
    void PhoneLab(){
        Modal("音标训练 · 听辨与口型",s=>{
            var sounds=new[]{
                ("iː","sheep","ɪ","ship","前者嘴角向两侧拉开，后者放松短读。"),
                ("æ","bad","ɛ","bed","前者张口更大，舌尖靠下齿。"),
                ("ʊ","full","uː","fool","前者短而松，后者圆唇并拉长。"),
                ("θ","thin","s","sin","前者舌尖轻放齿间送气，后者舌尖留在齿后。"),
                ("ð","they","d","day","前者舌尖在齿间，送气并振动声带。后者舌尖先抵上齿龈再放开。"),
                ("v","vine","w","wine","前者上齿碰下唇，后者轻轻噘嘴。"),
                ("r","right","l","light","前者舌尖不碰上颚，后者舌尖抵上齿龈。"),
                ("n","sin","ŋ","sing","前者抬舌尖，后者抬舌后部，气流走鼻腔。"),
                ("ʃ","ship","tʃ","chip","前者持续送气，后者先短暂堵住气流再放开。"),
                ("f","fan","v","van","上齿轻触下唇，后者声带振动。"),
                ("p","pat","b","bat","双唇先闭合再打开，前者起音送气更明显。"),
                ("aɪ","ride","eɪ","raid","从不同的元音起步，滑向较短的 /ɪ/。")
            };
            var random=new Random();
            foreach(var (a,x,b,y,hint) in sounds){
                string target="";
                var result=T("先点音标听示范。点「随机听辨」后选听到的词。",13,muted);
                Button Sample(string sym,string word)=>VoiceButton("/"+sym+"/  "+word,18,()=>s.Run(ct=>SpeakForStudy(word,ct)));
                Button Guess(string word)=>ActionBtn(word,()=>{
                    if(target=="")return;
                    result.Text=word==target?"答对了！":"刚才读的是 "+target+"，再对比两种口型。";target="";
                },false);
                s.Add(Card(Col(Wrap(Sample(a,x),Sample(b,y)),M(T(hint),0,4,0,9),
                    Wrap(ActionBtn("随机听辨",()=>s.Run(async ct=>{target=random.Next(2)==0?x:y;await SpeakForStudy(target,ct);result.Text="你听到了哪一个？";})),Guess(x),Guess(y)),result)));
            }
        });
        StopSound();
    }
    void SpokenClass(bool listening){
        Modal(listening?"听力测验":"情景口语 · 双语对话",s=>{
            string en="",zh="",key="",question="",context="",task="";
            int turn=0,correct=0;
            var topic=Field(listening?"校园生活":"在商店买东西",65);
            var english=Latin("",18,ink,true);var chinese=T("",15,muted);var prompt=T("",15,blue,true);
            var toggleEnglish=new CheckBox{Content=T("显示英文",14,ink),Foreground=B(ink),IsChecked=!listening};
            var toggleChinese=new CheckBox{Content=T("显示中文",14,ink),Foreground=B(ink),IsChecked=false};
            var parts=new WrapPanel();
            var answer=Area("",360,73);
            var review=T("",15,"1A7465");
            var score=T("",13,muted);
            bool finished=false;
            void Show(){
                english.Visibility=VisibleIf(toggleEnglish.IsChecked==true);chinese.Visibility=VisibleIf(toggleChinese.IsChecked==true);
                parts.Children.Clear();
                int i=0;
                foreach(var line in Regex.Split(en,@"(?<=[.!?])\s+").Where(x=>x!="")){
                    var word=line;parts.Children.Add(M(VoiceButton("第 "+(++i)+" 句",18,()=>s.Run(ct=>SpeakForStudy(word,ct))),0,0,6,6));
                }
            }
            toggleEnglish.Click+=(a,b)=>Show();toggleChinese.Click+=(a,b)=>Show();
            Button send=null,begin=null,rec=null;
            var preset=Wrap();
            foreach(string t in new[]{"购物","问路","面试","雅思口语"})preset.Children.Add(M(ActionBtn(t,()=>topic.Text=t,false),0,0,6));
            async Task Next(CancellationToken ct){
                string mode=listening?PromptBook.Text(data,"英语 · 听力"):PromptBook.Text(data,"英语 · 口语");
                var res=await ToolsAI.JsonCall(data,listening?"听力":"口语",Learning.Scope(data.Grade)+data.Persona.Guide()+mode+PromptBook.Text(data,"英语 · 听说格式"),task+"\n"+CutText(context,1000),ct);
                string line=NormalizeLine(res.Get("en"));
                if(!Readable(line)||res.Get("zh")==""||listening&&(res.Get("answer")==""||res.Get("question")==""))throw new InvalidOperationException("返回的材料不完整，请重试。");
                en=english.Text=line;zh=chinese.Text=res.Get("zh");question=res.Get("question");key=res.Get("answer");
                turn++;finished=false;
                if(listening)((TextBlock)((StackPanel)send.Content).Children[0]).Text="提交答案";
                if(listening)toggleEnglish.IsChecked=toggleChinese.IsChecked=false;
                prompt.Text=listening?question:"用英语回答，可以输入文字或使用云端语音转写。";
                review.Text=res.Get("feedback");score.Text=listening?$"第 {turn} 题    已答对 {correct} 题":"第 "+turn+" 轮";
                context=CutText("教师 "+en+"\n"+context,850);
                answer.Clear();answer.IsReadOnly=false;send.IsEnabled=true;Show();
                await SpeakForStudy(en,ct);
            }
            begin=ActionBtn("开始 / 重开",()=>s.Run(async ct=>{
                if(topic.Text.Trim()=="")throw new InvalidOperationException("请先输入情景主题。");
                turn=correct=0;context="";task=topic.Text.Trim();await Next(ct);
            }));
            send=ActionBtn(listening?"提交答案":"发送回答",()=>s.Run(async ct=>{
                if(finished){await Next(ct);return;}
                var a=answer.Text.Trim();if(a=="")throw new InvalidOperationException("请先填写回答。");
                if(listening){
                    var r=await ToolsAI.JsonCall(data,"听力评分",PromptBook.Text(data,"英语 · 听力评分"),en+"\n"+question+"\n参考 "+key+"\n答 "+a,ct);
                    string verdict=r.Get("verdict");if(verdict!="正确"&&verdict!="错误")throw new InvalidOperationException("批改结果不完整。");
                    if(verdict=="正确")correct++;
                    else data.Cards.Add(new StudyCard{Grade=data.Grade,Subject=subject,Topic="英语听力",Question=en+"\n"+question,Response=a,Solution=key,Reason=r.Get("feedback"),Time=Store.Now()});
                    Save();score.Text=$"已答 {turn} 题    答对 {correct} 题";
                    review.Text=verdict+"    "+key+"\n"+r.Get("feedback");answer.IsReadOnly=true;finished=true;
                    toggleChinese.IsChecked=toggleEnglish.IsChecked=true;Show();
                    ((TextBlock)((StackPanel)send.Content).Children[0]).Text="下一题";
                }else{
                    context="学生 "+a+"\n"+context;await Next(ct);
                }
            }));send.IsEnabled=false;
            var player=VoiceButton("整段播放",18,()=>{if(en!="")s.Run(ct=>SpeakForStudy(en,ct));});
            var recordState=T("",13,warn);
            rec=VoiceButton("语音回答",19,()=>{
                if(finished||en=="")return;
                if(!data.Voice.Remote()){s.Note.Text="要转写口语回答，请先在语音设置选择云端识音。也可直接打字。";return;}
                if(mic==null){
                    try{
                        StopSound();mic=new Microphone();
                        recordState.Text="录音中，再点一次结束，最多 30 秒。";
                        begin.IsEnabled=send.IsEnabled=player.IsEnabled=parts.IsEnabled=false;
                        recordTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
                        recordTimer.Tick+=(a,b)=>rec.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));recordTimer.Start();
                    }catch(Exception ex){StopVoice();s.Note.Text=ex.Message;}
                    return;
                }
                byte[] clip;
                try{clip=mic.Finish();}
                catch(Exception ex){s.Note.Text=ex.Message;return;}
                finally{StopVoice();recordState.Text="";begin.IsEnabled=send.IsEnabled=player.IsEnabled=parts.IsEnabled=true;}
                if(MessageBox.Show(s.Window,"将本次录音发送给 "+SpeechEngine.TranscriptionUrl(data.Voice.Url).Host+" 转写，可能计费。是否继续？","云端识音",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                    s.Run(async ct=>{var text=await SpeechEngine.Transcribe(data.Voice,clip,ct);ct.ThrowIfCancellationRequested();answer.Text=text;});
            });
            s.Add(topic,preset,Wrap(begin,player),Wrap(toggleEnglish,toggleChinese),english,chinese,parts,prompt,answer,
                Wrap(send,rec),recordState,score,review);
            if(listening)send.IsEnabled=false;
            prompt.Text="填写主题后点「开始 / 重开」，模型将生成并朗读内容。";
            s.Window.Closed+=(a,b)=>StopVoice();
            score.Text="演练内容只在本次窗口保留。听力错题会加入错题本。";

        },755);
    }
}
