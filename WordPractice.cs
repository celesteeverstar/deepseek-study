using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Threading;
using static Lang;
using static Art;

partial class Study {
    static List<(string text,bool match)> WordDiff(string typed,string target,bool strict){
        var a=typed.Trim();var b=target.Trim();
        bool Eq(int i,int j)=>a[i]==b[j]||!strict&&char.ToLowerInvariant(a[i])==char.ToLowerInvariant(b[j]);
        int x=a.Length,y=b.Length;
        var costs=new int[x+1,y+1];
        for(int i=0;i<=x;i++)for(int j=0;j<=y;j++)
            costs[i,j]=i==0?j:j==0?i:Eq(i-1,j-1)?costs[i-1,j-1]:1+Math.Min(costs[i-1,j-1],Math.Min(costs[i-1,j],costs[i,j-1]));
        var output=new List<(string,bool)>();
        while(x+y>0){
            if(x>0&&y>0&&costs[x,y]==costs[x-1,y-1]+(Eq(x-1,y-1)?0:1)){
                output.Add((a[x-1].ToString(),Eq(x-1,y-1)));x--;y--;
            }else if(x>0&&costs[x,y]==costs[x-1,y]+1)output.Add(("["+a[--x]+"]",false));
            else{output.Add(("□",false));y--;}
        }
        output.Reverse();return output;
    }
    static bool WordKey(Key key,bool ime,bool repeat,bool submitted,bool space,bool ja,string answer){
        if(ime||repeat)return false;
        return key==Key.Return||key==Key.Space&&(submitted||space&&!ja&&!answer.Any(char.IsWhiteSpace));
    }
    void WordPractice(WordPlan p){
        var r=p.Round;var w=r.Word;var step=r.Step;
        if(step!=draftStep){wordDraft="";draftStep=step;}
        var mode=step.Mode;
        bool done=r.Checked,show=done||r.Hint;
        bool card=mode=="卡片",choice=mode=="选义"||mode=="选词",listening=mode=="听写",copy=mode=="跟写",form=mode=="活用";
        var m=p.State(w);
        string correct=r.Target(p);
        var note=CenterWord("",13,warn);
        string ipa=p.Ja?w.Reading:LearnerIpa.Lookup(w.Text,data.Voice)??LearnerIpa.Filter(w.Text,w.Ipa??"");
        string header=mode=="选词"&&!show?w.Reading:show||copy||card||choice||form?w.Text:listening?"♫":w.Meaning;
        string sub=show||copy?ipa+(p.Ja&&p.Roman?"   ·   "+Kana.Roman(w.Reading):""):form?Get("请输入て形的假名"):listening?Get("听发音后输入"):p.Ja?Get("输入假名或罗马音"):Get("根据释义拼写");
        if(!show&&(card||choice))sub=Get(mode);
        string word=w.Answer(p.Ja);
        var input=Field(wordDraft,choice?400:160);input.HorizontalContentAlignment=HorizontalAlignment.Center;
        input.TextAlignment=TextAlignment.Center;input.FontSize=24*FontFactor;input.Height=58*FontFactor;input.MaxWidth=520;
        input.SpellCheck.IsEnabled=false;input.CaretBrush=B(blue);input.CaretIndex=input.Text.Length;
        input.Tag="word-answer";
        var preview=CenterWord(p.Ja?Kana.Convert(input.Text,false):"",17,muted);
        var column=Col();
        void HomeWords(){openRound=null;Draw();}
        void Next(bool skip=false){if(p.Round!=r||r.End||r.Step!=step)return;r.Next(p,skip);Save();Draw();}
        void Confirm(string value,bool? known=null){
            if(p.Round!=r||r.End||r.Step!=step||!r.Submit(p,value,known))return;
            Save();Draw();
        }
        void Reveal(){if(!r.Checked&&!r.Hint){r.Hint=true;Save();Draw();}}
        void Read(){
            if(!show&&!listening&&!copy&&!card&&!choice)return;
            SpeakVocabulary(p,word,note);
            if(!done&&!card&&!choice)input.Focus();
        }
        void Star(){p.State(w,true).Star=!m.Star;Save();Draw();}
        void Known(){
            var state=p.State(w,true);state.Mastered=!state.Mastered;Save();Draw();
        }
        void Ask(){
            if(!r.Checked&&!r.Hint&&!copy){r.Hint=true;Save();}
            WordCoach(p,new[]{w},"词汇答疑",false);
            Draw();
        }
        var bar=Pair(FitRow(Row(Tag(Get(mode)),M(T((r.Pos+1)+" / "+r.Steps.Count,15,ink,true),12),M(T(Format("独立答对 {0} / {1}",r.Right,r.Scored),13,muted),15))),
            Row(WB(m.Star?"★":"☆",Star),M(WB("暂停",HomeWords),7)));
        column.Children.Add(bar);column.Children.Add(M(WordBar(r.Pos+(done?1:0),r.Steps.Count),0,12,0,17));
        var panel=Col(CenterWord(sub,16,blue,true),M(CenterWord(header,header.Length>24?20:32,ink,true),0,5,0,8));
        if(copy&&!show)panel.Children.Add(CenterWord(w.Meaning,15,muted));
        if(show&&form)panel.Children.Add(CenterWord(w.Form,20,blue,true));
        if(show&&p.Ja&&!form&&w.Form!="")panel.Children.Add(CenterWord("て形    "+w.Form,15,blue));
        var next=WB(r.Pos==r.Steps.Count-1?"查看报告":"下一题",()=>Next(),true);
        var confirm=WB("确认",()=>Confirm(input.Text),true);
        var hint=WB(card?"翻面":"提示",Reveal,card);
        bool composing=false;
        void Enable(){confirm.IsEnabled=!composing&&!string.IsNullOrWhiteSpace(input.Text);}
        TextCompositionManager.AddPreviewTextInputStartHandler(input,(s,e)=>{composing=true;Enable();});
        TextCompositionManager.AddPreviewTextInputHandler(input,(s,e)=>{composing=false;Enable();});
        input.LostKeyboardFocus+=(s,e)=>{composing=false;Enable();};
        input.TextChanged+=(s,e)=>{
            // Preview is solely a transliteration of the draft. No comparison until explicit confirmation.
            wordDraft=input.Text;
            if(p.Ja)preview.Text=Kana.Convert(wordDraft,false);
            Enable();
        };
        Enable();
        FrameworkElement focus=input;
        if(done){
            string label=!r.Correct?Get("再练一次"):copy?Get("跟写完成"):r.Hint&&!card?Get("借助提示答对"):Get("回答正确");
            var result=CenterWord(label,17,r.Correct?"147B6D":warn,true);
            panel.Children.Add(result);
            if(!r.Correct&&!choice&&!card){
                var line=CenterWord("",23,ink,true);
                string a=p.Ja?Kana.Convert(r.Submitted,true):r.Submitted;
                foreach(var part in WordDiff(a,correct,p.Strict))line.Inlines.Add(new Run(part.text){Foreground=B(part.match?"147B6D":Night?"FF9B97":"BB373D")});
                panel.Children.Add(line);
                panel.Children.Add(CenterWord(Get("□ 缺字　[ ] 多写"),12,muted));
            }
            if(!r.Correct&&choice)panel.Children.Add(CenterWord(r.Submitted,14,warn));
            if(!card&&!choice&&!r.Correct)panel.Children.Add(CenterWord(Get("参考答案")+"  "+correct,18,blue,true));
            if(!p.Ja&&Readable(w.Text)&&(data.Grade<=12||EnglishArea(data.Grade,subject))){
                var follow=WB("英语跟读",()=>{
                    var area=data.Grade<=12?"英语":subject;
                    if(!string.IsNullOrWhiteSpace(draft)&&(current==null||current.Subject!=area)){
                        MessageBox.Show(this,Get("请先处理课堂草稿。"));return;
                    }
                    OpenSubject(area);BeginReading(w.Text);
                });
                follow.HorizontalAlignment=HorizontalAlignment.Center;
                panel.Children.Add(M(follow,0,7));
            }
            focus=next;
        }else if(card){
            if(!show){panel.Children.Add(CenterWord(Get("先回想读音和释义，再翻面。"),15,muted));focus=hint;}
            else{
                var yes=WB("记得",()=>Confirm(Get("记得"),true),true);
                var no=WB("忘了",()=>Confirm(Get("忘了"),false));
                var cards=Wrap(no,yes);cards.HorizontalAlignment=HorizontalAlignment.Center;panel.Children.Add(cards);focus=no;
            }
        }else if(choice){
            var options=r.Options??(r.Options=p.Pool(data).Where(x=>mode!="选词"||x.Reading!=w.Reading).Select(x=>mode=="选词"?x.Text:x.Meaning)
                .Distinct().Where(a=>a!=correct).OrderBy(_=>wordRandom.Next()).Take(3)
                .Concat(new[]{correct}).OrderBy(_=>wordRandom.Next()).ToArray());
            var choices=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};string pick=wordDraft;
            foreach(string value in options){
                var item=new RadioButton{GroupName="word-choice",Content=T(value,15),IsChecked=pick==value,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7)};
                item.Checked+=(a,e)=>{pick=wordDraft=value;input.Text=value;confirm.IsEnabled=true;};
                choices.Children.Add(M(Card(item,light,8),4,4,4,4));
            }
            if(options.Length==0)return;
            focus=(FrameworkElement)((Border)choices.Children[0]).Child;
            panel.Children.Add(choices);
        }else{
            panel.Children.Add(M(input,0,10,0,3));
            if(p.Ja)panel.Children.Add(preview);
        }
        var controls=Wrap();controls.HorizontalAlignment=HorizontalAlignment.Center;
        void Add(Button b)=>controls.Children.Add(M(b,4,4,4,4));
        if(listening||show||copy||card||choice)Add(WB("听发音",Read));
        if(!done){
            if(!show&&(!copy||card))Add(hint);
            if(!card)Add(WB("问 AI",Ask));
            Add(WB("跳过",()=>Next(true)));
            if(!card)Add(confirm);
        }else{
            Add(WB(m.Mastered?"恢复学习":"已掌握",Known));
            Add(WB("问 AI",Ask));
            Add(next);
        }
        panel.Children.Add(M(controls,0,10));panel.Children.Add(note);
        if(show||copy){
            if(show)panel.Children.Add(M(CenterWord(w.Meaning,16,ink,true),0,8));
            if(w.Sample!=""){
                var sample=Col(T(w.Sample,16,ink));
                if(!p.Ja||HasDesktopVoice(true))sample.Children.Add(M(WB("朗读例句",()=>SpeakVocabulary(p,w.Sample,note)),0,7));
                panel.Children.Add(M(Card(sample,"F2F6FF",13),0,12));
            }
        }
        column.Children.Add(Card(panel,white,18));
        column.Children.Add(M(CenterWord(Get(done?"空格或回车继续":"回车或按钮确认，Ctrl+P 重播，Esc 提示，Tab 跳过。"),13,muted),0,12));
        column.PreviewKeyDown+=(sender,e)=>{
            if(composing||e.Key==Key.ImeProcessed||e.Key==Key.DeadCharProcessed)return;
            if(e.Key==Key.P&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!e.IsRepeat)Read();return;}
            if(Keyboard.Modifiers!=ModifierKeys.None)return;
            if(e.IsRepeat&&(e.Key==Key.Return||e.Key==Key.Space&&(done||p.Space&&!p.Ja&&!correct.Contains(" "))||e.Key==Key.Tab)){e.Handled=true;return;}
            if(e.Key==Key.Escape&&!done&&!copy){e.Handled=true;Reveal();return;}
            if(e.Key==Key.Tab&&input.IsKeyboardFocused&&!done){e.Handled=true;Next(true);return;}
            if(e.OriginalSource is Button active&&active!=next)return;
            if(e.Key==Key.Space&&choice&&!done)return;
            if(!WordKey(e.Key,false,e.IsRepeat,done,p.Space,p.Ja,correct))return;
            e.Handled=true;
            if(done)Next();else if(card){if(!show)Reveal();}
            else if(confirm.IsEnabled)Confirm(choice?wordDraft:input.Text);
        };
        ShowList(column);
        column.Loaded+=(s,e)=>{
            if(!column.IsLoaded||p.Round!=openRound||r.End||r.Step!=step)return;
            focus.Focus();
            if(!done&&!r.Hint&&p.Auto&&(listening||copy))Read();
        };
    }
    void WordReport(WordPlan p){
        var r=p.Round;
        var missed=r.Missed.Select(i=>r.Words[i]).ToList();
        var heading=Col(T(Get("本组完成"),23,ink,true),M(T(Format("独立答对 {0} / {1}",r.Right,r.Scored),17,blue,true),0,8),
            M(T(Format("借助提示 {0} 次 · 跳过 {1} 次 · 待巩固 {2} 词",r.Assisted,r.Skipped,missed.Count),14,muted),0,5));
        var panel=Col(Card(Pair(heading,Pose(6,105)),light),M(Wrap(WB("返回词库",()=>{openRound=null;Draw();},true),
            WB("再练一组",()=>StartWords(p,r.Words,"自由练习")),WB("本组词表",()=>BrowseWords(p,r.Title,r.Words))),0,15));
        var tools=Wrap();
        foreach(string key in new[]{"阅读理解","听力练习","情景对话","易错词测试","造句批改"}){
            if(key=="易错词测试"&&missed.Count==0)continue;
            tools.Children.Add(M(WB(key,()=>WordCoach(p,key=="易错词测试"?missed:r.Words,key,true)),0,0,7,7));
        }
        panel.Children.Add(Card(Col(T(Get("用本组词汇继续学习"),17,ink,true),M(tools,0,10))));
        if(missed.Count!=0)panel.Children.Add(M(WB("重练错词",()=>StartWords(p,missed,"默写"),true),0,14));
        foreach(var item in missed){
            var state=p.State(item);
            var title=Col(T(item.Text+"   "+item.Reading,17,ink,true),T(item.Meaning,14,muted),T(Get("最近错答")+"  "+state.Mistake,14,warn));
            panel.Children.Add(M(Card(Pair(title,WB("分析错因",()=>WordCoach(p,new[]{item},"分析错因",true))),white,14),0,10));
        }
        ShowList(panel);
    }
}
