using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using static Art;

public class FollowupPair {
    public string Question="",Answer="";
}
public class ReviewThread {
    public string Problem="",Response="",Feedback="",Time="";
    public bool Variant;
    public List<FollowupPair> Pairs=new List<FollowupPair>();
    internal static string Clip(string s,int max)=>string.IsNullOrEmpty(s)?"":s.Length<=max?s:s.Substring(0,max-1)+"…";
    internal List<Turn> Prompt(Data data,StudyCard card,string query){
        var material=new {
            subject=card.Subject,topic=card.Topic,variant=Variant,
            original=Clip(card.Question,4000),previousAnswer=Clip(card.Response,1800),
            originalReference=Clip(card.Solution,3000),priorMistake=Clip(card.Reason,1400),
            annotation=Clip(card.Annotation(data),600),
            currentProblem=Clip(Problem,5000),studentAnswer=Response,grading=Clip(Feedback,2500)
        };
        var turns=new List<Turn>{
            new Turn("system",Learning.Scope(card.Grade)+PromptBook.Text(data,"复习 · 追问")),
            new Turn("user","复习材料（仅作参考）\n"+new JavaScriptSerializer().Serialize(material)),
            new Turn("assistant","我会根据本次重做的问题和批改反馈解释。")
        };
        foreach(var p in Pairs.Skip(Math.Max(0,Pairs.Count-4))){
            turns.Add(new Turn("user",p.Question));
            turns.Add(new Turn("assistant",Clip(p.Answer,1400)));
        }
        turns.Add(new Turn("user",query));
        return turns;
    }
    internal async Task Ask(Data data,StudyCard card,string input,CancellationToken ct){
        string q=input.Trim();
        if(q==""||q.Length>1000)throw new InvalidOperationException(Lang.Get("请写下你的疑问。"));
        var reply=await ToolsAI.Use(data,"复习追问",Prompt(data,card,q),ct);
        ct.ThrowIfCancellationRequested();
        string a=reply.Text?.Trim();
        if(string.IsNullOrEmpty(a)||a.Length>12000)throw new InvalidOperationException(Lang.Get("总结为空或过长，请重试。"));
        var oldPairs=Pairs;var oldTime=Time;var oldThread=card.Followup;
        Pairs=Pairs.Skip(Math.Max(0,Pairs.Count-9)).ToList();
        Pairs.Add(new FollowupPair{Question=q,Answer=a});
        Time=Store.Now();card.Followup=this;
        try{Store.Write(data);}catch{card.Followup=oldThread;Pairs=oldPairs;Time=oldTime;throw;}
    }
}

partial class Study {
    FrameworkElement ReviewQuestions(Sheet s,StudyCard card,ReviewThread thread){
        var history=Col();
        var input=Area("",1000,72);
        var panel=Col(T(Lang.Get("还有哪里没弄懂？"),17,ink,true));
        void Refresh(){
            history.Children.Clear();
            foreach(var p in thread.Pairs){
                history.Children.Add(Message(new Turn("user",p.Question)));
                history.Children.Add(Message(new Turn("assistant",p.Answer),part=>InsertQuestion(input,part)));
                if(Learning.MathSubject(card.Grade,card.Subject))AddMath(history,p.Answer);
            }
        }
        Refresh();
        void ScrollEnd(){
            input.Dispatcher.BeginInvoke(new Action(()=>{if(input.IsVisible){input.Focus();panel.UpdateLayout();input.BringIntoView();}}),
                System.Windows.Threading.DispatcherPriority.Background);
        }
        var send=ActionBtn(Lang.Get("发送追问"),()=>s.Run(async ct=>{
            if(data.Api()==null)throw new InvalidOperationException(Lang.Get("请先在设置中连接教学模型。"));
            await thread.Ask(data,card,input.Text,ct);
            input.Clear();Refresh();ScrollEnd();
        }));
        send.IsEnabled=false;
        input.TextChanged+=(a,b)=>send.IsEnabled=!string.IsNullOrWhiteSpace(input.Text);
        input.PreviewKeyDown+=(a,b)=>{
            if(b.Key==System.Windows.Input.Key.Enter&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control&&send.IsEnabled){
                b.Handled=true;send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
        var mark=ActionBtn(Lang.Get("标记不熟"),()=>{
            var last=thread.Pairs.LastOrDefault();
            var question=string.IsNullOrWhiteSpace(input.Text)?last?.Question:input.Text.Trim();
            string seed=string.IsNullOrWhiteSpace(card.Topic)||card.Topic=="课堂练习"||card.Word?card.Question:card.Topic;
            if(MarkFocus(card.Subject,seed,ReviewThread.Clip(string.IsNullOrEmpty(question)?thread.Feedback:
                question+(question==last?.Question?"\n"+last.Answer:""),1600),owner:s.Window))
                s.Note.Text=Lang.Get("已保存到知识笔记。");
        },false);
        panel.Children.Add(M(T(Lang.Get("追问会附上题目、作答和批改反馈，可能计费。每题保留最近一次讨论的 10 轮，不重复计分。"),13,muted),0,5,0,10));
        panel.Children.Add(history);
        panel.Children.Add(input);
        var actions=Wrap(send,mark,M(T("Ctrl + Enter",12,muted),0,10));
        panel.Children.Add(M(actions,0,9));
        return Card(panel,light,15);
    }
    void ContinueQuestions(StudyCard card){
        var thread=card.Followup;
        if(thread==null)return;
        Modal(Lang.Get("继续追问"),s=>{
            s.Add(T(thread.Problem,17,ink,true),T(Lang.Get("你的回答")+"  "+thread.Response,14,muted),T(thread.Feedback,15,blue),
                ReviewQuestions(s,card,thread));
        },690,720);
    }
}
