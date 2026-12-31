using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;


// One independent observation per day. Attempts still count, even if made in the same sitting.
public partial class StudyCard {
    public string LastReviewed="";
    internal static string Day(DateTime date)=>date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    internal void Rate(bool ok,DateTime now){
        string day=Day(now);
        bool fresh=!SameDay(day);
        Tries++;
        if(!ok)Level=0;
        else{
            Hits++;
            if(fresh)Level=Math.Min(8,Math.Max(0,Level)+1);
        }
        LastReviewed=now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
        if(!fresh&&ok&&!string.IsNullOrEmpty(Due))return;
        int days=Interval(Level,Tries-Hits);
        Due=Day(now.Date.AddDays(days));
    }
    internal bool SameDay(string day)=>(LastReviewed??"").StartsWith(day,StringComparison.Ordinal);
    static int Interval(int level,int misses){
        int i=Math.Max(0,Math.Min(level,8));
        return misses>=2 ? new[]{1,1,2,5,12,24,45,75,120}[i] : new[]{1,1,3,7,14,30,60,90,180}[i];
    }
    internal string Observed(){
        if(!string.IsNullOrEmpty(LastReviewed))return LastReviewed;
        // Legacy cards have no review log. Infer only a tie-break date from the old interval.
        if(Tries>0&&DateTime.TryParseExact(Due,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)&&date.Year>1)
            return Day(date.AddDays(-Interval(Math.Min(Level,6),0)))+" 00:00";
        return Time??"";
    }
    internal string SameProblem(){
        var q=(Question??"").Trim().Replace("\r\n","\n");
        if(Word)q=q.ToUpperInvariant();
        return Grade+"\0"+Subject+"\0"+(Word?"w":"q")+ (q==""?Id:q);
    }
}

// Preserve all individual exam annotations. Only the daily queue groups identical prompts.
internal sealed class ReviewPlan {
    internal const int Size=8;
    internal readonly int Done;
    internal readonly StudyCard[] Due;
    readonly Dictionary<StudyCard,int> ranks=new Dictionary<StudyCard,int>();
    internal int Tier(StudyCard c)=>ranks[c];
    internal int Left=>Math.Max(0,Size-Done);
    internal StudyCard[] First()=>Due.Take(Left).ToArray();
    internal static string Label(int i)=>Lang.Get(new[]{"优先攻克","巩固练习","间隔抽查"}[i]);
    internal ReviewPlan(Data d,int grade,string subject="",DateTime? date=null){
        var current=(date??Learning.BeijingNow()).Date;
        string today=StudyCard.Day(current);
        var marked=d.Focuses.Where(x=>x.Grade==grade&&!x.Paused&&!string.IsNullOrWhiteSpace(x.Name)).ToLookup(x=>x.Subject,x=>x.Name.Trim());
        var queued=new List<StudyCard>();
        foreach(var group in d.Cards.Where(c=>c.Grade==grade).GroupBy(c=>c.SameProblem())){
            if(group.Any(x=>x.SameDay(today))){Done++;continue;}
            var item=group.OrderByDescending(c=>c.Observed(),StringComparer.Ordinal).ThenByDescending(c=>c.Tries).First();
            if(!string.IsNullOrEmpty(subject)&&item.Subject!=subject||string.CompareOrdinal(item.Due,today)>0)continue;
            bool focus=marked[item.Subject].Any(n=>((item.Topic??"")+" "+item.Question).IndexOf(n,StringComparison.OrdinalIgnoreCase)>=0);
            int level=item.Level;
            int tier=level<=1&&(focus||item.Tries>item.Hits||!item.Word&&item.Tries==0)?0:
                level<3||focus||level<5&&item.Tries-item.Hits>=2?1:2;
            ranks[item]=tier;
            queued.Add(item);
        }
        // Inside a tier, overdue items gradually overtake recent mistakes.
        int Weight(StudyCard c){
            string stamp=string.IsNullOrEmpty(c.Due)?c.Time:c.Due;
            int age=0;
            if(stamp?.Length>=10&&DateTime.TryParseExact(stamp.Substring(0,10),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var then))
                age=Math.Max(0,(current-then).Days);
            int bonus=marked[c.Subject].Any(n=>((c.Topic??"")+" "+c.Question).IndexOf(n,StringComparison.OrdinalIgnoreCase)>=0)?4:0;
            return age+bonus+(c.Level<=1?Math.Min(4,c.Tries-c.Hits)*3:0);
        }
        Due=queued.OrderBy(c=>Tier(c)).ThenByDescending(Weight).ThenBy(c=>c.Id,StringComparer.Ordinal).ToArray();
    }
}
