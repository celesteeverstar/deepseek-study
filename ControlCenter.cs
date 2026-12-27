using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
using static Art;

partial class Study {
    int activeMinutes;
    string breakOwner;
    void BreakTick(){
        if(!IsActive||pending!=null||mic!=null||data.Owner==""||data.Pref.Rest<=0||initial||page==5||page==10||OwnedWindows.Count>0)return;
        if(++activeMinutes<data.Pref.Rest)return;
        activeMinutes=0;
        MessageBox.Show(this,"已经学习了一段时间。起来走走，看看远处，休息一下吧。当前进度会保留。","休息提醒",MessageBoxButton.OK,MessageBoxImage.Information);
        Activate();
    }
    void SetAppearance(){
        if(data.Owner!=breakOwner){activeMinutes=0;breakOwner=data.Owner;reviewSection=0;reviewFilter="";}
        Night=data.Pref.Dark;FontFactor=Math.Max(.9,Math.Min(1.2,data.Pref.Font/100d));
        var zoom=Math.Max(.8,Math.Min(1.25,data.Pref.Zoom/100d));
        double scale=Math.Min(zoom,Math.Max(.75,((ActualWidth>100?ActualWidth:Width)-22)/(874*Math.Max(FontFactor,1))));
        root.LayoutTransform=new ScaleTransform(scale,scale);
        Background=B("F8FAFF");Foreground=B(ink);root.Background=Background;
        FontSize=14*FontFactor;
    }
    public static string LevelHint(Data d,string subject){
        var recent=d.ResultsFor(subject).Take(5).ToList();
        string msg="";
        if(recent.Count>=3)msg=recent.Take(3).Sum()==3?"最近连续答对，适当提高一档难度，加入迁移题。":recent.Take(3).Sum()<=1?"最近多次错误，降低难度，先拆解再给简短例子。":"维持难度并检查薄弱点。";
        if(!d.NoMemory){
            var attempts=d.Current(subject).Take(6).SelectMany(c=>c.Turns).Where(t=>t.role=="user").ToList();
            if(attempts.Count(t=>Regex.IsMatch(t.content,"举例|例子|打个比方"))>=2)msg+="最近多次要求举例，优先用生活实例。";
            if(attempts.Count(t=>Regex.IsMatch(t.content,"看不懂|没懂|再讲|讲慢"))>=2)msg+="多次请求重讲，减少每次讲解的步骤。";
        }
        return msg;
    }
    void ToolHome(){
        var p=Col();
        void Item(string title,string detail,string name,Action action,int icon){
            var left=Pair(Row(Icon(icon,blue,24),M(T(title,18,ink,true),12)),ActionBtn(name,action,false,6));
            p.Children.Add(M(Card(Col(left,M(T(detail,14,muted),36,5,7))),0,0,0,13));
        }
        Item("教材知识库","导入教材、校对页面，选定课堂和考试应参考的内容。","管理教材",Library,3);
        Item("数学画板","查看分式、根式和方程，按参数画图。","公式与作图",MathBoard,14);
        Item("复习与分析","查看今日复习、错题原因和最近试卷的表现。","查看复习",()=>{reviewSection=0;Go(12);},2);
        if(data.Grade<=12||EnglishArea(data.Grade,subject)){
            Item("英语听说","和老师进行情景对话，或听完英文后作答。","进入英语课堂",()=>OpenSubject(data.Grade<=12?"英语":subject),20);
            Item("跟读历史","对比同一句话的多次发音检测结果。","对比表现",ReadHistory,21);
            Item("英语单词本","收藏单词、查看例句并听写。","开始听写",()=>{reviewSection=3;reviewFilter="";Go(12);},18);
        }
        Item("模型与用量","查看每次模型请求的用量、费用估算和预算。","查看用量",UsagePanel,5);
        ShowList(p);
    }
    Border ExtraSettings(){
        var controls=Wrap(ActionBtn("模型与用量",UsagePanel,false),ActionBtn("外观与休息",DisplayPanel,false));
        if(Lab.Current==null){
            controls.Children.Add(ActionBtn("环境诊断与修复",DiagnosticsPanel,false));
            controls.Children.Add(ActionBtn("备份与恢复",BackupPanel,false));
        }
        return Card(Col(T("使用偏好与维护",17,ink,true),M(controls,0,12)));
    }
    void DisplayPanel(){
        var opt=data.Pref;
        Modal("外观与休息",s=>{
            var night=new CheckBox{Content=T("深色模式",14,ink),Foreground=B(ink),IsChecked=opt.Dark};
            ComboBox Pick(int[] values,int current)=>new ComboBox{ItemsSource=values,SelectedItem=current,Padding=new Thickness(8)};
            var font=Pick(new[]{90,100,110,120},opt.Font);
            var zoom=Pick(new[]{80,90,100,110,125},opt.Zoom);
            var rest=Pick(new[]{0,15,20,25,30,40,45,60,90},opt.Rest);
            s.Add(night,T("文字大小（%）"),font,T("界面缩放（%，小窗口自动适配）"),zoom,T("休息提醒间隔（分钟，0 为关闭）"),rest,
                T("按当前用户保存。主窗口处于前台时计时，录音和请求期间暂停提醒。",13,muted),
                ActionBtn("应用",()=>{
                    opt.Dark=night.IsChecked==true;opt.Zoom=(int)zoom.SelectedItem;opt.Font=(int)font.SelectedItem;
                    opt.Rest=(int)rest.SelectedItem;activeMinutes=0;Save();s.Close();Draw();
                }));
        },540);
    }
    static string Money(decimal amount)=>"¥"+amount.ToString("0.######",CultureInfo.InvariantCulture);
    void UsagePanel(){
        var opt=data.Pref;
        Modal("模型与用量",s=>{
            string day=Store.Now().Substring(0,10);
            bool bound=data.Api()!=null&&Ai.Base(data.Api().Url)==opt.Endpoint;
            var cheap=Field(bound?opt.Easy:"",180);var hard=Field(bound?opt.Hard:"",180);var backup=Field(bound?opt.Backup:"",180);
            TextBox Rate(decimal v)=>Field(v.ToString(CultureInfo.InvariantCulture),15);
            var ip=Rate(opt.InRate);var op=Rate(opt.OutRate);var perDay=Rate(opt.Day);var month=Rate(opt.Month);
            s.Add(Card(Col(T("今日 "+Money(opt.Spent(day))+"     本月 "+Money(opt.Spent(day.Substring(0,7))),20,ink,true),
                T("本地估算，只含成功返回的教学文本请求。未设单价时费用为零。转写、失败和中断请求另计。",13,muted)),light),
                T("每百万 Token 单价（元） · 输入 / 输出"),Pair(M(ip,0,0,10),op,270),
                T("预计消费上限（元） · 每天 / 每月，0 不限"),Pair(M(perDay,0,0,10),month,270),
                T("预算按本用户、统一单价估算，建议按各模型的较高单价填写。余额不足时缩短或拦截请求。实际扣费以平台为准。",13,muted),
                T("同一服务的模型分工",17,ink,true),T("留空使用当前模型。备用仅在连接或限流等错误时询问一次。",13,muted),
                T("闲聊、翻译和查词的模型 ID"),cheap,T("课堂、试卷和分析的模型 ID"),hard,T("备用模型 ID"),backup);
            if(data.Api()!=null&&Lab.Current?.Simulating!=true)s.Add(ActionBtn("读取可用模型",()=>s.Run(async ct=>{
                var ids=await Ai.ListModels(data.Api().Url,data.Api().Key,ct);
                var choices=Wrap();
                foreach(var pair in new[]{("轻量",cheap),("教学",hard),("备用",backup)}){
                    Button b=null;b=ActionBtn(pair.Item1,()=>Menu(b,ids,id=>pair.Item2.Text=id),false);choices.Children.Add(M(b,0,0,8));
                }
                s.Content.Children.Insert(s.Content.Children.IndexOf(backup)+1,choices);
            }),false));
            s.Add(ActionBtn("保存设置",()=>{
                decimal[] v=new decimal[4];int n=0;
                foreach(var f in new[]{ip,op,perDay,month}){
                    if(!decimal.TryParse(f.Text,System.Globalization.NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)||price<0||price>1000000){s.Note.Text="单价和预算请填非负数字。";return;}
                    v[n++]=price;
                }
                if((v[2]>0||v[3]>0)&&(v[0]==0||v[1]==0)){s.Note.Text="启用预算前请先填写输入和输出单价。";return;}
                opt.InRate=v[0];opt.OutRate=v[1];opt.Day=v[2];opt.Month=v[3];
                opt.Easy=cheap.Text.Trim();opt.Hard=hard.Text.Trim();opt.Backup=backup.Text.Trim();opt.Endpoint=data.Api()==null?"":Ai.Base(data.Api().Url);
                Save();s.Close();
            }),T("请求明细 · 最近 1,500 条",17,ink,true));
            if(!opt.Usage.Any())s.Add(T("还没有请求记录。",14,muted));
            foreach(var item in opt.Usage){
                s.Add(Pair(Col(Short(item.Task+" · "+item.Model,14,ink,true,320),T(item.Time,12,muted)),T((item.Estimate?"估算 ":"")+item.Input+" 输入 / "+item.Output+" 输出    "+Money(item.Fee),13,blue)));
            }
        },755,760);
    }
    CheckBox BackupToggle(){
        var caption=T("每天首次保存前备份旧数据库，保留最近 7 份自动备份",14,ink);
        caption.MaxWidth=470;
        return new CheckBox{Content=caption,Foreground=B(ink),VerticalContentAlignment=VerticalAlignment.Center,IsChecked=data.Pref.AutoBackup};
    }
    void BackupPanel(){
        if(Lab.Current!=null)return;
        Modal("备份与恢复",s=>{
            var toggle=BackupToggle();
            toggle.Click+=(a,b)=>{data.Pref.AutoBackup=toggle.IsChecked==true;Save();};
            s.Add(toggle,T("此目录的备份包含全部本地用户及加密配置。还原会覆盖当前数据库，并自动保留还原前的版本。只能在原 Windows 账户下恢复。",14,muted),
                ActionBtn("立即备份",()=>s.Run(ct=>{Store.Write(data);s.Note.Text="已备份到 "+Store.ManualCopy();return System.Threading.Tasks.Task.CompletedTask;})));
            foreach(var file in Directory.Exists(Store.Folder)?Directory.GetFiles(Store.Folder,"study-*.dat").OrderByDescending(x=>File.GetLastWriteTime(x)).ToArray():Array.Empty<string>()){
                s.Add(Pair(T(System.IO.Path.GetFileName(file)),ActionBtn("还原",()=>{
                    if(MessageBox.Show(s.Window,"还原这份备份中的所有用户？程序会保存当前版本以便回退。","确认还原",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                    try{
                        var restored=Store.Restore(file);s.Close();
                        data=restored;current=null;verified=null;paper=null;draft=error=reported=recentTest=paperError=working="";cachedWall=null;
        mode=Ai.Modes[0];subject=examSubject=Learning.Subjects(data.Grade)[0];projectDraft.Clear();choice=0;special=confirming=false;LeaveReading();Go(0);
                    }catch(Exception){s.Note.Text="不能还原，请核对备份、磁盘与 Windows 账户。";}
                },false)));
            }
        });
    }
}
static partial class Store {
    public static string ManualCopy(){
        var file=Backup(Folder,"manual");File.Copy(FilePath,file,false);return file;
    }
}
