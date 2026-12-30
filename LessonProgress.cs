using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using static Art;

static class LessonProgress {
    static string Compact(string text)=>Regex.Replace((text??"").Normalize(NormalizationForm.FormKC),@"[\s，。！？,.!?：:;；""“”‘’*]+","").ToLowerInvariant();
    internal static bool SaysOnlyOK(string q)=>Regex.IsMatch(Compact(q),@"^(?:嗯+|好+的?吧?|我?(?:已经)?(?:知道|懂|明白|学会|记住|了解)(?:了|啦)?|明白了谢谢|谢谢.*|收到|继续|下一题|换一题|跳过|再来一题|结束|结束本段|完成本段|我?不会|我?不知道|我?不懂|请给我提示|ok(?:ay)?|thanks?|gotit|ise[e]|はい|わかりました)$");
    internal static bool Matches(string content,string quoted){
        string part=Compact(quoted);
        return part!=""&&Compact(content).Contains(part);
    }
    internal static bool CanRecover(Lesson c,int index)=>!c.Social()&&c.Summary==null&&c.Attempts==0&&
        index>=2&&index+1<c.Turns.Count&&c.Turns[index].role=="user"&&!string.IsNullOrWhiteSpace(c.Turns[index].content)&&
        !SaysOnlyOK(c.Turns[index].content)&&!StudyFocus.Request(c.Turns[index].content);
    internal static void Recover(Lesson c,int index){
        if(!CanRecover(c,index))throw new InvalidOperationException();
        c.ConfirmedTurn=index;c.Attempts=1;c.Unscored=false;
    }
    internal static string ActiveQuestion(Lesson c){
        if(c.Turns.Count==0||c.Social())return "";
        var previous=c.Turns.Last().content;
        if(!string.IsNullOrWhiteSpace(c.TaskText)&&(Matches(previous,c.TaskText)||
           c.TaskTurn>=0&&c.TaskTurn<c.Turns.Count&&c.Turns[c.TaskTurn].role=="assistant"&&Matches(c.Turns[c.TaskTurn].content,c.TaskText)))
            return c.TaskText;
        return "";
    }
    internal static string NextTask(string reply,string task){
        if(string.IsNullOrWhiteSpace(task)||!Matches(reply,task))return "";
        return task.Trim();
    }
    internal static bool ExplicitFeedback(Lesson lesson,string input,string reply){
        if(ActiveQuestion(lesson)==""||SaysOnlyOK(input)||StudyFocus.Request(input))return false;
        // Without the protocol, require both a short answer and clear grading feedback.
        if(!Regex.IsMatch(input.Trim(),@"^(?:(?:我的)?答案(?:是|为)?|我?选(?:择)?|选项)?\s*(?:[A-F]|[-+]?\d+(?:[./]\d+)?%?|对|错|正确|错误|true|false)\s*[。.!！]?$",RegexOptions.IgnoreCase))return false;
        return Regex.IsMatch(reply.TrimStart(),@"^(?:你(?:的答案|的回答|回答)?(?:是)?(?:正确|错误|答对了|答错了)|答对了|答错了|正确[！!，,。]|不正确[！!，,。]|回答正确|回答错误|correct[.!,]|incorrect[.!,])",RegexOptions.IgnoreCase);
    }
}
partial class Study {
    void FinishLesson(Lesson lesson){
        if(lesson!=current||pending!=null||lesson.Social()||lesson.Turns.Count==0||lesson.Summary!=null)return;
        if(lesson.Answers()>0){Send(null,true);return;}
        bool submit=false;
        Modal(Lang.Get("核对本段作答"),s=>{
            s.Add(T(Lang.Get("没有自动识别到作答。若已经答过，请选中当时的回答，不必再答一次。补记不判对错。"),14,ink));
            var pick=new StackPanel();int chosen=-1;
            var confirm=ActionBtn(Lang.Get("补记并完成"),()=>{LessonProgress.Recover(lesson,chosen);submit=true;s.Close();});
            confirm.IsEnabled=false;
            for(int i=lesson.Turns.Count-2;i>=2;i-=2){
                if(!LessonProgress.CanRecover(lesson,i))continue;
                int index=i;
                var answer=new RadioButton{GroupName="Answer",Content=Col(
                    T(ReviewThread.Clip(lesson.Turns[i-1].content,130),13,muted),
                    M(T(ReviewThread.Clip(lesson.Turns[i].content,400),15,ink,true),0,5)),Padding=new Thickness(6,0,0,0)};
                answer.Checked+=(a,b)=>{chosen=index;confirm.IsEnabled=true;};
                pick.Children.Add(M(Card(answer,light,12),0,0,0,8));
            }
            if(pick.Children.Count>0){var history=Scroll(pick);history.MaxHeight=280;s.Add(history);}
            else confirm.Visibility=Visibility.Collapsed;
            s.Add(T(Lang.Get("如果只听了讲解，可以直接整理笔记，不增加作答次数。"),13,muted),
                Wrap(confirm,ActionBtn(Lang.Get("只整理，不计作答"),()=>{lesson.Unscored=true;submit=true;s.Close();},false),ActionBtn(Lang.Get("取消"),s.Close,false)));
        },610,670);
        if(submit)Send(null,true);
    }
}
