using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Art;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Study {
    async void Send(string text,bool closing=false){
        if(pending!=null||current==null||current.Summary!=null)return;
        if(data.Api()==null){if(!closing&&text!=null)draft=text;return;}
        if(!closing&&string.IsNullOrWhiteSpace(text))return;
        if(closing&&current.Answers()==0&&!current.Unscored&&!current.Closing)return;
        var c=current;
        error="";pending=new CancellationTokenSource();
        if(!closing)draft=text.Trim();
        else c.Closing=true;
        Draw();
        try{
            if(!closing){
                await TypeReply(c,draft,pending.Token);
                draft="";verified=data.Api();reported=c.Model;
            }
            if(c.Closing){
                Draw();
                await Learning.Finish(data,c,pending.Token);
                verified=data.Api();reported=c.ReportModel;
            }
        }catch(Exception ex){
            error=pending.IsCancellationRequested?Lang.Get("请求已取消。"):ex is IOException||ex is UnauthorizedAccessException?Lang.Get("无法保存数据，请检查本地文件权限和空间。"):Ai.Explain(ex);
            if(!pending.IsCancellationRequested)verified=null;
        }finally{
            pending.Dispose();pending=null;Draw();
        }
    }
    void StartPlan(Lesson lesson){
        OpenSubject(lesson.Subject);
        if(page!=1||pending!=null||current.Turns.Count>0||data.Api()==null)return;
        var next=lesson.Summary.next;
        Send("请按学习计划带我学习「"+next.topic+"」，从这道题开始："+next.question);
    }
    static Border Message(Turn turn,Action<string> quote=null){
        bool mine=turn.role=="user";
        var t=new TextBox{Text=turn.content,FontSize=15,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=B(ink),Padding=new Thickness(0),
            IsReadOnlyCaretVisible=false,Cursor=Cursors.IBeam,VerticalContentAlignment=V.Center};
        if(!mine&&quote!=null)QuoteMenu(t,quote);
        TextBlock.SetLineHeight(t,25);
        var b=Card(t,mine?"DBE8FF":"FFFFFF",14,13,mine?null:edge);
        b.HorizontalAlignment=mine?H.Right:H.Left;
        return M(b,mine?72:0,0,mine?0:72,12);
    }
    void OpenChatConnection(){
        if(pending!=null)return;
        Profile target;
        try{target=Ai.Target(data.Api(),serviceUrl,serviceModel);}
        catch(ArgumentException){target=Ai.Target(null,null,null);}
        ModelSettings(target,"");
    }
    void Classroom(){
        var c=current;
        bool busy=pending!=null,empty=c.Turns.Count==0;
        bool social=c.Social(),connected=data.Api()!=null;
        var sub=Choose(subject,Learning.Subjects(data.Grade),OpenSubject);
        bool english=!social&&EnglishArea(data.Grade,c.Subject);
        if(english&&readingPane){ReadAlong(sub);return;}
        var style=Choose(c.Mode,Ai.Modes,s=>{mode=c.Mode=s;Draw();});
        style.IsEnabled=empty;
        style.HorizontalAlignment=H.Left;
        var controls=english?EnglishTabs(sub):Row(sub,M(style,9));
        var done=ActionBtn(Lang.Get("完成本段"),()=>FinishLesson(c),false,10);
        done.IsEnabled=connected&&!empty&&!c.Closing&&c.Summary==null;
        var count=T(c.Turns.Count==0?Lang.Get("AI 定题量"):Lang.Get("已作答")+"  "+c.Progress(),13,muted);
        var progress=Row(count,M(done,13));
        if(english)controls.Children.Add(M(style,10));
        FrameworkElement head=Pair(FitRow(controls),progress);
        done.ToolTip=Lang.Get("已答过但未计数？点这里核对，或只整理笔记。");
        if(english)head.SizeChanged+=(s,e)=>{
            count.Visibility=e.NewSize.Width<695?Visibility.Collapsed:Visibility.Visible;
            done.ToolTip=count.Visibility==Visibility.Visible?Lang.Get("已答过但未计数？点这里核对，或只整理笔记。"):count.Text;
        };
        if(social){
            var clear=ActionBtn(Lang.Get("清空聊天"),()=>{
            if(MessageBox.Show(this,Lang.Get("删除闲聊记录？个人记忆和学习记录会保留。"),Lang.Get("随便聊聊"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            current=null;data.Talk=null;draft=error="";Save();Go(7);
            },false);
            clear.IsEnabled=!empty;
            head=Pair(T(Lang.Get("聊天不会计入课堂作答。"),13,muted),clear);
        }
        head.IsEnabled=!busy;
        TextBox inputField=null;
        var list=Col();
        var sc=Scroll(M(list,32,3,32,10));
        var footer=Col();
        if(c.Summary!=null){
            body.Children.Add(Between(M(Pair(Row(Tag(Lang.Get(c.Subject)),M(T(Lang.Get("本段已整理"),18,ink,true),10)),ActionBtn(Lang.Get("查看学习计划"),()=>Go(2),false,7)),32,0,32,14),sc));
            list.Children.Add(ReportCard(c,true));
            return;
        }
        if(empty&&!busy&&social){
            var intro=Col(T(Lang.Get("今天过得怎么样？"),23,ink,true),M(T(Lang.Get("想聊聊最近的兴趣，或是今天遇到的难题？"),15,muted),0,7),
            M(T(Lang.Get("请勿发送真实姓名、住址和联系方式。"),13,muted),0,15));
            intro.VerticalAlignment=V.Center;
            list.Children.Add(Card(Pair(intro,Pose(Alternate?11:5,160)),"EAF1FF",24));
        }else if(empty&&!busy){
            var pic=Tag(Lang.Get(subject)+"  ·  "+Lang.Get(c.Mode),"FFFFFF",blue);
            var last=Learning.Done(data,subject).FirstOrDefault();
            var intro=Col(pic,M(T(last==null?Lang.Get("想先弄懂哪个问题？"):Lang.Get("接着上次的进度学"),23,ink,true),0,13,0,6),
                T(last==null?Lang.Get("可以贴一道题，或说说你卡在哪一步。"):Lang.Get("上次的建议  ·")+"  "+last.Summary.next.topic,15,muted));
            if(last!=null)intro.Children.Add(M(T(last.Summary.next.why,14,muted),0,6));
            if(connected)intro.Children.Add(M(ActionBtn(last==null?Lang.Get("帮我选一道题"):Lang.Get("按计划开始"),()=>{
                if(last==null)Send("请根据我的年级和学科选一个合适的小知识点，从一道探查基础的问题开始。");
                else StartPlan(last);
            },true,7),0,22));
            var welcome=Pair(M(intro,26,22,5,22),M(Pose(Alternate?11:8,230),0,0,10));
            list.Children.Add(Card(welcome,"EAF1FF",0,17,null));
            list.Children.Add(M(T(Lang.Get("AI 根据掌握情况安排每段 1 至 12 题，也可以告诉它想练几题。提问、求助和闲聊不计数。"),13,muted),2,16));
        }else{
            int replyIndex=0;
            foreach(var turn in c.Turns){
                if(turn.role=="assistant")list.Children.Add(M(Row(Avatar(29,Alternate),M(Short(c.Models.ElementAtOrDefault(replyIndex++)??c.Model,12,muted,false,360),9)),0,2,0,5));
                list.Children.Add(Message(turn,busy||c.Closing?null:(Action<string>)(part=>{if(inputField!=null)InsertQuestion(inputField,part);})));
                if(Learning.MathSubject(c.Grade,c.Subject))AddMath(list,turn.content);
                if(english&&!busy&&turn.role=="assistant"){
                    var lines=EnglishLines(turn.content);
                    if(lines.Length>0){
                        Button practice=null;
                        practice=VoiceButton(lines.Length==1?Lang.Get("跟读这句"):Lang.Get("选句跟读"),18,()=>{
                            if(lines.Length==1)BeginReading(lines[0]);
                            else Menu(practice,lines,s=>BeginReading(s));
                        });
                        list.Children.Add(M(practice,0,-5,0,13));
                    }
                }
            }
        }
        if(!social&&!busy&&c.Turns.Count>=2&&StudyFocus.Request(c.Turns[c.Turns.Count-2].content)&&StudyFocus.For(data,c.Grade,c.Subject).Any()){
            list.Children.Add(Card(Pair(T(Lang.Get("已保存到知识笔记。"),14,blue,true),ActionBtn(Lang.Get("查看笔记"),()=>{Go(3);filter=c.Subject;Draw();},false)),light,10));
        }
        if(!connected){
            footer.Children.Add(M(Card(Pair(T(Lang.Get("未连接 API。可以先写下内容，连接后再发送。"),13,ink),
                ActionBtn(Lang.Get("连接 API"),OpenChatConnection,false)),light,10,12,null),0,0,0,10));
        }else if(error!="")footer.Children.Add(M(Card(Pair(T(error,13,warn),Btn(T(Lang.Get("检查 API"),13,blue,true),()=>Go(5))),"FFF3E7",9,10,null),0,0,0,10));
        if(busy){
            if(!c.Closing){
                list.Children.Add(Message(new Turn("user",draft)));
                liveScroll=sc;live=M(T("",15),12,8,33,14);live.Visibility=Visibility.Collapsed;
                list.Children.Add(live);
            }
            liveState=T(c.Closing?Lang.Get("正在整理本段问题和知识点，安排下一段…"):Lang.Get("正在思考…"),15,blue,true);
            var info=Col(liveState,M(new ProgressBar{IsIndeterminate=true,Height=3,Foreground=B(blue)},0,10,14));
            var ops=Row();if(!c.Closing)ops.Children.Add(M(ActionBtn(Lang.Get("立即显示"),()=>instant=true,false),0,0,7));ops.Children.Add(ActionBtn(Lang.Get("取消请求"),()=>pending?.Cancel(),false));
            footer.Children.Add(Card(Pair(info,ops),white,15));
        }else if(c.Closing){
            var retry=ActionBtn(Lang.Get("重试整理"),()=>Send(null,true),true,7);retry.IsEnabled=connected;
            footer.Children.Add(Card(Pair(T(Lang.Get("本段待整理，对话已保留。"),14,ink,true),retry)));
        }else{
            var field=inputField=Field(draft,3000);field.AcceptsReturn=true;field.TextWrapping=TextWrapping.Wrap;
            field.Height=70;field.VerticalContentAlignment=V.Top;field.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            field.BorderThickness=new Thickness(0);field.Padding=new Thickness(2,3,2,3);field.FontSize=15;
            var box=new Grid();box.Children.Add(field);
            var hint=M(T(social?Lang.Get("说点什么…"):empty?Lang.Get("输入想问的问题…"):Lang.Get("写下你的想法，或者继续提问…"),15,"8191B4"),5,3);hint.VerticalAlignment=V.Top;hint.IsHitTestVisible=false;
            box.Children.Add(hint);
            var send=ActionBtn(Lang.Get("发送"),()=>Send(field.Text),true,11);
            void Changed(){draft=field.Text;hint.Visibility=draft.Length==0?Visibility.Visible:Visibility.Hidden;send.IsEnabled=connected&&!string.IsNullOrWhiteSpace(draft);}
            field.TextChanged+=(s,e)=>Changed();Changed();
            field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Send(field.Text);}};
            field.Loaded+=(s,e)=>{field.Focus();field.CaretIndex=field.Text.Length;};
            if(!social&&c.Attempts==0&&c.Turns.Count>=4&&connected)
                footer.Children.Add(M(T(Lang.Get("已答过但没计数？点右上角「完成本段」可补记。"),13,blue),3,0,0,7));
            var helpers=Row();
            if(!social){
                helpers.Children.Add(M(Btn(T(Lang.Get("标记不熟"),13,blue,true),()=>MarkFocus(c.Subject,field.Text),light,10,6),0,0,7));
                helpers.Children.Add(Btn(Row(Icon(9,blue,16),M(T(Lang.Get("图片识题"),13,blue,true),5)),()=>PhotoQuestion(field),light,10,6));
                if(Learning.MathSubject(data.Grade,subject))helpers.Children.Add(M(Btn(T(Lang.Get("公式与作图"),13,blue,true),MathBoard,light,10,6),7));
            }
            helpers.Children.Add(M(T(Lang.Get("Enter 发送  ·  Shift + Enter 换行"),12,muted),8));
            footer.Children.Add(Card(Col(box,Pair(FitRow(helpers),send)),white,12));
        }
        if(!empty||busy)sc.Loaded+=(s,e)=>sc.ScrollToEnd();
        body.Children.Add(Between(M(head,32,1,32,14),sc,M(footer,32,0,32,22)));
    }
    static Border Knowledge(PointNote p){
        var status=p.status=="已掌握"?Tag(Lang.Get(p.status)):p.status=="需巩固"?Tag(Lang.Get(p.status),"FFF0DB","A55B19"):Tag(Lang.Get(p.status),"E7EFFD","456CA0");
        return M(Card(Col(Pair(T(p.name,16,ink,true),status),M(T(p.note,15),0,6),M(T(Lang.Get("判断依据  ·")+"  "+p.evidence,13,muted),0,5)),"F4F7FE",15,12,null),0,10);
    }
    Border Plan(Lesson lesson,bool start){
        var n=lesson.Summary.next;
        var box=Col(T(Lang.Get("下一段  ·")+"  "+n.topic,17,ink,true),M(T(Lang.Get("学习目标")+"   "+n.goal),0,9),M(T(Lang.Get("安排依据")+"   "+n.why,14,muted),0,5),M(T(Lang.Get("开场问题")+"   "+n.question),0,7));
        if(start){
            bool active=data.Current(lesson.Subject).Any(c=>c.Summary==null);
            box.Children.Add(M(ActionBtn(active?Lang.Get("继续本段"):Lang.Get("按计划开始"),()=>StartPlan(lesson),true,7),0,15));
        }
        return M(Card(box,"EAF0FF",18,12,null),0,14);
    }
    Border ReportCard(Lesson c,bool start){
        var r=c.Summary;
        var box=Col(T(r.topic,20,ink,true),M(T(r.summary,15),0,9));
        if(r.questions.Length>0){
            box.Children.Add(M(T(Lang.Get("你的问题"),16,blue,true),0,15,0,4));
            foreach(var q in r.questions)box.Children.Add(T("•  "+q,15));
        }
        foreach(var p in r.points)box.Children.Add(Knowledge(p));
        box.Children.Add(Plan(c,start));
        box.Children.Add(M(Short(Lang.Get("整理模型  ·")+"  "+c.ReportModel+"    "+c.Time,12,muted),0,12));
        return Card(box);
    }
    void Archive(){
        var all=Learning.Subjects(data.Grade);
        if(page==4)all=all.Concat(data.Chats.Select(x=>x.Subject)).Distinct().ToArray();
        var top=Pair(T(page==2?Lang.Get("每门学科保留最近一次的学习安排"):page==3?Lang.Get("按学科汇总提问与知识点，展示最近一次判断"):Lang.Get("回看对话与每一段的整理结果"),14,muted),
            Choose(filter==""?"全部学科":filter,new[]{"全部学科"}.Concat(all),s=>{filter=s=="全部学科"?"":s;Draw();}));
        var p=Col();
        bool Show(string s)=>filter==""||filter==s;
        if(page==2){
            p.Children.Add(M(TodayPlan(filter!=""?filter:all.Contains(subject)?subject:all[0]),0,0,0,14));
            foreach(var c in data.Plans().Where(x=>Show(x.Subject))){
                var title=Pair(Row(Tag(Lang.Get(c.Subject)),M(Short(Lang.Get("上一段  ·")+"  "+c.Summary.topic,14,ink,true,345),10)),T(c.Time,12,muted));
                p.Children.Add(M(Card(Col(title,Plan(c,true))),0,0,0,15));
            }
        }else if(page==3){
            p.Children.Add(M(Card(Pair(T(Lang.Get("没做过题也能记下不熟的内容，不影响成绩。"),14,ink),ActionBtn(Lang.Get("标记不熟"),()=>MarkFocus(filter==""?subject:filter,choose:true))),light,14),0,0,0,14));
            foreach(var s in all.Where(Show)){
                var lessons=Learning.Done(data,s).ToList();
                var manual=StudyFocus.For(data,data.Grade,s).ToList();
                if(lessons.Count==0&&manual.Count==0)continue;
                var notes=lessons.SelectMany(x=>x.Summary.points).GroupBy(x=>StudyFocus.Key(x.name)).Select(g=>g.First()).ToArray();
                var sub=Col(Pair(Row(Book(s),M(T(Lang.Get(s)+"   ·   "+(notes.Length+manual.Count)+" "+Lang.Get("个知识点"),17,ink,true),10)),ActionBtn(Lang.Get("去学习"),()=>OpenSubject(s),false,7)));
                foreach(var item in manual)sub.Children.Add(FocusCard(item));
                var questions=lessons.SelectMany(x=>x.Summary.questions).Distinct().ToArray();
                if(questions.Length>0){
                    sub.Children.Add(M(T(Lang.Get("最近问过"),15,blue,true),0,11,0,5));
                    foreach(var q in questions.Take(8))sub.Children.Add(M(T("•  "+q),0,2));
                }
                foreach(var note in notes)sub.Children.Add(Knowledge(note));
                p.Children.Add(M(Card(sub),0,0,0,15));
            }
        }else{
            foreach(var c in data.Chats.Where(x=>!x.FromPaper&&Show(x.Subject))){
                var panel=Col();
                var title=Col(Short(c.Title(),16,ink,true),M(Short(Lang.Get(Learning.NameOf(c.Grade))+"   ·   "+Lang.Get(c.Subject)+"   /   "+Lang.Get(c.Mode)+"   ·   "+c.Time+"   ·   "+c.Model,13,muted),0,4));
                var expander=new Expander{Header=Lang.Get("查看对话与整理"),Margin=new Thickness(0,13,0,0),Foreground=B(blue)};
                expander.Expanded+=(s,e)=>{
                    if(expander.Content!=null)return;
                    var entries=Col();
                    int index=0;
                    foreach(var t in c.Turns)entries.Children.Add(Col(M(Short(t.role=="user"?Lang.Get("你"):(c.Models.ElementAtOrDefault(index++)??c.Model),13,muted),0,9,0,4),Message(t)));
                    if(c.Summary!=null)entries.Children.Add(ReportCard(c,false));
                    expander.Content=entries;
                };
                FrameworkElement status=c.Grade!=data.Grade?(FrameworkElement)Tag(Lang.Get("已归档")):c.Summary!=null?(FrameworkElement)Tag(c.Merged?Lang.Get("合并结果"):Lang.Get("已整理")):ActionBtn(c.Closing?Lang.Get("待整理"):Lang.Get("继续学习"),()=>{
                    if(pending!=null)return;
                    current=c;subject=c.Subject;mode=c.Mode;error=draft="";Go(1);
                },false,7);
                panel.Children.Add(Pair(title,status));panel.Children.Add(expander);
                p.Children.Add(M(Card(panel),0,0,0,13));
            }
        }
        if(p.Children.Count==0){
            var empty=Col(Pose(Alternate?10:page==2?6:page==3?2:4,146),M(T(page==2?Lang.Get("还没有学习计划"):page==3?Lang.Get("还没有知识卡"):Lang.Get("还没有学习记录"),20,ink,true),0,16,0,7),
                T(page==4?Lang.Get("开始提问后，随时可以从这里接着学。"):Lang.Get("完成一段学习后，AI 会根据你的实际作答整理内容。"),14,muted),
                M(ActionBtn(data.Api()==null?Lang.Get("设置密钥"):Lang.Get("进入课堂"),()=>OpenSubject(filter==""?subject:filter),true,7),0,20));
            foreach(FrameworkElement e in empty.Children)e.HorizontalAlignment=H.Center;
            p.Children.Add(Card(empty,white,38));
        }
        body.Children.Add(Between(M(top,32,0,32,16),Scroll(M(p,32,1,32,26))));
    }
}
